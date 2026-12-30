using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BatteryBar;

internal readonly record struct ChargePoint(DateTime Utc, int Level, ChargeState State, bool Interrupted = false)
{
    internal bool Charging => State is ChargeState.Charging or ChargeState.Full;
    internal bool Follows(ChargePoint previous) =>
        !Interrupted && Utc > previous.Utc && Utc - previous.Utc <= TimeSpan.FromMinutes(16);
}

internal sealed class ChargeHistory(string path)
{
    private readonly object _gate = new();
    private Dictionary<string, List<ChargePoint>> _series = new();
    // Runtime only. A short sleep or a restart can fit between two ten-minute samples.
    private readonly Dictionary<string, DateTime> _continuous = new();
    private bool _loaded, _dirty;
    private DateTime _nextPrune, _nextSave;
    internal volatile bool Enabled;
    internal volatile bool SaveFailed;
    internal int Revision { get; private set; }

    private static string Key(string id) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));

    // Called on the monitor thread. Never poll hardware just to build a graph.
    internal void Observe(IReadOnlyList<DeviceBattery> devices) => Record(devices, DateTime.UtcNow);

    internal void Record(IReadOnlyList<DeviceBattery> devices, DateTime now)
    {
        lock (_gate)
        {
            if (!Enabled) _continuous.Clear();
            if (!Enabled && now < _nextPrune) return;
            // While recording is off, only expire data from a previous opt-in.
            if (!Enabled && !_loaded && !File.Exists(path))
            {
                _nextPrune = now.AddHours(1);
                return;
            }
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    if (File.Exists(path))
                        _series = JsonSerializer.Deserialize<Dictionary<string, List<ChargePoint>>>(File.ReadAllText(path)) ?? new();
                }
                catch (Exception ex) { Log.Error("history load", ex); }
                _nextPrune = default;
                Revision++;
            }
            if (now >= _nextPrune)
            {
                foreach (var (key, points) in _series.ToArray())
                {
                    if (points == null || points.RemoveAll(p => p.Utc < now.AddDays(-30) || p.Utc > now ||
                        p.Level is < 0 or > 100 || !Enum.IsDefined(p.State)) > 0) { _dirty = true; Revision++; }
                    if (points == null || points.Count == 0) _series.Remove(key);
                }
                _nextPrune = now.AddHours(1);
            }
            foreach (var id in _continuous.Keys.ToArray())
                if (!Enabled || !devices.Any(d => d.Id == id && !d.Sleeping && !d.Offline && !d.Stale && d.Percent != null))
                    _continuous.Remove(id);
            foreach (var d in Enabled ? devices : Array.Empty<DeviceBattery>())
            {
                if (d.Offline || d.Sleeping || d.Stale || d.Percent is not (>= 0 and <= 100) || d.UpdatedUtc > now) continue;
                bool gapInSession = !_continuous.TryGetValue(d.Id, out var seen) ||
                    now - seen > TimeSpan.FromMinutes(3);
                if (now - d.UpdatedUtc > TimeSpan.FromMinutes(5))
                {
                    if (!gapInSession) _continuous[d.Id] = now;
                    continue;
                }
                _continuous[d.Id] = now;
                var key = Key(d.Id);
                if (!_series.TryGetValue(key, out var points)) _series[key] = points = new();
                var point = new ChargePoint(d.UpdatedUtc, d.Percent.Value, d.State);
                if (points.Count > 0)
                {
                    var prev = points[^1];
                    var gap = point.Utc - prev.Utc;
                    if (gap <= TimeSpan.Zero) continue;
                    if (gapInSession)
                        point = point with { Interrupted = true };
                    else if (gap < TimeSpan.FromMinutes(1) ||
                        (gap < TimeSpan.FromMinutes(10) && prev.Charging == point.Charging)) continue;
                }
                points.Add(point);
                Revision++;
                _dirty = true;
            }
            if (!_dirty || now < _nextSave) return;
            _nextSave = now.AddMinutes(1);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(_series));
                File.Move(path + ".tmp", path, true);
                if (SaveFailed) Revision++;
                SaveFailed = _dirty = false;
            }
            catch (Exception ex) { Revision++; SaveFailed = true; Log.Error("history save", ex); }
        }
    }

    internal ChargePoint[] Read(string id, DateTime start)
    {
        lock (_gate)
            return _series.TryGetValue(Key(id), out var points)
                ? points.Where(p => p.Utc >= start).ToArray() : [];
    }

    internal void Clear()
    {
        lock (_gate)
        {
            File.Delete(path + ".tmp");
            File.Delete(path);
            _series.Clear();
            _continuous.Clear();
            _nextSave = default;
            SaveFailed = _dirty = false;
            Revision++;
        }
    }

    internal readonly record struct Cycle(DateTime Start, TimeSpan Active, int Drop);

    // Both ends must be observed. Exclude gaps, sleep and periods of unknown
    // state, and discard spans with an unobserved recharge.
    internal static Cycle[] RecentCycles(IReadOnlyList<ChargePoint> points, int limit = 2)
    {
        var cycles = new List<Cycle>();
        DateTime? start = null;
        bool seenCharge = false;
        TimeSpan active = TimeSpan.Zero;
        int drop = 0;
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (p.Charging)
            {
                if (start.HasValue && active >= TimeSpan.FromMinutes(30) && drop > 0)
                    cycles.Add(new(start.Value, active, drop));
                start = null;
                active = TimeSpan.Zero;
                drop = 0;
                seenCharge = true;
                continue;
            }
            if (!seenCharge || p.State != ChargeState.Discharging) continue;
            start ??= p.Utc;
            var previous = points[i - 1];
            if (previous.State != ChargeState.Discharging) continue;
            if (p.Level > previous.Level + 2)
            {
                seenCharge = false;
                start = null;
                continue;
            }
            if (!p.Follows(previous)) continue;
            active += p.Utc - previous.Utc;
            drop += previous.Level - p.Level;
        }
        return cycles.TakeLast(limit).Reverse().ToArray();
    }

    // Weight by observed time. Never interpolate across a suspension or recharge.
    internal static double? Rate(IReadOnlyList<ChargePoint> points)
    {
        double hours = 0;
        int drop = 0;
        for (int i = 1; i < points.Count; i++)
        {
            var a = points[i-1];
            var b = points[i];
            if (!b.Follows(a) || a.Charging || b.Charging || b.Level > a.Level) continue;
            hours += (b.Utc - a.Utc).TotalHours;
            drop += a.Level - b.Level;
        }
        return hours >= 0.5 && drop > 0 ? drop / hours : null;
    }
}
