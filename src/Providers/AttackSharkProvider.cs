using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// Xenta broadcasts (BatteryHub misc_mice.cpp). FA60 is shared by several
// models. Listen only on the telemetry collection, never send a command.
internal sealed class AttackSharkProvider : IBatteryProvider, IDisposable
{
    private sealed class Listener(HidStream stream) : IDisposable
    {
        private readonly Confirmation _confirmation = new();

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
                    if (i == 0) _confirmation.Accept([]);
                    break;
                }
                if (n <= 0) break;
                confirmed = _confirmation.Accept(frame.AsSpan(0, n));
            }
            return confirmed;
        }

        public void Dispose() => stream.Dispose();
    }

    private readonly Dictionary<string, Listener> _listeners = new();
    public string Name => "attackshark";

    // The first broadcast on reconnect can be a spurious 100%.
    internal sealed class Confirmation
    {
        private int? _previous;

        public DeviceBattery? Accept(ReadOnlySpan<byte> frame)
        {
            int? level = frame is [3, 0x24, 0x40, 1, >= 1 and <= 100] ? frame[4] : null;
            bool confirmed = level.HasValue && level == _previous;
            _previous = level;
            return confirmed ? new("xenta:fa60:24", "Attack Shark V6", DeviceKind.Mouse,
                level, ChargeState.Discharging) : null;
        }
    }

    public IEnumerable<DeviceBattery> Poll()
    {
        var present = new HashSet<string>();
        var result = new List<DeviceBattery>();
        foreach (var dev in DeviceList.Local.GetHidDevices(0x1D57, 0xFA60))
        {
            string path = dev.DevicePath;
            try
            {
                if (!_listeners.TryGetValue(path, out var listener))
                {
                    if (dev.GetMaxInputReportLength() != 5 || !ReceiverProvider.HasUsage(dev, 0x000A0000)
                        || !dev.TryOpen(out var stream)) continue;
                    _listeners[path] = listener = new Listener(stream);
                }
                if (listener.Drain() is { } reading) result.Add(reading);
                present.Add(path);
            }
            catch (Exception ex) { Log.Error(Name, ex); }
        }
        foreach (string key in _listeners.Keys.Except(present).ToArray())
            if (_listeners.Remove(key, out var old)) old.Dispose();
        return result;
    }

    public void Dispose()
    {
        foreach (var listener in _listeners.Values) listener.Dispose();
        _listeners.Clear();
    }
}
