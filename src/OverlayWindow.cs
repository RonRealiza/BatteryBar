using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace BatteryBar;

/// <summary>
/// Прозрачное дочернее окно панели задач. Рисуется через UpdateLayeredWindow (попиксельная прозрачность),
/// мышь проходит сквозь пустые места, а устройства можно перетаскивать; фокус не забирает. Будучи дочерним, оно всегда в одном слое с панелью —
/// не прячется под неё при клике и при открытом «Пуске».
/// </summary>
internal sealed class OverlayWindow : Form
{
    private const char GlyphMouse = '';
    private const char GlyphKeyboard = '';
    private const char GlyphGamepad = '';
    private const char GlyphHeadset = '';
    private const char GlyphOther = '';

    internal static readonly string IconFontName = PickFont("Segoe Fluent Icons", "Segoe MDL2 Assets");
    private static readonly string TextFontName = PickFont("Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI");

    private bool _visibleOnScreen;
    public bool IsPresented => _visibleOnScreen && !IsDetached && !IsOrphaned;
    private IntPtr _parent;

    public OverlayWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "BatteryBar";
        _frames.Tick += OnFrame;
        _chargeTimer.Tick += OnChargeTick;
        _hoverTimer.Tick += OnHoverTick;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frames.Dispose();
            _chargeTimer.Dispose();
            _hoverTimer.Dispose();
            _tip.Dispose();
            _scene?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Без WS_EX_TRANSPARENT: у слоистого окна клики и так проходят сквозь полностью прозрачные пиксели,
            // а под устройствами мы рисуем почти невидимую подложку, чтобы их можно было схватить.
            cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>Родительская панель задач уничтожена (перезапуск Проводника) — вместе с ней пропало и это окно.</summary>
    public bool IsOrphaned => _parent != IntPtr.Zero && !Native.IsWindow(_parent);

    /// <summary>
    /// Окно оторвалось от панели задач, хотя она жива (бывает при сворачивании полноэкранной игры).
    /// Без родителя координаты «внутри панели» становятся экранными — блок уезжает в верх экрана.
    /// </summary>
    public bool IsDetached => _parent != IntPtr.Zero && IsHandleCreated && Native.GetAncestor(Handle, Native.GA_PARENT) != _parent;

    /// <summary>XAML-содержимое панели может перекрыть нас среди соседних окон — поднимаемся наверх.</summary>
    public void KeepOnTop()
    {
        if (_visibleOnScreen)
            Native.SetWindowPos(Handle, Native.HWND_TOP, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    // Анимация: устройство, которое появляется, сначала раздвигает соседей, потом проявляется;
    // исчезающее сначала гаснет, потом его место плавно схлопывается. Позиции считаются заново в каждом кадре.
    private const double AnimSeconds = 0.32;
    private readonly List<Slot> _slots = new();
    private readonly System.Windows.Forms.Timer _frames = new() { Interval = 15 };
    private DateTime _lastFrame;
    private Scene? _scene;

    /// <summary>Место в блоке: устройство или метка «+N». Progress — 0 (нет) … 1 (полностью на месте).</summary>
    private sealed class Slot
    {
        public required string Key;
        public Item? Item;
        public string? More;
        public float Length;
        public double Progress;
        public bool Leaving;

        // Где место стоит сейчас и где должно стоять по раскладке (вдоль панели, от начала окна).
        public float? Pos;
        public float Target;

        // Первая половина анимации — место, вторая — прозрачность (при исчезновении наоборот).
        public float Size => Ease(Math.Clamp(Progress * 2, 0, 1));
        public float Opacity => Ease(Math.Clamp(Progress * 2 - 1, 0, 1));
        private static float Ease(double t) => (float)(t * t * (3 - 2 * t));
    }

    private sealed record Scene(TaskbarLayout Layout, float S, Palette Colors, Fonts Fonts, float Gap, SeparatorStyle Separator,
        ChargeDisplay Charge, OverlayStyle Style) : IDisposable
    {
        public float TextRow => Math.Max(VTextRow * S, Fonts.Text.Size * 1.4f);
        public float MoreRow => Math.Max(VMoreRow * S, Fonts.Text.Size * 1.25f);
        public void Dispose()
        {
            Fonts.Text.Dispose();
            Fonts.Badge.Dispose();
            Fonts.Format.Dispose();
        }
    }

    private static Scene Measure(IReadOnlyList<DeviceBattery> devices, TaskbarLayout layout, OverlayStyle style,
        out List<Item> measured, out List<float> lengths, out float moreLen)
    {
        // Масштаб — от DPI монитора и размера, выбранного в настройках; значок не больше толщины панели.
        int across = layout.Vertical ? layout.Taskbar.Width : layout.Taskbar.Height;
        float s = layout.Dpi / 96f * Math.Clamp(style.Scale, 0.8f, 1.5f);
        s = Math.Min(s, across / 26f);
        // На вертикальной панели ширина всего ~48 px — текст чуть мельче, чтобы «100%» поместилось.
        float textScale = Math.Min(layout.Dpi / 96f * style.TextScale, across / 22f);
        float iconSize = (layout.Vertical ? 19 : 20) * s;
        float boltH = (layout.Vertical ? 11 : 13) * s;
        float batteryH = (layout.Vertical ? 13 : 16) * s;
        bool semibold = style.Weight == 1;
        string family = style.FontName is "Arial" or "Verdana" or "Calibri" or "Consolas" or "Tahoma"
            ? style.FontName : semibold ? TextFontName : "Segoe UI";
        var weight = style.Weight == 2 || (semibold && family != TextFontName) ? FontStyle.Bold : FontStyle.Regular;
        var textFont = new Font(family, (layout.Vertical ? 12 : 14) * textScale, weight, GraphicsUnit.Pixel);
        var badgeFont = new Font(TextFontName, (layout.Vertical ? 9 : 10.5f) * s, FontStyle.Bold, GraphicsUnit.Pixel);
        var fmt = StringFormat.GenericTypographic;

        measured = new List<Item>();
        float moreW;
        using (var probe = new Bitmap(1, 1))
        using (var pg = Graphics.FromImage(probe))
        {
            pg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float Width(string text, Font font) => pg.MeasureString(text, font, PointF.Empty, fmt).Width;
            foreach (var d in devices)
            {
                string text = style.Label(d.Percent);
                float textW = Width(text, textFont);
                // С батарейкой молния не нужна: зарядку показывают бегущие деления.
                var charge = d.Options.Format == DeviceFormat.Default ? style.Charge : ChargeDisplay.Percent;
                float boltW = charge == ChargeDisplay.Percent && d.State == ChargeState.Charging
                    ? boltH * DeviceIcons.BoltAspect + 2 * s : 0;
                float batteryW = batteryH * BatteryAspect;
                float contentW = d.Options.Format == DeviceFormat.Icon ? 0 : charge switch
                {
                    ChargeDisplay.Ring => batteryH,
                    ChargeDisplay.Battery => batteryW,
                    ChargeDisplay.Both => batteryW + 5 * s + textW,
                    _ => textW + boltW,
                };
                measured.Add(new Item(
                    d,
                    text,
                    d.Options.Format == DeviceFormat.Percent ? 0 : iconSize,
                    d.Options.Format != DeviceFormat.Percent && d.Badge is { Length: > 0 } badge ? Width(badge, badgeFont) + 2 * s : 0,
                    textW,
                    boltW,
                    contentW));
            }
            moreW = Width($"+{devices.Count}", textFont); // самый длинный вариант, чтобы место точно хватило
        }

        float gap = style.Spacing(layout.Vertical, s);
        var scene = new Scene(layout, s, new Palette(layout.LightTheme, style.LevelColors), new Fonts(iconSize, boltH, textFont, badgeFont, fmt, batteryH),
            gap, style.Separator, style.Charge, style);

        // Длина устройства вдоль панели: у горизонтальной — ширина строки, у вертикальной — две строки.
        lengths = measured.Select(it => layout.Vertical
            ? (it.IconW > 0 ? VIconRow * s : 0) + (it.ContentW > 0 ? scene.TextRow : 0)
            : it.IconW + (it.BadgeW > 0 ? it.BadgeW + 1 * s : 0) + (it.IconW > 0 && it.ContentW > 0 ? 5 * s : 0) + it.ContentW).ToList();
        moreLen = layout.Vertical ? scene.MoreRow : moreW;
        return scene;
    }

    internal static Bitmap Preview(OverlayStyle style, bool light, int dpi)
    {
        DeviceBattery[] devices = [
            new("keyboard", "", DeviceKind.Keyboard, 84, ChargeState.Discharging),
            new("mouse", "", DeviceKind.Mouse, 18, ChargeState.Discharging),
            new("headset", "", DeviceKind.Headset, 8, ChargeState.Discharging)
        ];
        int height = dpi / 2;
        var layout = new TaskbarLayout(IntPtr.Zero, "", true, new Rectangle(0,0,1000,height), false, dpi, default, default, light);
        using var sc = Measure(devices, layout, style, out var items, out var widths, out _);
        float x = 4 * sc.S;
        var bmp = new Bitmap((int)Math.Ceiling(widths.Sum() + sc.Gap * (items.Count-1) + 2*x), height);
        using var g = NewCanvas(bmp);
        var slot = new Slot { Key = "preview", Progress = 1 };
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0 && sc.Separator == SeparatorStyle.Line)
                DrawSeparator(g, x - sc.Gap/2, height, slot, slot, sc);
            slot.Item = items[i];
            DrawHorizontal(g, slot, x, height, sc, 0);
            x += widths[i] + sc.Gap;
        }
        return bmp;
    }

    public void Render(IReadOnlyList<DeviceBattery> devices, TaskbarLayout? layout, OverlayStyle style)
    {
        if (layout == null || layout.SlotEnd - layout.SlotStart < 60 * layout.Dpi / 96)
        {
            _chargeTimer.Stop();
            _slots.Clear();
            _frames.Stop();
            SetHidden();
            return;
        }

        // Блок переехал (например, по центру между приложениями и треем, а приложений стало больше) —
        // значки остаются на прежнем месте экрана и плавно доезжают до нового.
        if (_scene is { } old && old.Layout.Vertical == layout.Vertical && old.Layout.SlotStart != layout.SlotStart)
        {
            float shift = old.Layout.SlotStart - layout.SlotStart;
            foreach (var slot in _slots)
                if (slot.Pos is { } p && slot != _drag?.Slot) slot.Pos = p + shift;
        }
        _scene?.Dispose();
        _scene = Measure(devices, layout, style, out var measured, out var lengths, out float moreLen);
        float s = _scene.S, gap = _scene.Gap;
        float avail = layout.SlotEnd - layout.SlotStart - 2 * Pad * s;

        // Сколько устройств влезает в данную длину.
        int Fit(float room)
        {
            int n = 0;
            float used = 0;
            foreach (float len in lengths)
            {
                float next = used + (n > 0 ? gap : 0) + len;
                if (next > room) break;
                used = next;
                n++;
            }
            return n;
        }

        // Не влезают все — показываем сколько поместится и метку «+N» с числом оставшихся.
        int count = Fit(avail);
        if (count < measured.Count && moreLen > avail)
        {
            _slots.Clear();
            _frames.Stop();
            _chargeTimer.Stop();
            SetHidden();
            return;
        }
        int hidden = 0;
        if (count < measured.Count)
        {
            count = Fit(avail - gap - moreLen);
            hidden = measured.Count - count;
        }

        var wanted = new List<(string Key, Item? Item, string? More, float Length)>();
        for (int i = 0; i < count; i++)
            wanted.Add((measured[i].Dev.Id, measured[i], null, lengths[i]));
        if (hidden > 0)
            wanted.Add(("+", null, $"+{hidden}", moreLen));
        Merge(wanted);
        Draw();
        EnsureFrames();

        // Батарейка у заряжающегося устройства «наполняется» — нужен свой неспешный таймер.
        bool animate = style.Charge is ChargeDisplay.Battery or ChargeDisplay.Both && devices.Any(d => d.State == ChargeState.Charging);
        if (animate && !_chargeTimer.Enabled) _chargeTimer.Start();
        else if (!animate) _chargeTimer.Stop();
    }

    // Шаг анимации зарядки: каждые полсекунды загорается следующее деление.
    private readonly System.Windows.Forms.Timer _chargeTimer = new() { Interval = 500 };
    private int _chargePhase;

    private void OnChargeTick(object? sender, EventArgs e)
    {
        _chargePhase++;
        if (!_frames.Enabled) PaintFrame(); // идёт обычная анимация — кадр и так скоро перерисуется
    }

    private bool Moving => _drag != null || _grab > 0 || _slots.Any(sl =>
        (sl.Leaving ? sl.Progress > 0 : sl.Progress < 1) || (sl.Pos is { } p && Math.Abs(p - sl.Target) > 0.5f));

    private void EnsureFrames()
    {
        if (!Moving || _frames.Enabled) return;
        _lastFrame = DateTime.UtcNow;
        _frames.Start();
    }

    /// <summary>
    /// Новый набор мест. Оставшиеся устройства сохраняют анимацию, новые начинают с нуля,
    /// пропавшие остаются на старом месте (после того же соседа) и исчезают.
    /// </summary>
    private void Merge(List<(string Key, Item? Item, string? More, float Length)> wanted)
    {
        if (_drag != null)
        {
            var onScreen = _slots.Select(sl => sl.Key).ToList();
            wanted = wanted.OrderBy(w => w.Key == "+" ? int.MaxValue : onScreen.IndexOf(w.Key) is var i && i >= 0 ? i : int.MaxValue - 1).ToList();
        }
        var old = _slots.ToList();
        var byKey = old.ToDictionary(sl => sl.Key);
        _slots.Clear();
        foreach (var w in wanted)
        {
            if (!byKey.TryGetValue(w.Key, out var slot))
                slot = new Slot { Key = w.Key, Progress = 0 };
            slot.Item = w.Item;
            slot.More = w.More;
            slot.Length = w.Length;
            slot.Leaving = false;
            _slots.Add(slot);
        }

        var keep = wanted.Select(w => w.Key).ToHashSet();
        for (int i = 0; i < old.Count; i++)
        {
            var slot = old[i];
            if (keep.Contains(slot.Key) || slot.Progress <= 0) continue;
            slot.Leaving = true;
            // Ставим после ближайшего предыдущего соседа, который остался.
            int at = 0;
            for (int j = i - 1; j >= 0; j--)
            {
                int idx = _slots.IndexOf(old[j]);
                if (idx >= 0) { at = idx + 1; break; }
            }
            _slots.Insert(at, slot);
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min((now - _lastFrame).TotalSeconds, 0.1);
        _lastFrame = now;

        foreach (var slot in _slots)
            slot.Progress = Math.Clamp(slot.Progress + (slot.Leaving ? -dt : dt) / AnimSeconds, 0, 1);
        // Подложка под схваченным значком проявляется за 0,15 с и так же гаснет после отпускания.
        _grab = Math.Clamp(_grab + (float)(_drag != null ? dt : -dt) / 0.15f, 0, 1);
        if (_grab <= 0 && _drag == null) _grabSlot = null;
        _slots.RemoveAll(sl => sl.Leaving && sl.Progress <= 0);

        // Места догоняют расчётные позиции: соседи плавно расступаются вокруг перетаскиваемого значка.
        Arrange();
        float k = (float)(1 - Math.Exp(-SlideSpeed * dt));
        foreach (var slot in _slots)
            if (slot != _drag?.Slot && slot.Pos is { } p)
                slot.Pos = Math.Abs(slot.Target - p) < 0.5f ? slot.Target : p + (slot.Target - p) * k;
        PaintFrame();
        if (!Moving) _frames.Stop();
    }

    // Скорость, с которой место догоняет свою позицию: за 1/60 с — около 23% пути.
    private const double SlideSpeed = 16;

    private const float Pad = 2;
    private const float VIconRow = 22, VTextRow = 17, VMoreRow = 15;

    /// <summary>ContentW — ширина того, что справа от значка: процент с молнией, батарейка или батарейка с процентом.</summary>
    private sealed record Item(DeviceBattery Dev, string Text, float IconW, float BadgeW, float TextW, float BoltW, float ContentW)
    {
        public Color Ink(Palette c) => c.LevelColors && OverlayStyle.LevelInk(Dev, c.Light) is Color ink ? ink : Dev.IsLow ? c.Low :
            Dev.Options.ColorRgb is int rgb ? Color.FromArgb(rgb | unchecked((int)0xff000000)) : c.Fg;
    }

    private sealed record Fonts(float IconSize, float BoltH, Font Text, Font Badge, StringFormat Format, float BatteryH);

    // Батарейка: ширина к высоте.
    private const float BatteryAspect = 0.56f;

    private sealed record Palette(bool Light, bool LevelColors)
    {
        public Color Fg => Light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(255, 255, 255, 255);
        public Color Low => Light ? Color.FromArgb(255, 196, 43, 28) : Color.FromArgb(255, 255, 153, 164);
        public Color Charge => Light ? Color.FromArgb(255, 15, 123, 15) : Color.FromArgb(255, 108, 203, 95);
    }

    private static Color Fade(Color c, float opacity) => Color.FromArgb((int)(c.A * opacity), c);

    /// <summary>
    /// Кадр: окно занимает всё свободное место на панели (оно прозрачное и пропускает мышь там, где пусто),
    /// а устройства стоят в начале, посередине или в конце этого места.
    /// </summary>
    private void Draw()
    {
        Arrange();
        foreach (var slot in _slots) slot.Pos ??= slot.Target;
        PaintFrame();
    }

    /// <summary>Расчётные позиции мест по текущему порядку и стадиям анимации.</summary>
    private void Arrange()
    {
        if (_scene is not { } sc) return;
        var layout = sc.Layout;
        float pad = Pad * sc.S;
        int slotLen = layout.SlotEnd - layout.SlotStart;

        float total = 0;
        for (int i = 0; i < _slots.Count; i++)
            total += (i > 0 ? sc.Gap * _slots[i].Size : 0) + _slots[i].Length * _slots[i].Size;
        // По центру — от середины полосы: при появлении устройства блок растёт в обе стороны.
        float pos = layout.Centered ? (slotLen - total) / 2 : layout.EndAligned ? slotLen - pad - total : pad;
        for (int i = 0; i < _slots.Count; i++)
        {
            if (i > 0) pos += sc.Gap * _slots[i].Size;
            _slots[i].Target = pos;
            pos += _slots[i].Length * _slots[i].Size;
        }
    }

    private void PaintFrame()
    {
        if (_scene is not { } sc || _slots.Count == 0)
        {
            SetHidden();
            return;
        }
        var layout = sc.Layout;
        int slotLen = layout.SlotEnd - layout.SlotStart;
        int across = layout.Vertical ? layout.Taskbar.Width : layout.Taskbar.Height;
        int w = layout.Vertical ? across : slotLen, h = layout.Vertical ? slotLen : across;

        // Всё, кроме схваченного значка, — отдельным слоем: под подложкой его покажем размытым, как сквозь матовое стекло.
        using var under = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = NewCanvas(under))
        {
            // Линии — посередине между соседями. Обычно по их текущим позициям, чтобы ехать вместе со значками;
            // пока значок тянут — по расчётным, чтобы отмечать, куда он встанет.
            if (sc.Separator == SeparatorStyle.Line)
                for (int i = 1; i < _slots.Count; i++)
                {
                    var prev = _slots[i - 1];
                    var next = _slots[i];
                    float prevAt = _drag == null ? prev.Pos ?? prev.Target : prev.Target;
                    float nextAt = _drag == null ? next.Pos ?? next.Target : next.Target;
                    DrawSeparator(g, (prevAt + prev.Length * prev.Size + nextAt) / 2, across, prev, next, sc);
                }
            foreach (var slot in _slots)
                if (slot != _grabSlot || _grab <= 0)
                    DrawSlot(g, slot, across, sc);
        }

        using var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = NewCanvas(bmp))
        {
            if (_grabSlot is { } grabbed && _grab > 0 && grabbed.Opacity > 0)
            {
                float at = grabbed.Pos ?? grabbed.Target;
                var rect = GrabRect(at, grabbed.Length, across, sc);
                using var path = RoundedRect(rect, 6 * sc.S);
                // Снаружи подложки — как есть; внутри — размытое (по мере проявления подложки).
                g.SetClip(path, CombineMode.Exclude);
                g.DrawImageUnscaled(under, 0, 0);
                g.ResetClip();
                g.SetClip(path);
                DrawFaded(g, under, 1 - _grab);
                var (blurred, origin) = Blurred(under, Rectangle.Round(rect), (int)MathF.Round(4 * sc.S));
                using (blurred)
                    DrawFaded(g, blurred, _grab, origin);
                g.ResetClip();
                DrawGrabBackground(g, path, sc);
                DrawSlot(g, grabbed, across, sc);
            }
            else
            {
                g.DrawImageUnscaled(under, 0, 0);
            }
        }

        if (layout.Vertical)
            Present(bmp, 0, layout.SlotStart - layout.Taskbar.Top, layout.Handle);
        else
            Present(bmp, layout.SlotStart - layout.Taskbar.Left, 0, layout.Handle);
    }

    private void DrawSlot(Graphics g, Slot slot, int across, Scene sc)
    {
        if (slot.Opacity <= 0) return;
        float at = slot.Pos ?? slot.Target;
        if (slot.Item != null || slot.More != null)
        {
            // Почти невидимая подложка: без неё клик между пикселями значка и текста ушёл бы панели задач.
            using var hit = new SolidBrush(Color.FromArgb(1, 0, 0, 0));
            if (sc.Layout.Vertical) g.FillRectangle(hit, 0, at, across, slot.Length);
            else g.FillRectangle(hit, at, 0, slot.Length, across);
        }
        if (sc.Layout.Vertical)
        {
            var state = g.Save();
            float needed = slot.Item is { } item ? Math.Max(item.IconW + item.BadgeW, item.ContentW)
                : g.MeasureString(slot.More!, sc.Fonts.Text, PointF.Empty, sc.Fonts.Format).Width;
            if (needed > across - 2)
            {
                g.TranslateTransform(across / 2f, 0);
                g.ScaleTransform((across - 2) / needed, 1);
                g.TranslateTransform(-across / 2f, 0);
            }
            DrawVertical(g, slot, at, across, sc);
            g.Restore(state);
        }
        else DrawHorizontal(g, slot, at, across, sc, _chargePhase);
    }

    private static void DrawFaded(Graphics g, Image image, float opacity, Point origin = default)
    {
        if (opacity <= 0) return;
        if (opacity >= 1)
        {
            g.DrawImageUnscaled(image, origin.X, origin.Y);
            return;
        }
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = opacity });
        g.DrawImage(image, new Rectangle(origin, image.Size), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attrs);
    }

    /// <summary>
    /// Кусок слоя, размытый тремя проходами прямоугольного фильтра (выходит почти как гауссово размытие).
    /// Слой с предумноженной альфой — поэтому края значков не темнеют.
    /// </summary>
    private static (Bitmap Image, Point Origin) Blurred(Bitmap layer, Rectangle area, int radius)
    {
        area.Inflate(radius * 2, radius * 2);
        area.Intersect(new Rectangle(Point.Empty, layer.Size));
        var piece = layer.Clone(area, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        if (radius < 1 || area.Width < 2 || area.Height < 2) return (piece, area.Location);

        var data = piece.LockBits(new Rectangle(Point.Empty, piece.Size), System.Drawing.Imaging.ImageLockMode.ReadWrite,
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        int w = piece.Width, h = piece.Height, stride = data.Stride;
        var px = new byte[stride * h];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
        var tmp = new byte[px.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            BoxPass(px, tmp, w, h, stride, radius, horizontal: true);
            BoxPass(tmp, px, w, h, stride, radius, horizontal: false);
        }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
        piece.UnlockBits(data);
        return (piece, area.Location);
    }

    private static void BoxPass(byte[] src, byte[] dst, int w, int h, int stride, int r, bool horizontal)
    {
        int lines = horizontal ? h : w, len = horizontal ? w : h;
        int Index(int line, int i) => horizontal ? line * stride + i * 4 : i * stride + line * 4;
        int window = 2 * r + 1;
        Span<int> sum = stackalloc int[4];
        for (int line = 0; line < lines; line++)
        {
            sum.Clear();
            // Края продолжаем крайним пикселем.
            for (int i = -r; i <= r; i++)
            {
                int k = Index(line, Math.Clamp(i, 0, len - 1));
                for (int c = 0; c < 4; c++) sum[c] += src[k + c];
            }
            for (int i = 0; i < len; i++)
            {
                int k = Index(line, i);
                for (int c = 0; c < 4; c++) dst[k + c] = (byte)(sum[c] / window);
                int add = Index(line, Math.Min(i + r + 1, len - 1)), drop = Index(line, Math.Max(i - r, 0));
                for (int c = 0; c < 4; c++) sum[c] += src[add + c] - src[drop + c];
            }
        }
    }

    // Схваченный значок и стадия его подложки (0 — нет, 1 — видна полностью).
    private Slot? _grabSlot;
    private float _grab;

    private static RectangleF GrabRect(float at, float length, int across, Scene sc)
    {
        float s = sc.S, padAlong = 7 * s, padAcross = 5 * s;
        return sc.Layout.Vertical
            ? new RectangleF(padAcross, at - padAlong, across - 2 * padAcross, length + 2 * padAlong)
            : new RectangleF(at - padAlong, padAcross, length + 2 * padAlong, across - 2 * padAcross);
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float r)
    {
        var path = new GraphicsPath();
        path.AddArc(rect.Left, rect.Top, 2 * r, 2 * r, 180, 90);
        path.AddArc(rect.Right - 2 * r, rect.Top, 2 * r, 2 * r, 270, 90);
        path.AddArc(rect.Right - 2 * r, rect.Bottom - 2 * r, 2 * r, 2 * r, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - 2 * r, 2 * r, 2 * r, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Матовая подложка: заливка поверх размытого и тонкая светлая обводка, как у стеклянных элементов Windows 11.</summary>
    private void DrawGrabBackground(Graphics g, GraphicsPath path, Scene sc)
    {
        bool light = sc.Layout.LightTheme;
        using var fill = new SolidBrush(Fade(light ? Color.FromArgb(150, 249, 249, 249) : Color.FromArgb(150, 60, 60, 60), _grab));
        g.FillPath(fill, path);
        using var stroke = new Pen(Fade(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(45, 255, 255, 255), _grab), Math.Max(1, MathF.Round(sc.S)));
        g.DrawPath(stroke, path);
    }

    // Перетаскивание значков мышью. Порог — чтобы обычный клик не сдвигал значок.
    private sealed record DragState(Slot Slot, float GrabOffset, float StartAt)
    {
        public bool Started { get; set; }
    }

    private DragState? _drag;

    /// <summary>Пользователь перетащил значок: новый порядок Id видимых устройств.</summary>
    public event Action<IReadOnlyList<string>>? Reordered;
    public event Action? OverviewRequested;

    private float Along(MouseEventArgs e) => _scene?.Layout.Vertical == true ? e.Y : e.X;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        float at = Along(e);
        var slot = _slots.FirstOrDefault(sl => sl.Item != null && !sl.Leaving && sl.Pos is { } p && at >= p && at <= p + sl.Length);
        Hover(null);
        if (slot == null)
        {
            if (_slots.Any(sl => sl.More != null && !sl.Leaving && sl.Pos is { } p && at >= p && at <= p + sl.Length))
                OverviewRequested?.Invoke();
            return;
        }
        _drag = new DragState(slot, at - slot.Pos!.Value, at);
        _grabSlot = slot;
        Capture = true;
        EnsureFrames();
    }

    // Подсказка при наведении: с батарейкой без числа не видно ни процента, ни названия.
    private readonly TaskbarTooltip _tip = new();
    private readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 400 };
    private Slot? _hover;

    private void Hover(Slot? slot)
    {
        if (slot == _hover) return;
        _tip.Hide();
        _hoverTimer.Stop();
        _hover = slot;
        if (slot != null) _hoverTimer.Start();
    }

    private void OnHoverTick(object? sender, EventArgs e)
    {
        _hoverTimer.Stop();
        if (_hover?.Item is not { } it || _scene is not { } sc || _hover.Pos is not { } at) return;
        string text = DeviceTrayIcons.Tooltip(it.Dev);
        var layout = sc.Layout;
        var screen = Screen.FromRectangle(layout.Taskbar).Bounds;
        int gap = (int)(8 * layout.Dpi / 96f);
        // Середина устройства на экране (окно блока начинается с SlotStart).
        float middle = layout.SlotStart + at + _hover.Length / 2;
        Point anchor;
        AnchorStyles side;
        if (layout.Vertical)
        {
            // Панель сбоку — подсказка с внутренней стороны, напротив устройства.
            bool left = layout.Taskbar.Left - screen.Left < screen.Right - layout.Taskbar.Right;
            anchor = new Point(left ? layout.Taskbar.Right + gap : layout.Taskbar.Left - gap, (int)middle);
            side = left ? AnchorStyles.Right : AnchorStyles.Left;
        }
        else
        {
            // Панель снизу — подсказка над ней, сверху — под ней.
            bool bottom = layout.Taskbar.Top - screen.Top > screen.Bottom - layout.Taskbar.Bottom;
            anchor = new Point((int)middle, bottom ? layout.Taskbar.Top - gap : layout.Taskbar.Bottom + gap);
            side = bottom ? AnchorStyles.Top : AnchorStyles.Bottom;
        }
        _tip.ShowAt(text, anchor, side, layout.LightTheme, layout.Dpi);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Hover(null);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag == null)
        {
            float a = Along(e);
            Hover(_slots.FirstOrDefault(sl => sl.Item != null && !sl.Leaving && sl.Pos is { } p && a >= p && a <= p + sl.Length));
            return;
        }
        Hover(null);
        if (_drag is not { } d || _scene is not { } sc) return;
        float at = Along(e);
        if (!d.Started)
        {
            if (Math.Abs(at - d.StartAt) < 5 * sc.S) return;
            d.Started = true;
            Cursor = Cursors.SizeAll;
        }

        int slotLen = sc.Layout.SlotEnd - sc.Layout.SlotStart;
        d.Slot.Pos = Math.Clamp(at - d.GrabOffset, 0, slotLen - d.Slot.Length);

        // Край значка зашёл за середину соседа — меняемся местами. «+N» всегда остаётся последним.
        float lo = d.Slot.Pos.Value, hi = lo + d.Slot.Length;
        int i = _slots.IndexOf(d.Slot);
        while (i + 1 < _slots.Count && _slots[i + 1].Item != null && hi > _slots[i + 1].Target + _slots[i + 1].Length / 2)
        {
            (_slots[i], _slots[i + 1]) = (_slots[i + 1], _slots[i]);
            i++;
            Arrange();
        }
        while (i > 0 && _slots[i - 1].Item != null && lo < _slots[i - 1].Target + _slots[i - 1].Length / 2)
        {
            (_slots[i], _slots[i - 1]) = (_slots[i - 1], _slots[i]);
            i--;
            Arrange();
        }
        EnsureFrames();
        Arrange();
        PaintFrame();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag is not { } d) return;
        _drag = null;
        Capture = false;
        Cursor = Cursors.Default;
        EnsureFrames();
        if (!d.Started)
        {
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
                OverviewRequested?.Invoke();
            return;
        }
        // Значок доезжает до своего нового места, порядок сохраняет приложение.
        EnsureFrames();
        Reordered?.Invoke(_slots.Where(sl => sl.Item != null && !sl.Leaving).Select(sl => sl.Key).ToList());
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        // Захват мыши отобрали (Alt+Tab, всплывающее окно) — отпускаем значок там, где он есть.
        if (_drag != null && !Capture) OnMouseUp(new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));
    }

    /// <summary>
    /// Тонкая линия посередине отступа, поперёк панели. Появляется и исчезает вместе с соседом:
    /// пока его место раздвигается, линия проявляется.
    /// </summary>
    private static void DrawSeparator(Graphics g, float at, int across, Slot prev, Slot next, Scene sc)
    {
        float s = sc.S;
        float length = (sc.Layout.Vertical ? 22 : 20) * s;
        float thick = Math.Max(1, MathF.Round(s * sc.Style.LineWidth));
        // Линия видна не сильнее соседей: без этого при появлении блока успевали мелькнуть одни линии без значков.
        float opacity = Math.Min(prev.Opacity, next.Opacity);
        if (opacity <= 0) return;
        var ink = sc.Style.LineColor is int rgb ? Color.FromArgb(rgb | unchecked((int)0xff000000))
            : Color.FromArgb(sc.Layout.LightTheme ? 70 : 85, sc.Colors.Fg);
        using var brush = new SolidBrush(Fade(ink, opacity));
        float lo = (across - length) / 2f;
        // Целые пиксели — иначе сглаживание размывает линию в две бледные.
        if (sc.Layout.Vertical)
            g.FillRectangle(brush, MathF.Round(lo), MathF.Round(at - thick / 2), MathF.Round(length), thick);
        else
            g.FillRectangle(brush, MathF.Round(at - thick / 2), MathF.Round(lo), thick, MathF.Round(length));
    }

    /// <summary>Горизонтальная панель: значок, подпись, процент, молния — в строку.</summary>
    private static void DrawHorizontal(Graphics g, Slot slot, float x, int height, Scene sc, int phase)
    {
        float s = sc.S, a = slot.Opacity * (slot.Item?.Dev.Sleeping == true ? .5f : 1f);
        var c = sc.Colors;
        var f = sc.Fonts;
        if (slot.Item is not { } it)
        {
            using var moreBrush = new SolidBrush(Fade(Color.FromArgb(190, c.Fg), a));
            DrawCentered(g, slot.More!, f.Text, moreBrush, x, height, f.Format);
            return;
        }

        using var brush = new SolidBrush(Fade(it.Ink(c), a));
        if (it.IconW > 0) DeviceIcons.Draw(g, it.Dev, x, (height - f.IconSize) / 2f, f.IconSize, brush);
        float cx = x + it.IconW;
        if (it.BadgeW > 0)
        {
            using var badgeBrush = new SolidBrush(Fade(Color.FromArgb(190, it.Ink(c)), a));
            DrawCentered(g, it.Dev.Badge!, f.Badge, badgeBrush, cx + 3 * s, height, f.Format);
            cx += it.BadgeW + 1 * s;
        }
        if (it.ContentW == 0) return;
        if (it.IconW > 0) cx += 5 * s;
        if (it.Dev.Options.Format == DeviceFormat.Default && sc.Charge != ChargeDisplay.Percent)
        {
            DrawBattery(g, it, cx, height / 2f, sc, a, phase);
            if (sc.Charge != ChargeDisplay.Both) return;
            cx += f.BatteryH * BatteryAspect + 5 * s;
        }
        DrawCentered(g, it.Text, f.Text, brush, cx, height, f.Format);
        if (it.BoltW > 0)
        {
            using var boltBrush = new SolidBrush(Fade(c.Charge, a));
            DeviceIcons.DrawBolt(g, cx + it.TextW + 2 * s, (height - f.BoltH) / 2f, f.BoltH, boltBrush);
        }
    }

    /// <summary>
    /// Вертикальная батарейка с тремя делениями (больше 66% — три, больше 33% — два, иначе одно). При 20% и ниже — красная.
    /// Во время зарядки деления зелёные и по очереди загораются снизу вверх, начиная с текущего уровня.
    /// </summary>
    private static void DrawBattery(Graphics g, Item it, float x, float centerY, Scene sc, float opacity, int phase)
    {
        float s = sc.S, h = sc.Fonts.BatteryH, w = h * BatteryAspect;
        var c = sc.Colors;
        bool charging = it.Dev.State == ChargeState.Charging;
        var outline = Fade(it.Ink(c), opacity);
        var fill = Fade(charging ? c.Charge : it.Ink(c), opacity);

        if (sc.Charge == ChargeDisplay.Ring)
        {
            float strokeWidth = Math.Max(1.5f, h * .16f);
            var circle = new RectangleF(x + strokeWidth/2, centerY - (h-strokeWidth)/2, h-strokeWidth, h-strokeWidth);
            using var track = new Pen(Fade(Color.FromArgb(70, c.Fg), opacity), strokeWidth);
            g.DrawEllipse(track, circle);
            if (it.Dev.Percent is int percent && percent > 0)
            {
                using var arc = new Pen(fill, strokeWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(arc, circle, -90, 3.6f * percent);
            }
            return;
        }

        float capH = Math.Max(1.5f, h * 0.11f), stroke = Math.Max(1f, 1.3f * s);
        float top = centerY - h / 2, bodyTop = top + capH;
        var body = new RectangleF(x + stroke / 2, bodyTop + stroke / 2, w - stroke, h - capH - stroke);
        using (var pen = new Pen(outline, stroke))
        using (var path = RoundedRect(body, Math.Min(2.2f * s, body.Width / 3)))
            g.DrawPath(pen, path);
        using (var cap = new SolidBrush(outline))
            g.FillRectangle(cap, x + w * 0.3f, top, w * 0.4f, capH + stroke / 2);

        int level = it.Dev.Percent switch { null => 0, > 66 => 3, > 33 => 2, > 0 => 1, _ => 0 };
        int lit = level;
        if (charging)
        {
            // Хотя бы одно деление «бежит», даже когда батарея почти полная.
            int from = Math.Min(level, 2);
            lit = from + phase % (4 - from);
        }

        float inset = stroke + Math.Max(1f, 1.1f * s), segGap = Math.Max(1f, 1.1f * s);
        float innerTop = body.Top + inset - stroke / 2, innerBottom = body.Bottom - inset + stroke / 2;
        float segH = (innerBottom - innerTop - 2 * segGap) / 3;
        using var segBrush = new SolidBrush(fill);
        for (int i = 0; i < lit; i++)
        {
            float bottom = innerBottom - i * (segH + segGap);
            g.FillRectangle(segBrush, body.Left + inset - stroke / 2, bottom - segH, body.Width - 2 * inset + stroke, segH);
        }
    }

    /// <summary>Вертикальная панель (сбоку): у каждого устройства две строки — значок с подписью и процент.</summary>
    private void DrawVertical(Graphics g, Slot slot, float y, int width, Scene sc)
    {
        float s = sc.S, a = slot.Opacity * (slot.Item?.Dev.Sleeping == true ? .5f : 1f);
        float iconRow = VIconRow * s, textRow = sc.TextRow;
        var c = sc.Colors;
        var f = sc.Fonts;
        if (slot.Item is not { } it)
        {
            using var moreBrush = new SolidBrush(Fade(Color.FromArgb(190, c.Fg), a));
            float mw = g.MeasureString(slot.More!, f.Text, PointF.Empty, f.Format).Width;
            DrawInRow(g, slot.More!, f.Text, moreBrush, (width - mw) / 2f, y, sc.MoreRow, f.Format);
            return;
        }

        using var brush = new SolidBrush(Fade(it.Ink(c), a));

        // Строка 1: значок (+ подпись PS/XB), по центру панели.
        if (it.IconW == 0) iconRow = 0;
        float row1 = it.IconW + it.BadgeW;
        float x1 = (width - row1) / 2f;
        if (it.IconW > 0) DeviceIcons.Draw(g, it.Dev, x1, y + (iconRow - f.IconSize) / 2f, f.IconSize, brush);
        if (it.BadgeW > 0)
        {
            using var badgeBrush = new SolidBrush(Fade(Color.FromArgb(190, it.Ink(c)), a));
            DrawInRow(g, it.Dev.Badge!, f.Badge, badgeBrush, x1 + it.IconW + 2 * s, y, iconRow, f.Format);
        }

        // Строка 2: процент (+ молния), батарейка или батарейка с процентом — по центру панели.
        if (it.ContentW == 0) return;
        float row2 = it.ContentW;
        float x2 = (width - row2) / 2f;
        if (it.Dev.Options.Format == DeviceFormat.Default && sc.Charge != ChargeDisplay.Percent)
        {
            DrawBattery(g, it, x2, y + iconRow + textRow / 2, sc, a, _chargePhase);
            if (sc.Charge != ChargeDisplay.Both) return;
            x2 += f.BatteryH * BatteryAspect + 5 * s;
        }
        DrawInRow(g, it.Text, f.Text, brush, x2, y + iconRow, textRow, f.Format);
        if (it.BoltW > 0)
        {
            using var boltBrush = new SolidBrush(Fade(c.Charge, a));
            DeviceIcons.DrawBolt(g, x2 + it.TextW + 2 * s, y + iconRow + (textRow - f.BoltH) / 2f, f.BoltH, boltBrush);
        }
    }

    private static Graphics NewCanvas(Bitmap bmp)
    {
        var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        return g;
    }

    /// <summary>Текст, выровненный по вертикали внутри строки высотой rowHeight, начиная с y.</summary>
    private static void DrawInRow(Graphics g, string text, Font font, Brush brush, float x, float y, float rowHeight, StringFormat fmt)
    {
        var size = g.MeasureString(text, font, PointF.Empty, fmt);
        g.DrawString(text, font, brush, x, y + (rowHeight - size.Height) / 2f, fmt);
    }

    private static void DrawCentered(Graphics g, string text, Font font, Brush brush, float x, int height, StringFormat fmt)
    {
        var size = g.MeasureString(text, font, PointF.Empty, fmt);
        g.DrawString(text, font, brush, x, (height - size.Height) / 2f, fmt);
    }

    /// <summary>x, y — в координатах панели задач.</summary>
    private void Present(Bitmap bmp, int x, int y, IntPtr taskbar)
    {
        AttachTo(taskbar);
        if (IsDetached || IsOrphaned || !Native.SetWindowPos(Handle, Native.HWND_TOP, x, y, bmp.Width, bmp.Height,
            Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER))
        {
            SetHidden();
            return;
        }

        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        IntPtr memDc = Native.CreateCompatibleDC(screenDc);
        IntPtr hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr old = Native.SelectObject(memDc, hBitmap);
        try
        {
            var size = new Native.SIZE(bmp.Width, bmp.Height);
            var src = new Native.POINT(0, 0);
            var blend = new Native.BLENDFUNCTION
            {
                BlendOp = Native.AC_SRC_OVER,
                SourceConstantAlpha = 255,
                AlphaFormat = Native.AC_SRC_ALPHA,
            };
            if (!Native.UpdateLayeredWindow(Handle, screenDc, IntPtr.Zero, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA))
            {
                Log.Write($"UpdateLayeredWindow failed: {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
                SetHidden();
                return;
            }
        }
        finally
        {
            Native.SelectObject(memDc, old);
            Native.DeleteObject(hBitmap);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (!_visibleOnScreen)
        {
            Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE);
            _visibleOnScreen = true;
        }
    }

    private void AttachTo(IntPtr taskbar)
    {
        if (_parent == taskbar) return;

        long style = Native.GetWindowLongPtr(Handle, Native.GWL_STYLE).ToInt64();
        style = (style & ~Native.WS_POPUP) | Native.WS_CHILD;
        Native.SetWindowLongPtr(Handle, Native.GWL_STYLE, new IntPtr(style));
        if (Native.SetParent(Handle, taskbar) == IntPtr.Zero)
            Log.Write($"SetParent failed: {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
        _parent = taskbar;
        Log.Write($"attached to taskbar 0x{taskbar.ToInt64():X}");
    }

    private void SetHidden()
    {
        if (!_visibleOnScreen) return;
        Native.ShowWindow(Handle, Native.SW_HIDE);
        _visibleOnScreen = false;
    }

    internal static char Glyph(DeviceKind kind) => kind switch
    {
        DeviceKind.Mouse => GlyphMouse,
        DeviceKind.Keyboard => GlyphKeyboard,
        DeviceKind.Gamepad => GlyphGamepad,
        DeviceKind.Headset => GlyphHeadset,
        _ => GlyphOther,
    };

    internal static string PickFontName(params string[] names) => PickFont(names);

    private static string PickFont(params string[] names)
    {
        using var installed = new InstalledFontCollection();
        foreach (var name in names)
            if (installed.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return name;
        return SystemFonts.DefaultFont.Name;
    }
}
