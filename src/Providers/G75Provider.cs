using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// #89: a GLW query can wake the keyboard. Only poll a recently active G75.
internal sealed class G75Provider(Action<bool> watch, Func<long> lastInput) : IBatteryProvider, IDisposable
{
    internal static volatile string LastCheck = "not queried";
    public string Name => "mchose-g75";
    public TimeSpan PollInterval => TimeSpan.FromSeconds(10);
    public TimeSpan SleepAfter => TimeSpan.FromMinutes(11);
    private DeviceBattery? _last;
    private long _next;

    internal static bool Due(long now, long input, long next) =>
        input > 0 && now >= next && now - input is >= 0 and <= 15000;

    public IEnumerable<DeviceBattery> Poll()
    {
        var channels = DeviceList.Local.GetHidDevices(0x3837, 0x3033)
            .Where(d => d.GetMaxInputReportLength() == 65 && d.GetMaxOutputReportLength() == 65 &&
                string.Equals(d.GetProductName()?.Trim(), "MCHOSE G75 V2 2.4G", StringComparison.OrdinalIgnoreCase) &&
                (d.DevicePath.Contains("mi_01", StringComparison.OrdinalIgnoreCase) && ReceiverProvider.HasUsage(d, 0x00010000) ||
                 d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase) && ReceiverProvider.HasUsage(d, 0xFF310074)))
            .OrderBy(d => d.DevicePath, StringComparer.OrdinalIgnoreCase).ToArray();
        watch(channels.Length != 0);
        if (channels.Length == 0)
        {
            _last = null;
            _next = 0;
            LastCheck = "no matching GLW interface";
            return [];
        }
        long now = Environment.TickCount64;
        if (Due(now, lastInput(), _next))
        {
            _next = now + 600000;
            LastCheck = "open failed";
            foreach (var channel in channels)
            {
                try
                {
                    if (!channel.TryOpen(out var stream)) continue;
                    using (stream)
                    {
                        LastCheck = "no valid GLW response";
                        if (ReceiverProvider.Exchange(stream, ReceiverProfiles.G75Request(), ReceiverProfiles.G75) is not { } sample)
                            continue;
                        _last = sample with { UpdatedUtc = DateTime.UtcNow };
                        LastCheck = $"valid GLW reply {sample.Percent}%";
                        break;
                    }
                }
                catch (Exception ex) { LastCheck = $"query failed: {ex.GetType().Name}"; }
            }
        }
        else if (now >= _next) LastCheck = "waiting for G75 keyboard activity";
        return _last == null ? [] : [_last];
    }

    public void Dispose() => watch(false);
}
