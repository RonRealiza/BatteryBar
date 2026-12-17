using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// #60. Other firmware uses the same VID/PID. Never write to the standard keyboard interface.
internal sealed class TelinkProvider(Func<bool> enabled) : IBatteryProvider
{
    public bool Enabled => enabled();
    public string Name => "telink";
    // Revisit the cache on monitor ticks so a forced refresh cannot shift the next read.
    public TimeSpan PollInterval => TimeSpan.FromSeconds(10);
    public TimeSpan SleepAfter => TimeSpan.FromMinutes(5) + PollInterval;
    private long _next;
    private DeviceBattery? _sample;

    internal static bool Present()
    {
        try { return Receivers().Any(); }
        catch (Exception ex) { Log.Error("telink detection", ex); return false; }
    }

    private static IEnumerable<HidDevice> Receivers() =>
        DeviceList.Local.GetHidDevices(0x320F, 0x5088).Where(Matches);

    private static bool Matches(HidDevice d)
    {
        try
        {
            return d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 64 &&
                ReceiverProvider.HasUsage(d, 0xFF1C0092) && ReceiverProvider.HasReports(d, 4) &&
                string.Equals(d.GetProductName()?.Trim(), "Wireless Gaming Keyboard", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        if (!enabled()) { _sample = null; return []; }
        if (Environment.TickCount64 >= _next)
        {
            _sample = null;
            var d = Receivers().FirstOrDefault();
            if (d != null && d.TryOpen(out var stream))
            {
                using (stream)
                {
                    _next = Environment.TickCount64 + (long)TimeSpan.FromMinutes(5).TotalMilliseconds;
                    var request = new byte[64];
                    request[0] = 4;
                    request[3] = 0x1A;
                    request[4] = 6;
                    _sample = ReceiverProvider.Exchange(stream, request, Parse);
                }
            }
        }
        return _sample == null ? [] : [_sample];
    }

    // Reject zero-filled echoes. Charging flags vary between firmware revisions.
    internal static DeviceBattery? Parse(ReadOnlySpan<byte> reply) =>
        reply.Length == 64 && reply is [4, 0, 0, 0x1A, 6, 0, 0, 0, >= 1 and <= 100, ..]
            ? new("telink:5088", "Wireless Gaming Keyboard", DeviceKind.Keyboard, reply[8],
                ChargeState.Unknown) { UpdatedUtc = DateTime.UtcNow } : null;
}
