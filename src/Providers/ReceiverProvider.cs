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
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), string> Diagnostics = new();
    internal static string? LastCheck(int vid, int pid) => Diagnostics.GetValueOrDefault((vid, pid));

    // YS-Tech uses remote mode during a battery query. Manual refreshes
    // must not repeatedly switch modes. Keep the actual sample time between rounds.
    internal sealed class BarracudaGate
    {
        private long _next;
        private int _failures;
        private DeviceBattery? _last;

        internal DeviceBattery? Read(long now, Func<DeviceBattery?> query)
        {
            if (now < _next) return _last;
            _last = null;
            try
            {
                if (query() is { } sample) _last = sample with { UpdatedUtc = DateTime.UtcNow };
                return _last;
            }
            finally
            {
                _failures = _last == null ? Math.Min(5, _failures + 1) : 0;
                _next = now + 60_000L * Math.Min(30, 1 << _failures);
            }
        }
    }

    private readonly Dictionary<string, BarracudaGate> _bridges = new(StringComparer.OrdinalIgnoreCase);
    internal static bool IsBarracuda(int vid, int pid) => vid == 0x1532 && pid is 0x054E or 0x0550;

    internal static bool BarracudaInterface(int pid, string? name, int input, int output, Func<bool> vendorUsage) =>
        input == 64 && output == 64 && pid is 0x054E or 0x0550 &&
        string.Equals(name?.Trim(), pid == 0x054E ? "Razer Barracuda X" : "Razer Barracuda X 2.4",
            StringComparison.OrdinalIgnoreCase) && vendorUsage();

    private bool _missingHt6;
    public bool MissingReading(string id) => id == "fifine:ht6" && _missingHt6;

    public string Name => "receivers";
    public TimeSpan PollInterval => TimeSpan.FromSeconds(15);

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        var devices = DeviceList.Local.GetHidDevices().ToArray();
        var matched = new HashSet<int>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // V3 X cable has priority. Both transports use the same persistent identity.
        foreach (var dev in devices.OrderByDescending(d => (d.VendorID, d.ProductID) == (0x1532, 0x057C)))
        {
            try
            {
                bool openFailed = false;
                string? replyDiagnostic = null;
                DeviceBattery? WithStream(Func<HidStream, DeviceBattery?> query)
                {
                    if (!dev.TryOpen(out var stream))
                    {
                        openFailed = true;
                        return null;
                    }
                    using (stream) return query(stream);
                }
                Func<DeviceBattery?>? read = (dev.VendorID, dev.ProductID) switch
                {
                    (0x1532, 0x054E or 0x0550) when BarracudaInterface(dev.ProductID, dev.GetProductName(),
                        dev.GetMaxInputReportLength(), dev.GetMaxOutputReportLength(), () => HasUsage(dev, 0xFF000001))
                        => () => WithStream(s => ReceiverLink.Barracuda(dev, s)),
                    (0x3142, 0x00C3) when Matches(dev, "fifine HT6 wireless", 0xFF900001) && BlkInterface(dev)
                        => () => WithStream(s => Exchange(s, BlkRequest(), ReceiverProfiles.Ht6, 1200)),
                    (0x3837, 0x1018) when dev.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase) &&
                        Matches(dev, "MCHOSE K7 V2 Ultra+", 0xFF010001) && HasReports(dev, 0x4D)
                        => () => WithStream(s => Exchange(s, ReceiverProfiles.K7Request(), ReceiverProfiles.K7)),
                    (0x1532, 0x057C or 0x057D) when !result.Any(r => r.Id == "razer:blackshark:v3x") &&
                        dev.DevicePath.Contains("mi_00", StringComparison.OrdinalIgnoreCase) && dev.GetMaxFeatureReportLength() == 64 &&
                        Matches(dev, dev.ProductID == 0x057C ? "BlackShark V3 X USB" : "BlackShark V3 X", 0xFF820001)
                        => () => WithStream(s => ReceiverProfiles.BlackShark(s, dev.ProductID == 0x057C)),
                    (0x3837, 0x4150) when Matches(dev, "MCHOSE K7 Ultra", 0xFF010001)
                        => () => ReceiverLink.K7(dev),
                    (0x291D, 0x385D) when Matches(dev, "MCHOSE V9 PRO", 0xFF900001) => () => WithStream(s => ReadV9(s, false)),
                    (0x291D, 0x385D) when Matches(dev, "MCHOSE S9 PRO", 0xFF900001) && BlkInterface(dev)
                        => () => WithStream(s => ReadV9(s, false, true, info => replyDiagnostic = info)),
                    (0x10D6, 0xB011) when (Matches(dev, "HS5", 0xFF900001) ||
                        Matches(dev, "DP-HS-1015", 0xFF900001)) && BlkInterface(dev)
                        => () => WithStream(s => Exchange(s, BlkRequest(), ParseHs5, 1200)),
                    (0x32C2, 0x0064) when Matches(dev, "2.4G Mouse", 0xFFB50001) && HasReports(dev, 0xB5)
                        => () => WithStream(s => Exchange(s, [0xB5, 5, 0, 0, 0, 0, 0, 0], ParseB5, 1200)),
                    (0x3837, 0x600A) when Matches(dev, "MCHOSE V9 Turbo+", 0xFF900001) && HasReports(dev, 0x55)
                        => () => WithStream(s => ReadV9(s, true)),
                    (0x373B, 0x1216) when Matches(dev, "NK mouse NANO dongle", 0xFF050001) => () => WithStream(ReadNano),
                    (0x3151, 0x402D) when Matches(dev, "AJAZZ 2.4G 8K", 0xFFFF0002) => () => WithStream(ReadAjazz),
                    _ => null
                };
                if (read == null)
                {
                    if ((dev.VendorID, dev.ProductID) == (0x291D, 0x385D) &&
                        string.Equals(dev.GetProductName()?.Trim(), "Hide Wireless", StringComparison.OrdinalIgnoreCase))
                        Diagnostics[(0x291D, 0x385D)] = "Hide Wireless: unsupported profile, query skipped";
                    continue;
                }
                var key = (dev.VendorID, dev.ProductID);
                bool bridge = IsBarracuda(dev.VendorID, dev.ProductID);
                bool observe = bridge || key is (0x1532, 0x057C or 0x057D) or (0x3142, 0x00C3) or (0x3837, 0x1018) or (0x10D6, 0xB011) or (0x291D, 0x385D) or (0x32C2, 0x0064);

                DeviceBattery? Query()
                {
                    if (!observe) return read();
                    Diagnostics[key] = "matched, query incomplete";
                    try
                    {
                        var sample = read();
                        Diagnostics[key] = openFailed ? "open failed" :
                            sample != null ? $"valid reply {sample.Percent}%" :
                            replyDiagnostic ?? "opened, no valid battery reply";
                        return sample;
                    }
                    catch (Exception ex)
                    {
                        Diagnostics[key] = $"query failed: {ex.GetType().Name}";
                        throw;
                    }
                }

                DeviceBattery? reading;
                if (bridge)
                {
                    matched.Add(dev.ProductID);
                    paths.Add(dev.DevicePath);
                    if (!_bridges.TryGetValue(dev.DevicePath, out var gate))
                        _bridges[dev.DevicePath] = gate = new BarracudaGate();
                    reading = gate.Read(Environment.TickCount64, Query);
                }
                else reading = Query();
                if (reading is { } battery)
                {
                    _silent.Remove(dev.DevicePath);
                    result.Add(battery);
                }
                else if (_silent.Add(dev.DevicePath))
                    Log.Write($"receiver {dev.VendorID:X4}:{dev.ProductID:X4}: no valid battery reply");
            }
            catch (Exception ex) { Log.Error($"receiver {dev.VendorID:X4}:{dev.ProductID:X4}", ex); }
        }
        _missingHt6 = devices.Any(d => (d.VendorID, d.ProductID) == (0x3142, 0x00C3)) &&
            !result.Any(d => d.Id == "fifine:ht6");
        foreach (var path in _bridges.Keys.Where(path => !paths.Contains(path)).ToArray()) _bridges.Remove(path);
        foreach (int pid in new[] { 0x054E, 0x0550 })
            if (!matched.Contains(pid))
                Diagnostics[(0x1532, pid)] = devices.Any(d => d.VendorID == 0x1532 && d.ProductID == pid)
                    ? "no matching FF00:0001 interface (64 in/out), query skipped"
                    : "receiver absent at last scan";
        return result;
    }

    private static bool Matches(HidDevice d, string product, uint usage)
    {
        bool lengths = usage switch
        {
            0xFFB50001 => d.GetMaxInputReportLength() == 8 && d.GetMaxOutputReportLength() == 8,
            0xFFFF0002 => d.GetMaxFeatureReportLength() == 65 && d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase),
            0xFF010001 when d.ProductID == 0x1018 => d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 64,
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

    // #68 and #75: Windows reports 64 bytes out even when HidSharp omits
    // output IDs. Accept that case only on the named FF90 64/64 interfaces.
    private static bool BlkInterface(HidDevice d)
    {
        var desc = d.GetReportDescriptor();
        return BlkIds(desc.InputReports.Select(r => r.ReportID), desc.OutputReports.Select(r => r.ReportID));
    }

    internal static bool BlkIds(IEnumerable<byte> input, IEnumerable<byte> output) =>
        input.Contains((byte)0x55) && (!output.Any() || output.Contains((byte)0x55));

    internal static DeviceBattery? ParseHs5(ReadOnlySpan<byte> r) =>
        r.Length == 64 && r is [0x55, 0x65, 1, >= 1 and <= 100, ..]
            ? new("hs5:b011", "Dark Project HS5", DeviceKind.Headset, r[3], ChargeState.Unknown)
                { Transport = "2.4" } : null;

    internal static DeviceBattery? ParseB5(ReadOnlySpan<byte> r)
    {
        int level = r switch
        {
            [0xB5, 5, 0x94, 4, _, _, var p, _] => p,
            [0xB5, 0x67, _, _, _, _, _, var p] => p,
            _ => -1
        };
        return level is >= 0 and <= 100
            ? new("b5:32c2:0064", L.GenericMouse, DeviceKind.Mouse, level, ChargeState.Unknown)
                { Transport = "2.4" } : null;
    }

    private static byte[] BlkRequest()
    {
        var request = new byte[64];
        request[0] = 0x55;
        request[1] = 0x65;
        request[2] = 1;
        return request;
    }

    private static DeviceBattery? ReadV9(HidStream stream, bool turbo, bool s9 = false, Action<string>? onReply = null)
    {
        byte[] request = BlkRequest();
        if (!s9) return Exchange(stream, request, r => ParseV9(r, turbo));

        string status = "opened, no input before timeout";
        var reading = Exchange(stream, request, r =>
        {
            var sample = ParseS9(r);
            if (sample == null) status = DescribeS9(r, request);
            return sample;
        }, 1200);
        if (reading == null) onReply?.Invoke(status);
        return reading;
    }

    // Only classify known fields. Do not copy arbitrary headset traffic into public reports.
    internal static string DescribeS9(ReadOnlySpan<byte> reply, ReadOnlySpan<byte> request)
    {
        if (reply.SequenceEqual(request)) return "request echoed";
        if (reply.Length != 64) return $"unexpected length ({reply.Length} bytes)";
        if (reply[0] != 0x55 || reply[1] != 0x65) return "unrelated report (64 bytes)";
        if (reply[2] > 100) return "battery level out of range";
        return $"unrecognized battery state ({reply[3]:X2})";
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

    internal static T Exchange<T>(HidStream stream, byte[] request, Func<ReadOnlySpan<byte>, T> parse, int timeout = 700)
    {
        stream.WriteTimeout = 300;
        stream.Write(request);
        var buffer = new byte[request.Length];
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < timeout)
        {
            stream.ReadTimeout = Math.Max(1, timeout - (int)timer.ElapsedMilliseconds);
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
