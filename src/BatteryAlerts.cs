using System;

namespace BatteryBar;

internal enum Placement { Default, Taskbar, Tray, Both }
internal enum DeviceFormat { Default, Icon, Percent, Both }

internal sealed record DeviceOptions(bool Hidden = false, bool HideSleeping = false,
    bool Muted = false, bool NotifyFull = true, int Low = 20, int Critical = 10,
    Placement Placement = Placement.Default, DeviceFormat Format = DeviceFormat.Default,
    string? Monitor = null, int? ColorRgb = null, bool KeepOffline = false)
{
    internal static readonly DeviceOptions Default = new();
    public bool Visible(DeviceBattery d) => !Hidden && (d.Offline ? KeepOffline : !(HideSleeping && d.Sleeping));
    public bool OnTaskbar(bool general) => Placement == Placement.Default ? general : Placement is Placement.Taskbar or Placement.Both;
    public bool InTray(bool general) => Placement == Placement.Default ? general : Placement is Placement.Tray or Placement.Both;
    public bool OnMonitor(string screen, bool general) => Monitor == null ? general : Monitor == screen;
    public DeviceBattery Apply(DeviceBattery d)
    {
        int low = System.Math.Clamp(Low, 2, 99);
        return d with { Options = this, LowLevel = low, CriticalLevel = System.Math.Clamp(Critical, 1, low - 1) };
    }
}

internal enum AlertKind { Low, Critical, Full }

// Keep the latch across brief disconnects. Hysteresis prevents chatter at a threshold.
internal sealed class BatteryAlerts
{
    private bool _low, _critical, _charging;

    public AlertKind? Observe(DeviceBattery d, bool allow)
    {
        if (d.Sleeping) { _charging = false; return null; }
        if (d.State == ChargeState.Full || d.Percent == 100)
        {
            bool completed = _charging;
            _charging = _low = _critical = false;
            return completed && allow ? AlertKind.Full : null;
        }
        if (d.Percent is not int p || p is < 0 or > 100) return null;
        if (p > d.LowLevel + 2) _low = false;
        if (p > d.CriticalLevel + 2) _critical = false;
        _charging = d.State == ChargeState.Charging;
        if (_charging || !allow) return null;
        if (p <= d.CriticalLevel && !_critical)
        {
            _low = _critical = true;
            return AlertKind.Critical;
        }
        if (p <= d.LowLevel && !_low)
        {
            _low = true;
            return AlertKind.Low;
        }
        return null;
    }
}

// Session only. Ignore short samples, gaps, sleep, charging and small voltage fluctuations.
internal sealed class DischargeEstimate
{
    private int _start;
    private DateTime _since, _last;
    public TimeSpan? Observe(DeviceBattery d)
    {
        if (d.Sleeping || d.State != ChargeState.Discharging || d.Percent is not (> 0 and <= 100))
        {
            _last = default;
            return null;
        }
        int level = d.Percent.Value;
        var now = d.UpdatedUtc;
        if (_last == default || now < _last || now - _last > TimeSpan.FromMinutes(3) || level > _start + 1)
        {
            _since = now;
            _start = level;
        }
        _last = now;
        var elapsed = now - _since;
        return elapsed >= TimeSpan.FromMinutes(20) && _start - level >= 3
            ? TimeSpan.FromMinutes(elapsed.TotalMinutes * level / (_start - level)) : null;
    }
}
