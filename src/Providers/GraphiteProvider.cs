using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

// #71. FF90 is input-only. Do not write to the separate Actions firmware interface.
internal sealed class GraphiteProvider : IBatteryProvider, IDisposable
{
    public string Name => "graphite";
    public TimeSpan PollInterval => TimeSpan.FromSeconds(15);
    internal static volatile string LastCheck = "no listener";
    private HidStream? _input;
    private string? _path;
    private readonly Confirmation _confirmation = new();

    internal sealed class Confirmation
    {
        private (byte Level, byte State, long Time)? _last;
        public void Reset() => _last = null;

        public DeviceBattery? Accept(ReadOnlySpan<byte> packet, long now)
        {
            if (packet is not [0x55, 0x65, ..]) return null;
            if (packet.Length != 64 || ReceiverProvider.ParseV9(packet) is not { State: not ChargeState.Unknown } sample)
            {
                Reset();
                return null;
            }
            var previous = _last;
            _last = (packet[2], packet[3], now);
            return previous is { } p && p.Level == packet[2] && p.State == packet[3] && now - p.Time <= 120000
                ? sample with { Id = "graphite:4801", Name = "Graphite 2 Wireless", Transport = "2.4" } : null;
        }
    }

    private static bool Matches(HidDevice d) =>
        d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 0 &&
        ReceiverProvider.HasUsage(d, 0xFF900001) &&
        d.GetReportDescriptor().InputReports.Any(r => r.ReportID == 0x55) &&
        string.Equals(d.GetProductName()?.Trim(), "Graphite 2 Wireless", StringComparison.OrdinalIgnoreCase);

    public IEnumerable<DeviceBattery> Poll()
    {
        try
        {
            var device = DeviceList.Local.GetHidDevices(0x10D6, 0x4801).FirstOrDefault(Matches);
            if (device == null) { Dispose(); return []; }
            if (_path != device.DevicePath)
            {
                Dispose();
                if (!device.TryOpen(out _input)) return [];
                _path = device.DevicePath;
                LastCheck = "listening for 55 65";
            }
            var data = new byte[64];
            _input!.ReadTimeout = 12;
            DeviceBattery? latest = null;
            for (int i = 0; i < 64; i++)
            {
                int n;
                try { n = _input.Read(data, 0, data.Length); }
                catch (TimeoutException) { break; }
                if (n <= 0) { Dispose(); return []; }
                if (n < 2 || data[0] != 0x55 || data[1] != 0x65) continue;
                latest = _confirmation.Accept(data.AsSpan(0, n), Environment.TickCount64);
                LastCheck = latest == null ? "55 65 received, unconfirmed" : $"confirmed {latest.Percent}%";
            }
            return latest == null ? [] : [latest];
        }
        catch (Exception ex) { Dispose(); Log.Error(Name, ex); return []; }
    }

    public void Dispose()
    {
        _input?.Dispose();
        _input = null;
        _path = null;
        _confirmation.Reset();
        LastCheck = "no listener";
    }
}
