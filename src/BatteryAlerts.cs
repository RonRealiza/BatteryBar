using System;
using System.Linq;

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

internal enum ForecastConfidence { Session, Low, Medium, High }

internal sealed class DischargeEstimate
{
    private int _start, _previous;
    private DateTime _since, _last;
    private int _revision = -1;
    private double[] _rates = [];
    internal ForecastConfidence Confidence { get; private set; }

    internal static double[] Rates(ChargePoint[] points) =>
        ChargeHistory.RecentCycles(points, 5).Where(c => c.Drop >= 3)
            .Select(c => c.Drop / c.Active.TotalHours).Order().ToArray();

    public TimeSpan? Observe(DeviceBattery d, ChargeHistory? history = null)
    {
        Confidence = ForecastConfidence.Session;
        if (d.Sleeping || d.Offline || d.Stale || d.State != ChargeState.Discharging ||
            d.Percent is not (> 0 and <= 100) || d.UpdatedUtc == default)
        {
            _last = default;
            return null;
        }
        int level = d.Percent.Value;
        var now = d.UpdatedUtc;
        if (_last == default || now < _last || now - _last > TimeSpan.FromMinutes(3) || level > _previous + 1)
        {
            _since = now;
            _start = level;
        }
        _last = now;
        _previous = level;
        var elapsed = now - _since;
        double? current = elapsed >= TimeSpan.FromMinutes(20) && _start - level >= 3
            ? (_start - level) / elapsed.TotalHours : null;
        if (history is not { Enabled: true })
        {
            _revision = -1;
            _rates = [];
        }
        else if (_revision != history.Revision)
        {
            _revision = history.Revision;
            _rates = Rates(history.Read(d.Id, DateTime.MinValue));
        }
        if (_rates.Length < 2)
            return current is double rate ? TimeSpan.FromHours(level / rate) : null;

        // A single atypical cycle should not dominate the forecast.
        int n = _rates.Length;
        double median = (_rates[(n - 1) / 2] + _rates[n / 2]) / 2;
        double spread = _rates.Max(r => Math.Abs(r / median - 1));
        double blended = median;
        if (current is double live)
        {
            spread = Math.Max(spread, Math.Abs(live / median - 1));
            double weight = Math.Clamp(elapsed.TotalHours / 2, .2, .8);
            blended += (live - median) * weight;
        }
        Confidence = spread > .5 ? ForecastConfidence.Low :
            n >= 3 && spread <= .25 ? ForecastConfidence.High : ForecastConfidence.Medium;
        return TimeSpan.FromHours(level / blended);
    }
}
