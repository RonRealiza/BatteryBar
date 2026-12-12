using System;
using System.Collections.Generic;
using System.Drawing;

namespace BatteryBar;

internal static class TaskbarCompatibility
{
    internal static bool Classic => !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    // Stay inside the classic task list. Search, toolbars, news and the tray
    // are outside this rectangle. UIA reports physical screen coordinates.
    internal static (int Start, int End)? FreeSpace(Rectangle bar, Rectangle list,
        IEnumerable<Rectangle> items, int dpi)
    {
        bool vertical = bar.Height > bar.Width;
        var bounds = Rectangle.Intersect(bar, list);
        if (bounds.Width <= 0 || bounds.Height <= 0) return null;
        int end = vertical ? bounds.Bottom : bounds.Right;
        int? last = null;
        foreach (var item in items)
        {
            if (!bounds.IntersectsWith(item)) continue;
            int edge = vertical ? item.Bottom : item.Right;
            last = last.HasValue ? Math.Max(last.Value, edge) : edge;
        }
        // An empty tree may mean Explorer has not exposed its buttons yet.
        if (last == null) return null;
        int margin = 8 * dpi / 96;
        int start = last.Value + margin;
        end -= margin;
        return end - start >= 60 * dpi / 96 ? (start, end) : null;
    }

    internal static bool NeedsTray(bool explicitTray, bool taskbar, bool rendered) =>
        explicitTray || (taskbar && !rendered);
}
