using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HidSharp;

namespace BatteryBar.Providers;

// Protocol references: HeyOkay/HaloBattery docs/protocols.md (#289, #350),
// Sapd/HeadsetControl mchose_v9_pro.hpp and M HUB BLK.
internal sealed class ReceiverProvider : IBatteryProvider
{
    private readonly HashSet<string> _silent = new();
    public string Name => "receivers";
    public TimeSpan PollInterval => TimeSpan.FromSeconds(15);

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        foreach (var dev in DeviceList.Local.GetHidDevices())
        {
            try
            {
                DeviceBattery? WithStream(Func<HidStream, DeviceBattery?> query)
                {
                    if (!dev.TryOpen(out var stream)) return null;
                    using (stream) return query(stream);
                }
                Func<DeviceBattery?>? read = (dev.VendorID, dev.ProductID) switch
                {
                    (0x1532, 0x054E) when Matches(dev, "Razer Barracuda X", 0xFF000001)
                        => () => WithStream(s => ReceiverLink.Barracuda(dev, s)),
                    (0x1532, 0x0550) when Matches(dev, "Razer Barracuda X 2.4", 0xFF000001)
                        => () => WithStream(s => ReceiverLink.Barracuda(dev, s)),
                    (0x3837, 0x4150) when Matches(dev, "MCHOSE K7 Ultra", 0xFF010001)
                        => () => ReceiverLink.K7(dev),
                    (0x291D, 0x385D) when Matches(dev, "MCHOSE V9 PRO", 0xFF900001) => () => WithStream(s => ReadV9(s, false)),
                    (0x291D, 0x385D) when Matches(dev, "MCHOSE S9 PRO", 0xFF900001) && HasReports(dev, 0x55)
                        => () => WithStream(s => ReadV9(s, false, true)),
                    (0x3837, 0x600A) when Matches(dev, "MCHOSE V9 Turbo+", 0xFF900001) && HasReports(dev, 0x55)
                        => () => WithStream(s => ReadV9(s, true)),
                    (0x373B, 0x1216) when Matches(dev, "NK mouse NANO dongle", 0xFF050001) => () => WithStream(ReadNano),
                    (0x3151, 0x402D) when Matches(dev, "AJAZZ 2.4G 8K", 0xFFFF0002) => () => WithStream(ReadAjazz),
                    _ => null
                };
                if (read == null) continue;
                if (read() is { } battery)
                {
                    _silent.Remove(dev.DevicePath);
                    result.Add(battery);
                }
                else if (_silent.Add(dev.DevicePath))
                    Log.Write($"receiver {dev.VendorID:X4}:{dev.ProductID:X4}: no valid battery reply");
            }
            catch (Exception ex) { Log.Error($"receiver {dev.VendorID:X4}:{dev.ProductID:X4}", ex); }
        }
        return result;
    }

    private static bool Matches(HidDevice d, string product, uint usage)
    {
        bool lengths = usage switch
        {
            0xFFFF0002 => d.GetMaxFeatureReportLength() == 65 && d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase),
            0xFF010001 => d.GetMaxFeatureReportLength() == 65 && d.GetMaxInputReportLength() == 65 && d.GetMaxOutputReportLength() == 65,
            _ => d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 64
        };
        return lengths && string.Equals(d.GetProductName()?.Trim(), product, StringComparison.OrdinalIgnoreCase)
            && HasUsage(d, usage);
    }

    internal static bool HasUsage(HidDevice d, uint usage) =>
        d.GetReportDescriptor().DeviceItems.Any(i => i.Usages.GetAllValues().Contains(usage));

    private static DeviceBattery? ReadAjazz(HidStream stream)
    {
        // This receiver uses a zero-payload poll, unlike Akko's checksummed F7.
        var request = new byte[65];
        request[1] = 0xF7;
        stream.SetFeature(request);
        Thread.Sleep(30);
        var reply = new byte[65];
        reply[0] = 5;
        stream.GetFeature(reply);
        return ParseAjazz(reply);
    }

    internal static DeviceBattery? ParseAjazz(ReadOnlySpan<byte> r) =>
        r is [5, 0, 0, >= 1 and <= 100, ..]
            ? new("ajazz:402d", "AJAZZ 2.4G 8K", DeviceKind.Mouse, r[3], ChargeState.Unknown) : null;

    internal static bool HasReports(HidDevice d, byte id)
    {
        var desc = d.GetReportDescriptor();
        return desc.InputReports.Any(r => r.ReportID == id) && desc.OutputReports.Any(r => r.ReportID == id);
    }

    private static DeviceBattery? ReadV9(HidStream stream, bool turbo, bool s9 = false)
    {
        var request = new byte[64];
        request[0] = 0x55;
        request[1] = 0x65;
        request[2] = 1;
        return Exchange(stream, request, r => s9 ? ParseS9(r) : ParseV9(r, turbo));
    }

    internal static DeviceBattery? ParseS9(ReadOnlySpan<byte> r) =>
        r.Length == 64 && ParseV9(r) is { State: not ChargeState.Unknown } sample
            ? sample with { Id = "mchose:s9pro", Name = "MCHOSE S9 PRO" } : null;

    internal static DeviceBattery? ParseV9(ReadOnlySpan<byte> r, bool turbo = false)
    {
        if (r is not [0x55, 0x65, <= 100, 2 or 3 or 4, ..]) return null;
        var state = r[3] switch
        {
            2 => ChargeState.Discharging,
            3 => ChargeState.Charging,
            4 when r[2] == 100 => ChargeState.Full,
            _ => ChargeState.Unknown
        };
        return new(turbo ? "mchose:v9turbo+" : "mchose:v9pro", turbo ? "MCHOSE V9 Turbo+" : "MCHOSE V9 PRO", DeviceKind.Headset, r[2], state);
    }

    internal static byte[] NanoRequest(byte command)
    {
        var packet = new byte[64];
        packet[0] = 8;
        packet[2] = 0x72;
        packet[3] = 2;
        packet[5] = 1;
        packet[6] = command;
        packet[7] = 1;
        for (int i = 2; i < packet.Length; i++) packet[1] += packet[i];
        return packet;
    }

    internal static int? ParseNano(ReadOnlySpan<byte> r, byte command) =>
        r is [8, 0x72, 0, _, 0, var cmd, 1, var value, ..] && cmd == command &&
        (cmd == 7 && value is >= 1 and <= 100 || cmd == 15 && value <= 1) ? value : null;

    private static DeviceBattery? ReadNano(HidStream stream)
    {
        int? Query(byte cmd) => Exchange(stream, NanoRequest(cmd), r => ParseNano(r, cmd));
        if (Query(7) is not int level) return null;
        var state = Query(15) switch
        {
            1 => ChargeState.Charging,
            0 => ChargeState.Discharging,
            _ => ChargeState.Unknown
        };
        return new("nk:1216", "NK NANO", DeviceKind.Mouse, level, state);
    }

    internal static T Exchange<T>(HidStream stream, byte[] request, Func<ReadOnlySpan<byte>, T> parse)
    {
        stream.WriteTimeout = 300;
        stream.Write(request);
        var buffer = new byte[request.Length];
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 700)
        {
            stream.ReadTimeout = Math.Max(1, 700 - (int)timer.ElapsedMilliseconds);
            try
            {
                int n = stream.Read(buffer, 0, buffer.Length);
                if (n <= 0) break;
                var result = parse(buffer.AsSpan(0, n));
                if (result != null) return result;
            }
            catch (TimeoutException) { break; }
        }
        return default!;
    }
}
