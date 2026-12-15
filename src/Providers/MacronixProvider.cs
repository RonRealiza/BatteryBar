using System;
using System.Collections.Generic;
using System.Diagnostics;
using HidSharp;

namespace BatteryBar.Providers;

// Barracuda X (2022), Macronix bridge. Protocol and voltage curve documented by
// HeyOkay/HaloBattery (docs/protocols.md) and mehdibouchami/razer-barracuda-x-battery.
internal sealed class MacronixProvider : IBatteryProvider
{
    public string Name => "barracuda0552";
    public TimeSpan PollInterval => TimeSpan.FromMinutes(1);
    private byte _sequence;

    public IEnumerable<DeviceBattery> Poll()
    {
        foreach (var dev in DeviceList.Local.GetHidDevices(0x1532, 0x0552))
        {
            if (dev.GetMaxInputReportLength() != 64 || dev.GetMaxOutputReportLength() != 64 ||
                !ReceiverProvider.HasUsage(dev, 0xFF000000) ||
                dev.GetProductName()?.Trim() != "Razer Barracuda X 2.4" ||
                !dev.TryOpen(out var stream)) continue;
            int? level;
            using (stream)
            {
                stream.WriteTimeout = 300;
                level = Session(packet => Exchange(stream, packet));
            }
            if (level is int value)
                yield return new("razer:barracuda:0552", "Razer Barracuda X", DeviceKind.Headset,
                    value, ChargeState.Unknown);
            else Log.Write("Barracuda 0552: no valid battery reply");
        }
    }

    private static byte[]? Exchange(HidStream stream, byte[] request)
    {
        stream.Write(request);
        var timer = Stopwatch.StartNew();
        var buffer = new byte[64];
        while (timer.ElapsedMilliseconds < 700)
        {
            stream.ReadTimeout = Math.Max(1, 700 - (int)timer.ElapsedMilliseconds);
            int n;
            try { n = stream.Read(buffer, 0, buffer.Length); }
            catch (TimeoutException) { return null; }
            if (n <= 0) return null;
            var report = buffer.AsSpan(0, n);
            if (request[1] == 0x40 ? report is [1, 0x40, ..] :
                Payload(report, request[5], request[6]) != null) return report.ToArray();
        }
        return null;
    }

    internal int? Session(Func<byte[], byte[]?> exchange)
    {
        var hello = new byte[64];
        hello[0] = 1;
        hello[1] = 0x40;
        if (exchange(hello) is not [1, 0x40, 1, 1, ..]) return null;

        byte[]? Query(byte group, byte length, byte command, byte arg)
        {
            byte seq = _sequence = (byte)(_sequence % 127 + 1);
            var packet = new byte[64];
            byte[] header = [1,0x80,7,0x50,0x41,group,seq,length,command,arg];
            header.CopyTo(packet, 0);
            return Payload(exchange(packet), group, seq);
        }
        try
        {
            if (Query(14, 2, 0xE1, 1) is not [14, _, 0, ..]) return null;
            return Percent(Query(6, 1, 0, 0x31));
        }
        finally
        {
            // Restore local mode even if the radio link drops mid-query.
            if (Query(14, 2, 0xE1, 0) is not [14, _, 0, ..])
                Log.Write("Barracuda 0552: local mode not confirmed");
        }
    }

    internal static byte[]? Payload(ReadOnlySpan<byte> report, byte group, byte seq)
    {
        if (report is not [1, 0x80, var size, ..] || size > report.Length - 3) return null;
        var frames = report.Slice(3, size);
        while (frames.Length >= 10 && frames[0] == 0x50 && frames[1] == 0x49)
        {
            int count = frames[8] | frames[9] << 8;
            if (count > frames.Length - 10) return null;
            var data = frames.Slice(10, count);
            if (count >= 3 && data[0] == group && data[1] == (seq | 128)) return data.ToArray();
            frames = frames[(10 + count)..];
        }
        return null;
    }

    internal static int? Percent(ReadOnlySpan<byte> data)
    {
        if (data is not [6, _, 0, var low, var high, ..]) return null;
        int mv = low | high << 8;
        if (mv is < 2500 or > 4500) return null;
        ReadOnlySpan<int> curve = [3300,3680,3750,3790,3830,3870,3910,3960,4020,4080,4150];
        if (mv <= curve[0]) return 0;
        for (int i = 1; i < curve.Length; i++)
            if (mv <= curve[i])
            {
                int step = curve[i] - curve[i - 1];
                return (i - 1) * 10 + ((mv - curve[i - 1]) * 10 + step / 2) / step;
            }
        return 100;
    }
}
