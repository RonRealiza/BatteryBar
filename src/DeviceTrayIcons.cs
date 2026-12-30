using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BatteryBar;

/// <summary>
/// По иконке в трее на каждое устройство: процент цифрами, название — в подсказке.
/// Работаем напрямую через Shell_NotifyIcon, а не NotifyIcon: у каждой иконки постоянный uID (из Id устройства),
/// чтобы Windows запоминала, что пользователь вынес её из скрытой области трея.
/// </summary>
internal sealed class DeviceTrayIcons : NativeWindow, IDisposable
{
    private const uint CallbackMessage = 0x8000 + 1; // WM_APP + 1
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;

    private readonly TrayMenu _menu;
    private readonly Action _onClick;
    private readonly uint _taskbarCreated;
    private readonly Dictionary<string, (uint Uid, IntPtr Icon, string Key)> _icons = new();
    private IReadOnlyList<DeviceBattery> _devices = Array.Empty<DeviceBattery>();

    /// <param name="menu">Меню по правому клику.</param>
    /// <param name="onClick">Действие по левому клику (открыть настройки).</param>
    public DeviceTrayIcons(TrayMenu menu, Action onClick)
    {
        _menu = menu;
        _onClick = onClick;
        _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        // Обычное скрытое окно верхнего уровня: только такие получают широковещательное TaskbarCreated.
        CreateHandle(new CreateParams { Caption = "BatteryBar.Tray" });
        Activity = new G75Activity(Handle);
    }

    internal G75Activity Activity { get; }
    private bool _levelColors;
    public void Update(IReadOnlyList<DeviceBattery> devices, bool levelColors)
    {
        _levelColors = levelColors;
        _devices = devices;
        bool light = TaskbarLocator.IsLightTheme();
        var wanted = devices.Select(d => d.Id).ToHashSet();

        foreach (var id in _icons.Keys.Where(id => !wanted.Contains(id)).ToList())
            Remove(id);

        foreach (var d in devices)
        {
            string key = $"{levelColors}|{d.LowLevel}|{d.CriticalLevel}|{d.Percent}|{d.State}|{d.Name}|{light}|{L.Current}|{d.Sleeping}|{d.IsLow}|{d.Icon}|{d.Options.Format}|{d.Options.ColorRgb}|{Tooltip(d)}";
            if (_icons.TryGetValue(d.Id, out var existing) && existing.Key == key) continue;

            IntPtr icon = RenderIcon(d, light, levelColors);
            var data = Data(existing.Uid != 0 ? existing.Uid : UidFor(d.Id), icon, Tooltip(d));
            bool added = existing.Uid != 0 && Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref data);
            if (!added) Native.Shell_NotifyIcon(Native.NIM_ADD, ref data);

            if (existing.Icon != IntPtr.Zero) Native.DestroyIcon(existing.Icon);
            _icons[d.Id] = (data.uID, icon, key);
        }
    }

    private void Remove(string id)
    {
        var (uid, icon, _) = _icons[id];
        var data = Data(uid, IntPtr.Zero, "");
        data.uFlags = 0;
        Native.Shell_NotifyIcon(Native.NIM_DELETE, ref data);
        if (icon != IntPtr.Zero) Native.DestroyIcon(icon);
        _icons.Remove(id);
    }

    private Native.NOTIFYICONDATA Data(uint uid, IntPtr icon, string tip) => new()
    {
        cbSize = Marshal.SizeOf<Native.NOTIFYICONDATA>(),
        hWnd = Handle,
        uID = uid,
        uFlags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP,
        uCallbackMessage = CallbackMessage,
        hIcon = icon,
        szTip = tip.Length > 127 ? tip[..127] : tip,
        szInfo = "",
        szInfoTitle = "",
    };

    /// <summary>Постоянный номер иконки по Id устройства (FNV-1a), чтобы он не зависел от порядка подключения.</summary>
    private static uint UidFor(string id)
    {
        uint hash = 2166136261;
        foreach (char c in id)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return 1000 + hash % 1_000_000;
    }

    /// <summary>«Название: 86%, заряжается» — для значков в трее и подсказки у блока на панели задач.</summary>
    internal static string Tooltip(DeviceBattery d)
    {
        string percent = d.Percent is { } p ? $"{p}%" : "?";
        string detail = $"{d.Name}: {percent} · {L.Status(d)} · {L.Detail(d)}";
        return d.Remaining is TimeSpan time
            ? $"{detail}\n{L.Estimate(time)} · {L.ForecastDetail(d.Confidence)}" : detail;
    }

    /// <summary>
    /// Иконка: значок устройства сверху и полоска заряда снизу. Полоска обычного цвета темы,
    /// зелёная во время зарядки и красная при низком заряде; точный процент — в подсказке.
    /// </summary>
    private static IntPtr RenderIcon(DeviceBattery d, bool light, bool levelColors)
    {
        int size = SystemInformation.SmallIconSize.Width;

        var fg = light ? Color.FromArgb(255, 0, 0, 0) : Color.White;
        if (d.Options.ColorRgb is int rgb) fg = Color.FromArgb(rgb | unchecked((int)0xff000000));
        var barColor = d.State == ChargeState.Charging
            ? (light ? Color.FromArgb(255, 15, 123, 15) : Color.FromArgb(255, 108, 203, 95))
            : d.IsLow
                ? OverlayStyle.WarningInk(d, light)
                : fg;
        if (levelColors && OverlayStyle.LevelInk(d, light) is Color color) fg = barColor = color;
        if (d.Sleeping)
        {
            fg = Color.FromArgb(135, fg);
            barColor = Color.FromArgb(135, barColor);
        }
        var trackColor = Color.FromArgb(light ? 70 : 90, fg);

        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            int h = Math.Max(2, (int)Math.Round(size * 0.16) - 1);
            using var brush = new SolidBrush(d.IsLow ? barColor : fg);
            if (d.Options.Format != DeviceFormat.Default)
            {
                bool both = d.Options.Format == DeviceFormat.Both;
                float box = both ? size * .48f : size;
                if (d.Options.Format != DeviceFormat.Percent)
                    DeviceIcons.Draw(g, d, (size - box) / 2f, 0, box, brush);
                if (d.Options.Format != DeviceFormat.Icon)
                {
                    string value = d.Percent?.ToString() ?? "–";
                    using var font = new Font("Segoe UI", size * (both ? .45f : value.Length == 3 ? .52f : .76f),
                        FontStyle.Bold, GraphicsUnit.Pixel);
                    using var fmt = new StringFormat(StringFormat.GenericTypographic)
                        { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString(value, font, brush, new PointF(size / 2f, size * (both ? .73f : .5f)), fmt);
                }
                return bmp.GetHicon();
            }
            float iconSize = size - h - 1;
            DeviceIcons.Draw(g, d, (size - iconSize) / 2f, 0, iconSize, brush);

            // Полоска заряда во всю ширину внизу.
            g.SmoothingMode = SmoothingMode.None;
            int y = size - h;
            using (var track = new SolidBrush(trackColor))
                g.FillRectangle(track, 0, y, size, h);
            if (d.Percent is { } p && p > 0)
            {
                int w = Math.Max(1, (int)Math.Round(size * p / 100.0));
                using var fill = new SolidBrush(barColor);
                g.FillRectangle(fill, 0, y, w, h);
            }
        }
        return bmp.GetHicon();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x00FF) Activity?.OnInput(m.LParam);
        else if (m.Msg == (int)_taskbarCreated)
        {
            // Проводник перезапустился — иконки пропали, добавляем заново.
            foreach (var id in _icons.Keys.ToList())
            {
                Native.DestroyIcon(_icons[id].Icon);
                _icons.Remove(id);
            }
            Update(_devices, _levelColors);
        }
        else if (m.Msg == CallbackMessage && (int)m.LParam == WM_RBUTTONUP)
        {
            _menu.Show();
        }
        else if (m.Msg == CallbackMessage && (int)m.LParam == WM_LBUTTONUP)
        {
            _onClick();
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        foreach (var id in _icons.Keys.ToList())
            Remove(id);
        DestroyHandle();
    }
}
