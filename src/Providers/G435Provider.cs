using System;
using System.Collections.Generic;
using System.Diagnostics;
using HidSharp;

namespace BatteryBar.Providers;

// Protocol and approximate discharge curve: portyporty/g435-battery-percentage.
// Only the 0ADF receiver. The older 0ACB uses a different audio bridge.
internal sealed class G435Provider : IBatteryProvider
{
    public string Name => "g435";
    // Let other devices run between sessions instead of blocking the monitor twice.
    private bool _retry;
    public TimeSpan PollInterval => _retry ? TimeSpan.FromSeconds(5) : TimeSpan.FromMinutes(1);

    public IEnumerable<DeviceBattery> Poll()
    {
        bool retrying = _retry;
        _retry = false;
        foreach (var device in DeviceList.Local.GetHidDevices(0x046D, 0x0ADF))
        {
            if (device.GetMaxInputReportLength() != 65 || device.GetMaxOutputReportLength() != 65 ||
                !ReceiverProvider.HasUsage(device, 0xFF000001) ||
                device.GetProductName()?.Trim() != "G435 Wireless Gaming Headset") continue;
            int? Read()
            {
                if (!device.TryOpen(out var stream)) return null;
                using (stream)
                {
                    stream.WriteTimeout = 250;
                    System.Threading.Thread.Sleep(50);
                    int replies = 0, batteryReplies = 0;
                    var reading = Session((request, wait, battery) => Exchange(stream, request, wait, battery,
                        () => { replies++; if (battery) batteryReplies++; }));
                    if (reading == null) Log.Write($"g435 0ADF: replies={replies}, during battery query={batteryReplies}");
                    return reading;
                }
            }
            int? percent = Read();
            if (NeedsRetry(retrying, percent)) _retry = true;
            if (percent is int level)
                yield return new("g435:0adf", "Logitech G435", DeviceKind.Headset, level, ChargeState.Unknown);
            else Log.Write("g435 0ADF: no valid voltage");
        }
    }

    internal static bool NeedsRetry(bool retrying, int? level) => !retrying && level == null;

    internal static int? Session(Func<byte[], int, bool, int?> exchange)
    {
        int? Send(byte command, byte[] payload, int wait, bool battery = false)
        {
            var packet = new byte[65]; // Windows includes report ID 0
            packet[1] = command;
            packet[2] = (byte)payload.Length;
            payload.CopyTo(packet, 5);
            ReceiverLink.SetChecksum(packet);
            return exchange(packet, wait, battery);
        }

        try
        {
            Send(0x84, [1], 50);
            Send(0x85, [1], 50);
            Send(0x80, [0x50,0x41,6,1,13,0,0x25,0x34,0x12,0x5A,0x5A,1,0,0,0,0xF0,0,0,0], 450);
            Send(0x80, [0x50,0x41,14,2,1,0xE0], 120);
            Send(0x80, [0x50,0x41,14,3,2,0xE1,1], 120);
            Send(0x80, [0x50,0x41,14,4,1,0xE0], 120);
            return Send(0x80, [0x50,0x41,6,5,1,0,0x31], 650, true);
        }
        finally { Send(0x85, [2], 50); }
    }

    private static int? Exchange(HidStream stream, byte[] packet, int wait, bool battery, Action received)
    {
        stream.Write(packet);
        var clock = Stopwatch.StartNew();
        var input = new byte[65];
        while (clock.ElapsedMilliseconds < wait)
        {
            stream.ReadTimeout = Math.Max(1, wait - (int)clock.ElapsedMilliseconds);
            try
            {
                int n = stream.Read(input, 0, input.Length);
                if (n <= 0) break;
                received();
                if (battery && Parse(input.AsSpan(0, n)) is int percent) return percent;
            }
            catch (TimeoutException) { break; }
        }
        return null;
    }

    internal static int? Parse(ReadOnlySpan<byte> data)
    {
        while (data.Length >= 8)
        {
            if (data is [0, 7, 0, 6, _, 0, var lo, var hi, ..])
            {
                int mv = lo + 256 * hi;
                if (mv is >= 2500 and <= 4500)
                {
                    return Estimate(mv);
                }
            }
            data = data[1..];
        }
        return null;
    }

    internal static int Estimate(int mv)
    {
        ReadOnlySpan<int> levels = [5,10,15,25,35,45,55,62,70,75,80,85,90,95,100];
        if (mv < 3500) return Math.Max(0, (mv - 3400 + 10) / 20);
        if (mv >= 4200) return 100;
        int i = (mv - 3500) / 50;
        return levels[i] + ((levels[i + 1] - levels[i]) * (mv % 50) + 25) / 50;
    }
}
