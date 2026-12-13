using System;
using System.Linq;

namespace BatteryBar;

// Preserve the exact last-seen timestamps in memory. Persist a timestamp-only
// change at most once a minute, but persist actual readings immediately.
internal sealed class StateCheckpoint
{
    private (DeviceBattery Device, DateTime Seen)[]? _previous;
    private long _savedAt;

    internal bool ShouldSave((DeviceBattery Device, DateTime Seen)[] current, long now, bool force)
    {
        if (_previous == null || current.Length != _previous.Length) return true;
        if (current.SequenceEqual(_previous)) return false;
        if (force || now - _savedAt >= 60000) return true;
        for (int i = 0; i < current.Length; i++)
            if (current[i].Device != _previous[i].Device) return true;
        return false;
    }

    internal void Saved((DeviceBattery Device, DateTime Seen)[] snapshot, long now)
    {
        _previous = snapshot;
        _savedAt = now;
    }
}
