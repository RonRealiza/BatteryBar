using System;
using System.Drawing;

namespace BatteryBar;

internal enum SeparatorStyle { Gap, Line }
internal enum ChargeDisplay { Percent, Battery, Both, Ring }

internal sealed record OverlayStyle(SeparatorStyle Separator, ChargeDisplay Charge, float Scale, float TextScale,
    int? Gap, int LineWidth, int? LineColor, string FontName, int Weight, bool LevelColors, bool HidePercent)
{
    internal float Spacing(bool vertical, float scale)
    {
        int gap = Math.Clamp(Gap ?? (vertical ? 14 : 20), 4, 48);
        return (Separator == SeparatorStyle.Line ? Math.Max(gap, LineWidth + 4) : gap) * scale;
    }

    internal string Label(int? percent) => percent is int value ? (HidePercent ? value.ToString() : $"{value}%") : "—";

    internal static Color? LevelInk(DeviceBattery d, bool light)
    {
        if (d.Percent == null) return null;
        if (d.State is not (ChargeState.Charging or ChargeState.Full))
        {
            if (d.Percent <= d.CriticalLevel) return light ? Color.FromArgb(187, 35, 25) : Color.FromArgb(255, 133, 133);
            if (d.Percent <= d.LowLevel) return light ? Color.FromArgb(154, 87, 0) : Color.FromArgb(255, 195, 86);
            if (d.Options.ColorRgb.HasValue) return null;
        }
        return light ? Color.FromArgb(12, 118, 70) : Color.FromArgb(93, 218, 164);
    }
}
