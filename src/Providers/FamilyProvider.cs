using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using HidSharp;

namespace BatteryBar.Providers;

internal sealed class FamilyProvider(Func<bool>? pmoEnabled = null) : IBatteryProvider, IDisposable
{
    public string Name => "families";
    public TimeSpan PollInterval => TimeSpan.FromSeconds(30);
    private byte _sequence;
    private readonly HashSet<uint> _silent = new();
    private readonly Dictionary<string, HidStream> _listeners = new();

    internal static int InterfaceOf(string path)
    {
        int at = path.IndexOf("mi_", StringComparison.OrdinalIgnoreCase);
        return at >= 0 && at + 5 <= path.Length &&
            int.TryParse(path.AsSpan(at + 3, 2), NumberStyles.HexNumber, null, out int mi) ? mi : -1;
    }

    private static uint Id(HidDevice d) => ((uint)d.VendorID << 16) | (ushort)d.ProductID;
    private static IEnumerable<uint> Usages(HidDevice d) =>
        d.GetReportDescriptor().DeviceItems.SelectMany(item => item.Usages.GetAllValues());

    private static bool Matches(HidDevice d, Profile p)
    {
        int mi = InterfaceOf(d.DevicePath);
        int input = d.GetMaxInputReportLength(), output = d.GetMaxOutputReportLength();
        int feature = d.GetMaxFeatureReportLength();
        return Compatible(p, mi, input, output, feature, () => Usages(d), Id(d));
    }

    internal static bool Compatible(Profile p, int mi, int input, int output, int feature,
        Func<IEnumerable<uint>> usages, uint id = 0)
    {
        if (p.Interface >= 0 && mi != p.Interface) return false;
        if (p.Protocol == Family.Sonix && (input != 33 || output != 33)) return false;
        try
        {
            return usages().Any(u => p.Accepts(mi, u, input, output, feature) &&
                (id is not (0x0ECB206B or 0x0ECB2115) || u == 0x00010000));
        }
        catch (NotSupportedException) { return false; }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var devices = DeviceList.Local.GetHidDevices().Where(d => Profile.Catalog.ContainsKey(Id(d)))
            .OrderByDescending(d => Profile.Catalog[Id(d)].Cable).ToArray();
        var result = new List<DeviceBattery>();
        var active = new HashSet<string>();
        foreach (var dev in devices)
        {
            uint id = Id(dev);
            var p = Profile.Catalog[id];
            try
            {
                if (!Matches(dev, p)) continue;
                string product;
                try { product = dev.GetProductName()?.Trim() ?? ""; }
                catch (IOException) { product = ""; }
                // ZH870 has its own polling and charge smoothing. Other SONiX models share its USB ID.
                if (ZornherProvider.SupportsProduct(id, product)) continue;
                // The exact AJAZZ variant has a different feature report ID in ReceiverProvider.
                if (id == 0x3151402D && product.Equals("AJAZZ 2.4G 8K", StringComparison.OrdinalIgnoreCase)) continue;
                var protocol = p.Protocol;
                string name = protocol is Family.Asus or Family.AsusSteps or Family.AsusKeyboard or
                    Family.Jbl or Family.Glorious or Family.Quantum or Family.Nari or Family.R5Ultra || product.Length == 0 ? p.Name : product;
                string key = protocol is Family.Asus or Family.AsusSteps or Family.Split or Family.Quantum or Family.Glorious or Family.R5Ultra
                    ? $"family:{protocol}:{p.Name}" : $"family:{id:X8}";
                if (result.Any(r => r.Id == key)) continue;
                if (protocol == Family.Incott)
                {
                    if (Drain(dev) is { } sample)
                        result.Add(new(key, name, DeviceKind.Mouse, sample.Percent, sample.State));
                    active.Add(dev.DevicePath);
                    continue;
                }
                if (!dev.TryOpen(out var stream)) continue;
                int before = result.Count;
                using (stream)
                {
                    stream.WriteTimeout = 300;
                    if (protocol == Family.Rongyuan)
                        ReadSlots(stream, key, name, result);
                    else
                    {
                        Reading? sample = protocol == Family.Split
                            ? Split(dev, devices, stream) : Read(dev, stream, protocol);
                        if (sample is { } s)
                            result.Add(new(key, name, Kind(protocol), s.Percent, s.State));
                    }
                }
                for (int i = before; i < result.Count; i++)
                    if (p.Cable || protocol is Family.R5Ultra or Family.Sonix or Family.ViaDongle)
                        result[i] = result[i] with { Transport = p.Cable ? "USB" : "2.4" };
                if (before == result.Count)
                {
                    if (_silent.Add(id)) Log.Write($"{protocol} {id:X8}: no valid battery reply");
                }
                else _silent.Remove(id);
            }
            catch (Exception ex) { Log.Error($"{p.Protocol} {id:X8}", ex); }
        }
        foreach (var path in _listeners.Keys.Except(active).ToArray())
            if (_listeners.Remove(path, out var old)) old.Dispose();
        return result;
    }

    // Keep passive input queued between polls. Never send a query to the Incott collection.
    private Reading? Drain(HidDevice d)
    {
        if (!_listeners.TryGetValue(d.DevicePath, out var input))
        {
            if (!d.TryOpen(out input)) return null;
            _listeners.Add(d.DevicePath, input);
        }
        input.ReadTimeout = 12;
        var report = new byte[33];
        Reading? last = null;
        for (int i = 0; i < 128; i++)
        {
            int n;
            try { n = input.Read(report, 0, report.Length); }
            catch (TimeoutException) { break; }
            if (n <= 0) break;
            last = BatteryReports.Parse(Family.Incott, report.AsSpan(0, n)) ?? last;
        }
        return last;
    }

    public void Dispose()
    {
        foreach (var stream in _listeners.Values) stream.Dispose();
        _listeners.Clear();
    }

    internal static DeviceKind Kind(Family f) => f switch
    {
        Family.Sonix or Family.SonixInfo or Family.AsusKeyboard or Family.ViaDongle => DeviceKind.Keyboard,
        Family.Jabra or Family.Jbl or Family.Bragi or Family.Nari or Family.Quantum => DeviceKind.Headset,
        _ => DeviceKind.Mouse
    };

    private static byte[] Feature(HidStream stream, int length, byte report)
    {
        var data = new byte[length];
        data[0] = report;
        stream.GetFeature(data);
        return data;
    }

    private static void ReadSlots(HidStream stream, string key, string name, List<DeviceBattery> result)
    {
        stream.SetFeature(BatteryReports.Request(Family.Rongyuan, 65));
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Thread.Sleep(25);
            var report = Feature(stream, 65, 0);
            var keyboard = BatteryReports.Slot(report, false);
            var mouse = BatteryReports.Slot(report, true);
            if (keyboard == null && mouse == null) continue;
            if (keyboard is { } k) result.Add(new(key, name, DeviceKind.Keyboard, k.Percent, k.State));
            if (mouse is { } m) result.Add(new(key + ":mouse", name, DeviceKind.Mouse, m.Percent, m.State));
            return;
        }
    }

    internal static byte[]? Receive(HidStream stream, int size, Func<byte[], bool> matches, int timeout = 450)
    {
        var timer = Stopwatch.StartNew();
        var data = new byte[size];
        while (timer.ElapsedMilliseconds < timeout)
        {
            stream.ReadTimeout = Math.Max(1, timeout - (int)timer.ElapsedMilliseconds);
            int n;
            try { n = stream.Read(data, 0, size); }
            catch (TimeoutException) { return null; }
            if (n <= 0) break;
            var frame = n == size ? data : data[..n];
            if (matches(frame)) return frame;
        }
        return null;
    }

    private static Reading? Split(HidDevice sender, HidDevice[] devices, HidStream stream)
    {
        // Never pair collections across two indistinguishable receivers.
        var inputs = devices.Where(d => Id(d) == Id(sender) && d.GetMaxInputReportLength() == 17 &&
            InterfaceOf(d.DevicePath) == InterfaceOf(sender.DevicePath) &&
            ReceiverProvider.HasUsage(d, 0xFF010000)).ToArray();
        if (inputs.Length != 1 || !inputs[0].TryOpen(out var input)) return null;
        using (input)
        {
            stream.SetFeature(BatteryReports.Request(Family.Split, 17));
            Reading? Parse(byte[] r) => BatteryReports.Parse(Family.Split, r, Id(sender));
            return Receive(input, 17, r => Parse(r) != null, 650) is { } reply ? Parse(reply) : null;
        }
    }

    internal static bool PmoPresent()
    {
        try { return DeviceList.Local.GetHidDevices(0x36B0, 0x3002).Any(d => Matches(d, Profile.Catalog[0x36B03002])); }
        catch (Exception ex) { Log.Error("PMO detection", ex); return false; }
    }

    internal static Reading? Pmo(Func<byte, byte[]?> send)
    {
        static bool Valid(byte[]? r, byte command) =>
            r is { Length: 33 } and [0, 0xAA, var echo, 0, 0, _, _, _, 0x55, ..] && echo == command;
        try
        {
            if (!Valid(send(0x10), 0x10)) return null;
            var reply = send(0x30);
            return Valid(reply, 0x30) && reply![9] <= 100 ? new(reply[9]) : null;
        }
        finally { send(0x11); }
    }

    private Reading? Read(HidDevice d, HidStream stream, Family f)
    {
        int size = d.GetMaxInputReportLength(), feature = d.GetMaxFeatureReportLength();
        byte seq = ++_sequence;
        Reading? Parse(byte[] r) => BatteryReports.Parse(f, r, Id(d), seq);
        Reading? Listen(int ms = 450) =>
            Receive(stream, size, r => Parse(r) != null, ms) is { } r ? Parse(r) : null;

        switch (f)
        {
            case Family.Jbl:
                if (Feature(stream, feature, 0x68) is not [0x68, 1, ..]) return null;
                return Parse(Feature(stream, feature, 0x49));
            case Family.Quantum:
                stream.SetFeature(BatteryReports.Request(f, feature));
                return Listen(800);
            case Family.R5Ultra:
                stream.SetFeature(BatteryReports.Request(f, feature));
                return ReadR5(() => { Thread.Sleep(20); return Feature(stream, feature, 0); }, Id(d));
            case Family.Nari:
            case Family.DriverCore:
            case Family.Glorious:
            case Family.Link:
            case Family.Mchose:
                var query = BatteryReports.Request(f, feature);
                int attempts = f == Family.Link ? 4 : f == Family.Mchose ? 2 : 1;
                for (int i = 0; i < attempts; i++)
                {
                    if (i == 1 && f == Family.Mchose) query[0] = 0x11;
                    try
                    {
                        if (i == 0 || f == Family.Mchose) stream.SetFeature(query);
                        Thread.Sleep(f switch { Family.Link => 40, Family.DriverCore => 200, _ => 120 });
                        var reply = Feature(stream, feature, query[0]);
                        if (reply[0] == query[0] && Parse(reply) is { } reading) return reading;
                    }
                    catch (IOException) when (i == 0 && f == Family.Mchose) { }
                }
                return null;
            case Family.SonixInfo:
                return Info(stream, size);
            case Family.Sonix:
                stream.Write(BatteryReports.Request(f, size));
                var level = Listen();
                return level == null && Id(d) is 0x0C45FEFE or 0x05AC024F ? Info(stream, size) : level;
            case Family.ViaDongle:
            case Family.Bragi:
                // Require two matching readings on shared dongles and untagged Bragi replies.
                var packet = BatteryReports.Request(f, size);
                stream.Write(packet);
                if (Listen() is not { } first)
                {
                    if (f != Family.ViaDongle || pmoEnabled?.Invoke() != true ||
                        !ReceiverProvider.HasReports(d, 0)) return null;
                    return Pmo(cmd =>
                    {
                        var request = new byte[33];
                        request[1] = 0xAA;
                        request[2] = cmd;
                        request[5] = 0x18;
                        stream.Write(request);
                        return Receive(stream, 33, r => r is [0, 0xAA, var echo, ..] && echo == cmd, 600);
                    });
                }
                stream.Write(packet);
                return Listen() == first ? first : null;
            default:
                stream.Write(BatteryReports.Request(f, size, seq));
                return Listen();
        }
    }

    internal static Reading? ReadR5(Func<byte[]> get, uint id)
    {
        // A3 means the receiver is still waiting for the mouse. Do not resend the request.
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var reply = get();
            if (reply is not [0, 0xA3, 2, 2, 0, 0x83, 0, ..])
                return BatteryReports.Parse(Family.R5Ultra, reply, id);
        }
        return null;
    }

    private static Reading? Info(HidStream stream, int size)
    {
        var packet = BatteryReports.Request(Family.SonixInfo, size);
        stream.Write(packet);
        var head = Receive(stream, size, r => r is [0, 0x55, 0x10, _, 0, ..]);
        if (head == null) return null;
        if (size == 33)
        {
            // Complete the 56-byte transfer even if the battery field is empty.
            foreach (byte offset in new byte[] { 24, 48 })
            {
                packet[4] = offset;
                if (offset == 48) { packet[3] = 8; packet[7] = 1; }
                stream.Write(packet);
                Receive(stream, size, r => r is [0, 0x55, 0x10, _, var at, ..] && at == offset, 150);
            }
        }
        return BatteryReports.Parse(Family.SonixInfo, head);
    }
}
