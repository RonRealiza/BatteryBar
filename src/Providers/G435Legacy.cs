using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HidSharp;

namespace BatteryBar.Providers;

// 046D:0ACB, report 6. Protocol documented by deddroid/logitech-g435-battery.
// The audio bridge pauses playback and capture. Only an explicit user action can enter it.
internal sealed class G435Legacy : IBatteryProvider
{
    public string Name => "G435 0ACB";
    private sealed record Sample(string Path, DeviceBattery Battery);
    private Sample? _sample;
    private int _busy;

    internal static bool Matches(string? product, int input, int output, int feature, bool usage) =>
        product?.Trim() == "G435 Wireless Gaming Headset" && usage && input == 8 && output == 515 && feature == 64;

    private static HidDevice? Find() => DeviceList.Local.GetHidDevices(0x046D, 0x0ACB)
        .FirstOrDefault(d => d.GetMaxInputReportLength() == 8 &&
            Matches(d.GetProductName(), d.GetMaxInputReportLength(), d.GetMaxOutputReportLength(),
                d.GetMaxFeatureReportLength(), ReceiverProvider.HasUsage(d, 0xFFC00001)));

    internal static bool Present()
    {
        try { return Find() != null; }
        catch (Exception ex) { Log.Error("G435 detection", ex); return false; }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var sample = Volatile.Read(ref _sample);
        if (sample == null) yield break;
        if (DateTime.UtcNow - sample.Battery.UpdatedUtc <= TimeSpan.FromMinutes(15) &&
            DeviceList.Local.GetHidDevices(0x046D, 0x0ACB).Any(d => d.DevicePath == sample.Path))
            yield return sample.Battery;
        else Interlocked.CompareExchange(ref _sample, null, sample);
    }

    internal int? ReadOnce()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return null;
        try
        {
            Volatile.Write(ref _sample, null);
            var device = Find();
            if (device == null || !device.TryOpen(out var stream)) return null;
            using (stream)
            {
                stream.WriteTimeout = 400;
                stream.ReadTimeout = 350;
                byte Exchange(byte[] packet)
                {
                    stream.Write(packet);
                    var ack = new byte[8];
                    if (stream.Read(ack, 0, ack.Length) < 2 || ack[0] != 6)
                        throw new IOException("Missing G435 acknowledgement");
                    return ack[1];
                }
                byte[] Feature()
                {
                    var data = new byte[64];
                    data[0] = 6;
                    stream.GetFeature(data);
                    return data;
                }
                int? mv = Session(Exchange, Feature, Thread.Sleep);
                Log.Write($"G435 0ACB: {mv?.ToString() ?? "no reading"} mV");
                if (mv == null) return null;
                int level = G435Provider.Estimate(mv.Value);
                Volatile.Write(ref _sample, new Sample(device.DevicePath, new DeviceBattery("g435:0acb", "Logitech G435",
                    DeviceKind.Headset, level, ChargeState.Unknown) { UpdatedUtc = DateTime.UtcNow }));
                return level;
            }
        }
        finally { Volatile.Write(ref _busy, 0); }
    }

    internal static int? Session(Func<byte[], byte> exchange, Func<byte[]> read, Action<int> wait)
    {
        byte Send(byte operation, params byte[] payload)
        {
            var packet = new byte[515];
            packet[0] = 6;
            packet[1] = operation;
            packet[2] = 3;
            packet[3] = (byte)payload.Length;
            payload.CopyTo(packet, 5);
            return exchange(packet);
        }

        int? Query(byte category, byte seq, byte length, byte command, byte? argument = null)
        {
            byte[] request = argument is byte arg
                ? [0x50,0x41,category,seq,length,command,arg]
                : [0x50,0x41,category,seq,length,command];
            if (Send(4, request) != 0x5A) return null;
            var timer = Stopwatch.StartNew();
            for (int i = 0; i < 16 && timer.ElapsedMilliseconds < 500; i++)
            {
                var data = read();
                if (data.Length != 64 || data[0] != 6) return null;
                if (data[1] == 0xFF) { wait(30); continue; }
                if (data[63] is 0 or > 62) continue;
                for (ReadOnlySpan<byte> b = data.AsSpan(1, data[63]); !b.IsEmpty; b = b[1..])
                {
                    if (command == 0xE3 && b is [2,0,0xE3,var connected,..]) return connected;
                    if (command == 0xE1 && b is [3,0,14,var id,0,..] && id == (seq | 128)) return 1;
                    if (command == 0 && b is [7,0,6,var token,0,var lo,var hi,..] && token == (seq | 128))
                        return lo + 256 * hi;
                }
            }
            return null;
        }

        bool leave = true;
        try
        {
            byte ack = Send(1);
            // Do not close a session owned by another utility.
            if (ack == 0xFE) { leave = false; return null; }
            if (ack != 0x5A) return null;
            for (int i = 0; i < 16; i++)
            {
                if (read() is [6,0xFF,..]) break;
                if (i == 15) return null;
            }
            // Never issue a battery query first. Require an active wireless link.
            if (Query(14, 1, 1, 0xE3) != 1) return null;
            int? mv = Query(6, 2, 1, 0, 0x31);
            if (mv is >= 2500 and <= 4500) return mv;
            if (Query(14, 3, 2, 0xE1, 1) != 1) return null;
            mv = Query(6, 4, 1, 0, 0x31);
            return mv is >= 2500 and <= 4500 ? mv : null;
        }
        finally
        {
            if (leave && Send(8) != 0x5A) throw new IOException("G435 bridge exit not confirmed");
        }
    }
}
