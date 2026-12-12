using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BatteryBar;

/// <summary>
/// Где на панели задач рисовать блок. Vertical — панель стоит сбоку (слева или справа).
/// Координаты вдоль панели — экранные физические пиксели: X у горизонтальной, Y у вертикальной.
/// LeftZone — свободное место до «Пуска» (за погодой, если она в начале), RightZone — от последнего приложения до трея
/// (или до погоды, если она в конце). Slot — где рисовать сейчас (см. Place); EndAligned — прижимать к концу полосы.
/// Monitor — имя дисплея Windows (\\.\DISPLAY1), по нему запоминается выбор мониторов.
/// </summary>
internal sealed record TaskbarLayout(
    IntPtr Handle,
    string Monitor,
    bool IsPrimary,
    Rectangle Taskbar,
    bool Vertical,
    int Dpi,
    (int Start, int End) LeftZone,
    (int Start, int End) RightZone,
    bool LightTheme)
{
    public int SlotStart { get; init; }
    public int SlotEnd { get; init; }
    public bool EndAligned { get; init; }
    public bool Centered { get; init; }

    /// <summary>
    /// Раскладка с выбранным местом. Если в нужной зоне не хватает места (панель выровнена по левому краю
    /// и «Пуск» стоит у самого края, или приложений так много, что до трея ничего не осталось) — берём другую.
    /// </summary>
    /// <param name="edgeOffset">Дополнительный отступ от погоды или трея (пиксели при 100% масштабе).</param>
    public TaskbarLayout Place(TaskbarPosition position, int edgeOffset = 0)
    {
        int min = 60 * Dpi / 96;
        bool left = position is TaskbarPosition.AfterWidgets or TaskbarPosition.CenterLeft or TaskbarPosition.BeforeStart;
        bool centered = position is TaskbarPosition.CenterLeft or TaskbarPosition.CenterRight;
        bool atEnd = position is TaskbarPosition.BeforeStart or TaskbarPosition.BeforeTray;
        var zone = left ? LeftZone : RightZone;
        if (zone.End - zone.Start < min)
        {
            // В другой зоне встаём посередине, если так и просили, иначе у её дальнего края: у трея или сразу за погодой.
            left = !left;
            atEnd = !left && !centered;
            zone = left ? LeftZone : RightZone;
        }
        else if (edgeOffset > 0)
        {
            // Отступ съедает место с нужной стороны, но не меньше, чем нужно для одного устройства.
            int offset = Math.Min(edgeOffset * Dpi / 96, Math.Max(0, zone.End - zone.Start - min));
            if (position == TaskbarPosition.AfterWidgets) zone.Start += offset;
            else if (position == TaskbarPosition.BeforeTray) zone.End -= offset;
        }
        return this with { SlotStart = zone.Start, SlotEnd = zone.End, EndAligned = atEnd, Centered = centered };
    }
}

internal static class TaskbarLocator
{
    // UI Automation изредка не находит кнопки (панель перерисовывается), а у автоматически скрываемой панели
    // они уезжают за край экрана. Тогда берём последние зоны, найденные на полностью видимой панели того же размера.
    // Зоны храним от начала панели: панель ездит, а наш блок — её дочернее окно и ездит вместе с ней.
    private static readonly Dictionary<IntPtr, (Size Size, (int Start, int End) Left, (int Start, int End) Right)> LastGood = new();

    /// <summary>Главная панель задач и панели на остальных мониторах.</summary>
    public static List<TaskbarLayout> LocateAll()
    {
        bool light = IsLightTheme();
        var result = new List<TaskbarLayout>();

        var primary = Native.FindWindow("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero && Locate(primary, true, light) is { } main)
            result.Add(main);

        var secondary = IntPtr.Zero;
        while ((secondary = Native.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            if (Locate(secondary, false, light) is { } extra)
                result.Add(extra);
        }
        return result;
    }

    private static TaskbarLayout? Locate(IntPtr taskbar, bool isPrimary, bool light)
    {
        if (!Native.GetWindowRect(taskbar, out var r))
            return null;

        var tb = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        bool vertical = tb.Height > tb.Width;
        string monitor = Screen.FromRectangle(tb).DeviceName;
        int dpi = (int)Native.GetDpiForWindow(taskbar);
        if (dpi <= 0) dpi = 96;
        int margin = 8 * dpi / 96;
        if (TaskbarCompatibility.Classic)
            return LocateClassic(taskbar, monitor, isPrimary, tb, vertical, dpi, light);

        Rectangle? widgets = null, start = null;
        var buttons = new List<(string Id, string Class, Rectangle Bounds)>();
        try
        {
            // Все кнопки панели одним запросом (~25 мс): погода, «Пуск», поиск, приложения, значки трея.
            var root = AutomationElement.FromHandle(taskbar);
            var found = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement el in found)
            {
                var b = el.Current.BoundingRectangle;
                if (b.IsEmpty || b.Width < 1 || b.Height < 1) continue;
                buttons.Add((el.Current.AutomationId, el.Current.ClassName,
                    Rectangle.FromLTRB((int)b.Left, (int)b.Top, (int)b.Right, (int)b.Bottom)));
            }
            // Кнопка погоды может быть и на дополнительных панелях — зависит от версии Windows и настроек.
            widgets = buttons.Where(b => b.Id == "WidgetsButton").Select(b => (Rectangle?)b.Bounds).FirstOrDefault();
            start = buttons.Where(b => b.Id == "StartButton").Select(b => (Rectangle?)b.Bounds).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Log.Error("uia", ex);
        }

        // Автоскрытие: панель спрятана за краем экрана или выезжает — её кнопки нельзя мерить, берём запомненное.
        int origin = vertical ? tb.Top : tb.Left;
        bool fullyVisible = Screen.FromRectangle(tb).Bounds.Contains(tb);
        if (start == null || !fullyVisible)
        {
            if (LastGood.TryGetValue(taskbar, out var last) && last.Size == tb.Size)
                return new TaskbarLayout(taskbar, monitor, isPrimary, tb, vertical, dpi,
                    (last.Left.Start + origin, last.Left.End + origin), (last.Right.Start + origin, last.Right.End + origin), light);
            if (start == null) return null;
        }

        // Дальше всё считаем вдоль панели: у горизонтальной это X (слева направо), у вертикальной — Y (сверху вниз).
        int Lo(Rectangle x) => vertical ? x.Top : x.Left;
        int Hi(Rectangle x) => vertical ? x.Bottom : x.Right;
        int center = Lo(tb) + (vertical ? tb.Height : tb.Width) / 2;
        bool widgetsFirst = widgets is { } wf && Hi(wf) < center;

        // Трей (на дополнительных панелях — только часы): самая первая его кнопка во второй половине панели.
        // Окна часов на дополнительной панели Windows 11 нет — там они видны только через UI Automation.
        // Если кнопок не нашлось — окно трея, а без него — конец панели.
        int trayLo = buttons.Where(b => b.Class.StartsWith("SystemTray", StringComparison.Ordinal) && Lo(b.Bounds) > center)
            .Select(b => (int?)Lo(b.Bounds)).Min()
            ?? (Native.FindWindowEx(taskbar, IntPtr.Zero, isPrimary ? "TrayNotifyWnd" : "ClockButton", null) is var trayWnd
                && trayWnd != IntPtr.Zero && Native.GetWindowRect(trayWnd, out var tr)
                ? Lo(Rectangle.FromLTRB(tr.Left, tr.Top, tr.Right, tr.Bottom))
                : Hi(tb));
        // Погода в конце панели (панель выровнена по левому краю) стоит перед треем.
        int rightEnd = widgets is { } wl && !widgetsFirst ? Math.Min(Lo(wl), trayLo) : trayLo;

        // Конец «Пуска», поиска, представления задач и закреплённых приложений — всё между «Пуском» и треем.
        int appsEnd = buttons
            .Where(b => b.Id != "WidgetsButton" && !b.Class.StartsWith("SystemTray", StringComparison.Ordinal)
                        && Lo(b.Bounds) >= Lo(start.Value) && Hi(b.Bounds) <= rightEnd)
            .Select(b => Hi(b.Bounds))
            .DefaultIfEmpty(Hi(start.Value))
            .Max();

        var leftZone = (Start: (widgetsFirst ? Hi(widgets!.Value) : Lo(tb)) + margin, End: Lo(start.Value) - margin);
        var rightZone = (Start: appsEnd + margin, End: rightEnd - margin);

        if (fullyVisible)
            LastGood[taskbar] = (tb.Size, (leftZone.Start - origin, leftZone.End - origin), (rightZone.Start - origin, rightZone.End - origin));
        return new TaskbarLayout(taskbar, monitor, isPrimary, tb, vertical, dpi, leftZone, rightZone, light);
    }

    private static TaskbarLayout? LocateClassic(IntPtr bar, string monitor, bool primary,
        Rectangle bounds, bool vertical, int dpi, bool light)
    {
        try
        {
            var root = AutomationElement.FromHandle(bar);
            var list = root.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ClassNameProperty, "MSTaskListWClass"));
            if (list == null) return null;
            static Rectangle Rect(AutomationElement element)
            {
                var b = element.Current.BoundingRectangle;
                return b.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB(
                    (int)Math.Floor(b.Left), (int)Math.Floor(b.Top),
                    (int)Math.Ceiling(b.Right), (int)Math.Ceiling(b.Bottom));
            }
            var items = list.FindAll(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem)));
            var zone = TaskbarCompatibility.FreeSpace(bounds, Rect(list),
                items.Cast<AutomationElement>().Select(Rect), dpi);
            return zone is { } free
                ? new TaskbarLayout(bar, monitor, primary, bounds, vertical, dpi, free, free, light)
                : null;
        }
        catch (ElementNotAvailableException) { return null; }
    }

    public static bool IsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int v && v != 0;
        }
        catch
        {
            return false;
        }
    }
}
