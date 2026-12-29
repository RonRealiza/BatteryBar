using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// Xenta broadcasts (BatteryHub misc_mice.cpp). FA60 is shared by several
// models. Listen only on the telemetry collection, never send a command.
internal sealed class AttackSharkProvider : IBatteryProvider, IDisposable
{
    // Reports select a VID/PID group. A cable sample cannot explain a silent receiver.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> Diagnostics = new();
    internal static string LastBattery(int pid) => Diagnostics.GetValueOrDefault(pid, "no active listener");

    internal static string? Diagnostic(ReadOnlySpan<byte> frame) =>
        frame is [3, var marker, 0x40 or 0x41, var state, var value]
            ? $"Xenta battery marker={marker:X2} event={frame[2]:X2} state={state:X2} value={value}" : null;

    private sealed class Listener(HidStream stream, Confirmation confirmation) : IDisposable
    {
        private readonly Confirmation _confirmation = confirmation;
        private string? _observation;
        internal string Observation => _observation == null ? "no battery frame observed" :
            $"{_observation}, age={(Environment.TickCount64 - _lastSample) / 1000}s";
        private long _nextLog;
        private long _lastSample;

        public DeviceBattery? Drain()
        {
            stream.ReadTimeout = 10;
            var frame = new byte[5];
            DeviceBattery? confirmed = null;
            for (int i = 0; i < 64; i++)
            {
                int n;
                try { n = stream.Read(frame, 0, frame.Length); }
                catch (TimeoutException)
                {
                    break;
                }
                if (n <= 0) break;
                // Allow sparse broadcasts across monitor ticks, but never
                // confirm an old sample after a long pause.
                if (Environment.TickCount64 - _lastSample > 30000) _confirmation.Accept([]);
                var sample = _confirmation.Accept(frame.AsSpan(0, n));
                confirmed = sample ?? confirmed;
                if (Diagnostic(frame.AsSpan(0, n)) is { } info)
                {
                    _lastSample = Environment.TickCount64;
                    _observation = info + (sample != null ? " (confirmed)" :
                        _confirmation.Pending ? " (waiting for repeat)" : " (unsupported or invalid sample)");
                    if (Environment.TickCount64 < _nextLog) continue;
                    Log.Write(info);
                    _nextLog = Environment.TickCount64 + 60000;
                }
            }
            return confirmed;
        }

        public void Dispose() => stream.Dispose();
    }

    private readonly Dictionary<string, Listener> _listeners = new();
    public string Name => "attackshark";

    // The first broadcast on reconnect can be a spurious 100%.
    // FA60 protocol reference: daeoxide/attackshark-battery-windows.
    internal sealed class Confirmation(string product = "", string maker = "", int pid = 0xFA60)
    {
        private readonly string? _model = (product.Trim().ToUpperInvariant(), maker.Trim().ToUpperInvariant()) switch
        {
            ("X11PRO V2", "ATTACK SHARK") => "Attack Shark X11PRO V2",
            ("G11 2.4G", "FURYCUBE") => "Furycube G11",
            _ => null
        };
        // Shared USB names require a matching telemetry marker.
        // #98/#104 verified the Beken 2.4 GHz variant only. Keep the existing settings ID.
        private readonly bool _beken = pid == 0xFA60 && product.Trim().Equals("2.4G Wireless Device", StringComparison.OrdinalIgnoreCase)
            && maker.Trim().Equals("Beken", StringComparison.OrdinalIgnoreCase);
        private readonly bool _generic = product.Trim().Equals("2.4G Wireless Device", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(maker);
        private (byte Marker, byte Event, byte State, byte Level)? _previous;
        internal bool Pending => _previous.HasValue;

        private string? Identify(byte code)
        {
            string label = product.Trim().ToUpperInvariant();
            if (code == 0x47 && pid is 0xFA60 or 0x2015)
                return label switch
                {
                    "IO NOVA SE V2" => "IO Nova SE V2",
                    "IO NOVA SE" or "NOVA SE" => "IO Nova SE",
                    _ => null
                };
            if (pid == 0x2015 || label.StartsWith("IO NOVA", StringComparison.Ordinal) ||
                (pid == 0xFA61 && code != 0x10)) return null;
            if (_model != null) return _model;
            if (code == 0x24 && (_generic || label is "" or "V6" or "ATTACK SHARK V6")) return "Attack Shark V6";
            if (_beken && code == 0x10) return "Attack Shark X6 / R1";
            // #102 shares the generic name. Keep the manufacturer exception specific to X11.
            if (code == 0x55 && (_generic || (pid == 0xFA60 && label == "2.4G WIRELESS DEVICE" &&
                maker.Trim().Equals("LXDDZ", StringComparison.OrdinalIgnoreCase)))) return "Attack Shark X11";
            if (_generic && code == 0x0E) return "Attack Shark G3 Pro";
            string? model = code switch
            {
                0x10 => label.Contains("X6") ? "X6" : label.Contains("R1") ? "R1" : "X6 / R1",
                0x4E => "X3 Max", 0xE5 => "V3 Pro", 0x07 => "X11 SE",
                0xBE => "X11 Pro", 0x08 => "X8 Pro", 0x55 => "X11",
                _ => null
            };
            if (model == null) return null;
            string compact = label.Replace(" ", "");
            string expected = model.Replace(" ", "").ToUpperInvariant();
            return _generic || compact == expected || compact == "ATTACKSHARK" + expected ||
                (compact is "" or "2.4GWIRELESSDEVICE" && maker.Trim().Equals("ATTACK SHARK", StringComparison.OrdinalIgnoreCase))
                ? "Attack Shark " + model : null;
        }

        public DeviceBattery? Accept(ReadOnlySpan<byte> frame)
        {
            // Non-battery events can be interleaved with two matching broadcasts.
            if (frame is [3, _, not 0x40, _, _] &&
                !(frame is [3, 0x47, 0x41, _, _] && Identify(0x47) != null)) return null;
            if (frame is not [3, var marker, 0x40 or 0x41, 1 or 2 or 3, >= 1 and <= 100] ||
                Identify(marker) is not string model ||
                (model == "Attack Shark V6" && frame[3] != 1) ||
                (marker == 0x10 && _model == null && frame[4] > 10))
            {
                _previous = null;
                return null;
            }
            var sample = (marker, frame[2], frame[3], frame[4]);
            bool confirmed = _previous == sample;
            _previous = sample;
            if (!confirmed) return null;
            string key = model switch
            {
                "Attack Shark X11" => "x11", "Attack Shark V6" => "24",
                "Furycube G11" => "g11", "Attack Shark X11PRO V2" => "x11prov2",
                _ => marker.ToString("x2")
            };
            int level = marker == 0x10 && _model == null ? frame[4] * 10 : frame[4];
            return new("xenta:fa60:" + key, model, DeviceKind.Mouse, level,
                frame[3] switch { 1 => ChargeState.Discharging, 3 => ChargeState.Charging, _ => ChargeState.Unknown })
                { Transport = pid == 0x2015 ? "USB" : "2.4", VerifiedX6Receiver = marker == 0x10 && _beken };
        }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var present = new HashSet<string>();
        var observations = new Dictionary<int, HashSet<string>>();
        var result = new List<DeviceBattery>();
        foreach (var dev in DeviceList.Local.GetHidDevices(0x1D57)
            .Where(d => d.ProductID is 0xFA60 or 0xFA61 or 0x2015).OrderBy(d => d.ProductID))
        {
            string path = dev.DevicePath;
            if (!observations.ContainsKey(dev.ProductID)) observations[dev.ProductID] = [];
            try
            {
                if (!_listeners.TryGetValue(path, out var listener))
                {
                    if (dev.GetMaxInputReportLength() != 5 || !ReceiverProvider.HasUsage(dev, 0x000A0000)) continue;
                    Confirmation confirm;
                    try
                    {
                        string product = dev.GetProductName() ?? "";
                        string maker;
                        try { maker = dev.GetManufacturer() ?? ""; }
                        catch (System.IO.IOException) { maker = ""; }
                        confirm = new Confirmation(product, maker, dev.ProductID);
                    }
                    catch (System.IO.IOException) { confirm = new Confirmation(pid: dev.ProductID); }
                    if (!dev.TryOpen(out var stream))
                    {
                        observations[dev.ProductID].Add("open failed");
                        continue;
                    }
                    _listeners[path] = listener = new Listener(stream, confirm);
                }
                if (listener.Drain() is { } reading) result.Add(reading);
                observations[dev.ProductID].Add(listener.Observation);
                present.Add(path);
            }
            catch (Exception ex) { Log.Error(Name, ex); }
        }
        foreach (int pid in Diagnostics.Keys.Except(observations.Keys)) Diagnostics.TryRemove(pid, out _);
        foreach (var (pid, entries) in observations)
            Diagnostics[pid] = entries.Count == 0 ? "no active listener" : string.Join("; ", entries.Order().Take(4));
        foreach (string key in _listeners.Keys.Except(present).ToArray())
            if (_listeners.Remove(key, out var old)) old.Dispose();
        return result.DistinctBy(d => d.Id).ToArray();
    }

    public void Dispose()
    {
        foreach (var listener in _listeners.Values) listener.Dispose();
        _listeners.Clear();
        Diagnostics.Clear();
    }
}
