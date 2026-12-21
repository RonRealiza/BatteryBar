using System;
using System.Collections.Generic;
using HidSharp;

namespace BatteryBar.Providers;

internal sealed class AudioTelemetry : IBatteryProvider
{
    public string Name => "audio-telemetry";
    public TimeSpan PollInterval => TimeSpan.FromMinutes(1);

    internal static DeviceBattery? Explore(ReadOnlySpan<byte> link, ReadOnlySpan<byte> name, ReadOnlySpan<byte> status)
    {
        if (link is not [0x82, > 0, ..] || name is not [0xA0, ..] ||
            !name[1..].StartsWith("PULSE Explore\0"u8) || status.Length < 56 || status[0] != 0xB0) return null;
        static int Percent(int level) => (int)Math.Round(level * 100.0 / 15);
        int left = Percent(status[55] & 15), right = Percent(status[55] >> 4);
        return new("pslink:0ecc", $"PULSE Explore (L {left}%, R {right}%)", DeviceKind.Headset,
            Math.Min(left, right), ChargeState.Unknown, Icon: DeviceIcon.Earbuds) { Transport = "2.4" };
    }

    private static DeviceBattery? ReadExplore(HidDevice d)
    {
        int length = d.GetMaxFeatureReportLength();
        if (length < 64 || !ReceiverProvider.HasUsage(d, 0xFF010020)) return null;
        using var s = d.Open();
        byte[] Get(byte id)
        {
            var data = new byte[length];
            data[0] = id;
            s.GetFeature(data);
            return data;
        }
        var link = Get(0x82);
        if (link[1] == 0) return null;
        var name = Get(0xA0);
        if (!name.AsSpan(1).StartsWith("PULSE Explore\0"u8)) return null;
        return Explore(link, name, Get(0xB0));
    }

    internal static DeviceBattery? Soc(byte[]? data, string model)
    {
        if (data is not [<= 100, ..]) return null;
        var state = data.Length < 3 ? ChargeState.Unknown : data[2] switch
        {
            0 => ChargeState.Discharging, 1 or 2 => ChargeState.Charging,
            3 => ChargeState.Full, _ => ChargeState.Unknown
        };
        return new("centurion:" + model, $"Logitech {model}", DeviceKind.Headset, data[0], state)
            { Transport = "2.4" };
    }

    // G735 encapsulates the feature index and software ID at byte 16.
    internal static byte[]? Payload735(ReadOnlySpan<byte> r, byte index) =>
        r.Length == 271 && r[0] == 0xF2 && r[1] == 0 && r[16] == index && r[17] == 0x0B
            ? r[18..21].ToArray() : null;

    private static DeviceBattery? Read735(HidDevice d)
    {
        if (d.GetMaxInputReportLength() != 271 || d.GetMaxOutputReportLength() != 271 ||
            !ReceiverProvider.HasUsage(d, 0xFF030001) || !ReceiverProvider.HasReports(d, 0xF2)) return null;
        using var s = d.Open();
        byte[]? Call(byte index)
        {
            var packet = new byte[271];
            Convert.FromHexString("F201051EFA8240CE0000002000000000").CopyTo(packet, 0);
            packet[16] = index;
            packet[17] = 0x0B;
            if (index == 0) { packet[18] = 1; packet[19] = 4; }
            return ReceiverProvider.Exchange(s, packet, r => Payload735(r, index));
        }
        return Call(0) is [> 0 and < 255, ..] info ? Soc(Call(info[0]), "G735") : null;
    }

    // G325: discover the bridge (0003), then the battery feature (0104).
    // Only the headset's reported SOC is used, even on stepped firmware.
    internal static byte[]? Payload325(ReadOnlySpan<byte> r, byte bridge, byte index)
    {
        if (r.Length != 64 || r is not [0x50, 0x23, >= 4 and <= 61, ..]) return null;
        var body = r.Slice(4, r[2] - 1);
        if (bridge == 0) return body is [0, 1, ..] ? body[2..].ToArray() : null;
        return body.Length >= 8 && body[0] == bridge && body[1] == 0x10 &&
            body[2] == 0 && body[3] == body.Length - 4 &&
            body[4] == 0 && body[5] == index && body[6] == 1 ? body[7..].ToArray() : null;
    }

    private static DeviceBattery? Read325(HidDevice d)
    {
        if (d.GetMaxInputReportLength() != 64 || d.GetMaxOutputReportLength() != 64 ||
            !ReceiverProvider.HasUsage(d, 0xFFA00001) || !ReceiverProvider.HasReports(d, 0x50)) return null;
        using var s = d.Open();
        byte[]? Call(byte bridge, byte index)
        {
            var packet = new byte[64];
            packet[0] = 0x50;
            packet[1] = 0x23;
            byte[] body = bridge == 0 ? [0, 1, 0, 3] : index == 0
                ? [bridge, 0x11, 0, 5, 0, 0, 1, 1, 4]
                : [bridge, 0x11, 0, 3, 0, index, 1];
            packet[2] = (byte)(body.Length + 1);
            body.CopyTo(packet, 4);
            return ReceiverProvider.Exchange(s, packet, r => Payload325(r, bridge, index));
        }
        if (Call(0, 0) is not [> 0 and < 255, ..] root ||
            Call(root[0], 0) is not [> 0 and < 255, ..] feature) return null;
        return Soc(Call(root[0], feature[0]), "G325 LIGHTSPEED");
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        foreach (var d in DeviceList.Local.GetHidDevices())
        {
            try
            {
                var sample = (d.VendorID, d.ProductID) switch
                {
                    (0x054C, 0x0ECC) => ReadExplore(d),
                    (0x046D, 0x0AD8) => Read735(d),
                    (0x046D, 0x0B21) => Read325(d),
                    _ => null
                };
                if (sample != null) result.Add(sample);
            }
            catch (Exception ex) { Log.Error(Name, ex); }
        }
        return result;
    }
}
