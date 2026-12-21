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
    internal static volatile string LastCheck = "no query this session";
    private sealed class Cache
    {
        public long Next;
        public bool Legacy;
        public DeviceBattery? Sample;
    }
    private ushort _sequence;
    private readonly Dictionary<string, Cache> _cache = new();

    internal static bool Present()
    {
        try { return Receivers().Any(); }
        catch (Exception ex) { Log.Error("telink detection", ex); return false; }
    }

    private static IEnumerable<HidDevice> Receivers() =>
        DeviceList.Local.GetHidDevices(0x320F).Where(d => d.ProductID is 0x5088 or 0x5055)
            .Where(Matches).OrderBy(d => d.ProductID);

    internal static string? Model(string? product) => product?.Trim().ToUpperInvariant() switch
    {
        "WIRELESS GAMING KEYBOARD" => "Wireless Gaming Keyboard",
        "VGN VXE75 2.4G DONGLE" or "VGN VXE75" => "VGN VXE75",
        "VGN VXE75 V2 2.4G DONGLE" or "VGN VXE75 V2" => "VGN VXE75 V2",
        "VGN S99 2.4G DONGLE" or "VGN S99" => "VGN S99",
        "VGN V98 PRO 2.4G DONGLE" or "VGN V98PRO" => "VGN V98 Pro",
        "VGN V98PRO V2 2.4G DONGLE" or "VGN V98PRO V2" => "VGN V98 Pro V2",
        "VGN N75 PRO 2.4G DONGLE" or "VGN N75 PRO" => "VGN N75 Pro",
        "VXE V87 2.4G DONGLE" or "VXE V87" or "VXE V87 RGB" => "VXE V87",
        "ATK V75X 2.4G DONGLE" or "ATK V75X" => "ATK V75X",
        "RAINY 75" => "Rainy 75",
        _ => null
    };

    private static bool Matches(HidDevice d)
    {
        try
        {
            return d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 64 &&
                ReceiverProvider.HasUsage(d, 0xFF1C0092) && ReceiverProvider.HasReports(d, 4) &&
                Model(d.GetProductName()) != null;
        }
        catch { return false; }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        if (!enabled()) { _cache.Clear(); LastCheck = "polling disabled"; return []; }
        var readings = new Dictionary<string, DeviceBattery>();
        var present = new HashSet<string>();
        foreach (var d in Receivers())
        {
            if (Model(d.GetProductName()) is not string model) continue;
            string key = model switch
            {
                "Wireless Gaming Keyboard" => "telink:5088",
                "VGN VXE75" => "telink:5088:vxe75",
                _ => "telink:5088:" + model.ToLowerInvariant().Replace(" ", "")
            };
            present.Add(d.DevicePath);
            if (readings.ContainsKey(key)) continue;
            if (!_cache.TryGetValue(d.DevicePath, out var cache))
                _cache[d.DevicePath] = cache = new();
            if (Environment.TickCount64 >= cache.Next)
            {
                cache.Next = Environment.TickCount64 + 300000;
                cache.Sample = null;
                if (!d.TryOpen(out var stream)) { LastCheck = "open failed"; continue; }
                using (stream)
                {
                    if (++_sequence == 0) _sequence = 1;
                    var request = Request(model, _sequence, cache.Legacy);
                    var sample = ReceiverProvider.Exchange(stream, request, r => ParseReply(r, request));
                    LastCheck = $"{model} 1A/{request[4]:X2} seq={request[1] + 256 * request[2]}: " +
                        (sample == null ? "no valid reply" : "valid reply");
                    if (sample != null)
                        cache.Sample = sample with { Id = key, Name = model, Transport = d.ProductID == 0x5055 ? "USB" : "2.4" };
                    else if (model is "Wireless Gaming Keyboard" or "VGN VXE75")
                        cache.Legacy = !cache.Legacy; // Try the other dialect only at the next scheduled poll.
                }
            }
            if (cache.Sample != null) readings[key] = cache.Sample;
        }
        foreach (var path in _cache.Keys.Except(present).ToArray()) _cache.Remove(path);
        return readings.Values;
    }

    internal static byte[] Request(string model, ushort sequence, bool legacy)
    {
        var packet = new byte[64];
        packet[0] = 4;
        packet[3] = 0x1A;
        if (!legacy)
        {
            packet[1] = (byte)sequence;
            packet[2] = (byte)(sequence >> 8);
        }
        if (legacy || model.StartsWith("VGN ", StringComparison.Ordinal) || model == "VXE V87") packet[4] = 6;
        return packet;
    }

    internal static DeviceBattery? ParseReply(ReadOnlySpan<byte> reply, byte[] request)
    {
        if (request[1] == 0 && request[2] == 0) return Parse(reply);
        if (reply.Length != 64 || !reply[..4].SequenceEqual(request.AsSpan(0, 4)) ||
            reply[5] != 0 || reply[6] != 0 || reply[8] is 0 or > 100 || reply[9] > 2) return null;
        return new("telink:5088", "Wireless Gaming Keyboard", DeviceKind.Keyboard, reply[8],
            reply[9] == 0 ? ChargeState.Discharging : ChargeState.Charging) { UpdatedUtc = DateTime.UtcNow };
    }

    // Reject zero-filled echoes. Charging flags vary between firmware revisions.
    internal static DeviceBattery? Parse(ReadOnlySpan<byte> reply) =>
        reply.Length == 64 && reply is [4, 0, 0, 0x1A, 6, 0, 0, 0, >= 1 and <= 100, ..]
            ? new("telink:5088", "Wireless Gaming Keyboard", DeviceKind.Keyboard, reply[8],
                ChargeState.Unknown) { UpdatedUtc = DateTime.UtcNow } : null;
}
