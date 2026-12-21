using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// The AJ139 protocol is also used by other brands. Keep a neutral name unless
// the product string identifies the model. Windows includes report ID 0.
internal sealed class MouseTelemetry : IBatteryProvider
{
    public string Name => "mouse-telemetry";
    public TimeSpan PollInterval => TimeSpan.FromMinutes(1);

    internal static DeviceBattery? Aj139(ReadOnlySpan<byte> reply, bool cable, int pid, string product)
    {
        if (reply.Length != 65 || reply is not [0, 0xAA, 0x30, ..] ||
            reply[9] > 100 || (!cable && reply[9] == 0)) return null;
        string model = product.Contains("AJ139", StringComparison.OrdinalIgnoreCase)
            ? product : "AJ139-compatible mouse";
        return new($"aj139:{pid:X4}", model, DeviceKind.Mouse, reply[9],
            reply[10] == 0 ? ChargeState.Discharging : ChargeState.Charging)
            { Transport = cable ? "USB" : "2.4" };
    }

    // #69: numbered YJX reports omit the 55/AA framing used by the AJ139.
    internal static DeviceBattery? S9Se(ReadOnlySpan<byte> r)
    {
        if (r.Length != 64 || r is not [0xF0, 0x30, ..] || r[8] is 0 or > 100)
            return null;
        return new("yjx:s9se", "EWEADN S9SE", DeviceKind.Mouse, r[8],
            r[9] switch { 0 => ChargeState.Discharging, 1 => ChargeState.Charging, _ => ChargeState.Unknown })
            { Transport = "2.4" };
    }

    internal static byte[] S9Request()
    {
        var packet = new byte[64];
        new byte[] { 0xF0, 0x30, 0xA5, 0x0B, 0x2E, 1, 1, 1 }.CopyTo(packet, 0);
        return packet;
    }

    private static DeviceBattery? QueryAj139(HidDevice d)
    {
        if ((d.VendorID, d.ProductID) == (0xA8A5, 0x2255) && d.GetMaxInputReportLength() == 64 &&
            d.GetMaxOutputReportLength() == 64 && ReceiverProvider.HasUsage(d, 0xFF010010) &&
            ReceiverProvider.HasReports(d, 0xF0) &&
            string.Equals(d.GetProductName()?.Trim(), "EWEADN S9SE", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = d.Open();
            return ReceiverProvider.Exchange(stream, S9Request(), S9Se);
        }
        if (d.GetMaxInputReportLength() != 65 || d.GetMaxOutputReportLength() != 65 ||
            !ReceiverProvider.HasUsage(d, 0xFF010010) || !ReceiverProvider.HasReports(d, 0)) return null;
        string name;
        try { name = d.GetProductName()?.Trim() ?? ""; }
        catch (System.IO.IOException) { name = ""; }
        using var s = d.Open();
        var request = new byte[65];
        DeviceBattery? Read() => ReceiverProvider.Exchange(s, request,
            r => Aj139(r, d.VendorID == 0xA8A4, d.ProductID, name));
        new byte[] { 0, 0x55, 0x30, 0xA5, 0x2E, 0x2E }.CopyTo(request, 0);
        if (Read() is { } sample) return sample;
        request[4] = 0x0B;
        request[6] = request[7] = 1;
        return Read();
    }

    internal static string? BloodyModel(ReadOnlySpan<byte> fw)
    {
        if (fw is not [0, 0x80, _, _, 0, var model, > 0, ..]) return null;
        return model switch
        {
            1 or 2 or 11 or 12 or 21 or 22 or 28 or 50 or 51 or 66 or 67 or 68 or 69 => "R72",
            3 or 4 or 15 or 16 or 23 or 24 or 52 or 53 or 64 or 65 => "R73",
            25 or 26 or 54 or 55 => "R76",
            56 => "R77",
            _ => null
        };
    }

    internal sealed class Burst
    {
        private int? _level;
        private bool _charging, _dock;
        public bool Accept(byte[] frame)
        {
            switch (frame.AsSpan())
            {
                case [6, 0x56, var level, var power, ..]:
                    _level = level <= 100 ? level : null;
                    _charging = power != 0;
                    break;
                case [6, 0x58, var dock, ..]: _dock = dock != 0; break;
                case [6, 0x55, 0xBB, ..]: return _level != null;
            }
            return false;
        }

        public DeviceBattery? Result(string model) => _level is int p
            ? new($"bloody:{model}", "Bloody " + model, DeviceKind.Mouse, p,
                _charging || _dock ? ChargeState.Charging : ChargeState.Discharging)
                { Transport = "2.4" } : null;
    }

    private static DeviceBattery? QueryBloody(HidDevice[] group)
    {
        // Never combine a firmware reply and notifications from different receivers.
        var cmd = group.SingleOrDefault(d => d.GetMaxFeatureReportLength() == 9 &&
            d.GetMaxInputReportLength() == 65 && d.GetMaxOutputReportLength() == 65 &&
            ReceiverProvider.HasUsage(d, 0xFF020001) && ReceiverProvider.HasReports(d, 0) &&
            d.GetReportDescriptor().FeatureReports.Any(r => r.ReportID == 0));
        var notify = group.SingleOrDefault(d => d.GetMaxInputReportLength() == 8 &&
            ReceiverProvider.HasUsage(d, 0xFF010001) &&
            d.GetReportDescriptor().InputReports.Any(r => r.ReportID == 6));
        if (cmd == null || notify == null) return null;
        using var control = cmd.Open();
        control.SetFeature(new byte[] { 0, 0x80, 0, 0, 0, 0, 0, 0, 0x7F });
        var fw = FamilyProvider.Receive(control, 65, r => BloodyModel(r) != null);
        if (fw == null || BloodyModel(fw) is not string model) return null;
        using var input = notify.Open();
        var burst = new Burst();
        control.SetFeature(new byte[] { 0, 0x80, 0xFF, 0, 0, 0, 0, 0, 0x80 });
        FamilyProvider.Receive(input, 8, burst.Accept, 600);
        return burst.Result(model);
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var found = new Dictionary<string, DeviceBattery>();
        foreach (var group in DeviceList.Local.GetHidDevices()
            .Where(d => (d.VendorID, d.ProductID) is (0x1956, 0x3031 or 0x3064 or 0x3088 or 0x2088)
                or (0xA8A4, 0x2255) or (0xA8A5, 0x2255 or 0x2266))
            .GroupBy(d => (d.VendorID, d.ProductID)).OrderBy(g => g.Key.VendorID))
        {
            try
            {
                if (group.Key.VendorID == 0x1956)
                {
                    if (QueryBloody(group.ToArray()) is { } mouse) found.TryAdd(mouse.Id, mouse);
                }
                else
                {
                    foreach (var d in group)
                    {
                        if (d.GetMaxInputReportLength() == 65 && found.ContainsKey($"aj139:{d.ProductID:X4}")) continue;
                        if (QueryAj139(d) is { } aj) found.TryAdd(aj.Id, aj);
                    }
                }
            }
            catch (Exception ex) { Log.Error(Name, ex); }
        }
        return found.Values;
    }
}
