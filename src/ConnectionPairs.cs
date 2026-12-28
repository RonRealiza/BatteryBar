using System;
using System.Collections.Generic;

namespace BatteryBar;

// Keep existing IDs for custom names, ordering and icons. Only match documented
// transport pairs. A generic product string such as "Mouse" is not an identity.
internal static class ConnectionPairs
{
    // #27. The 8K receiver has a generic product string, also used by other mice.
    internal const string AtkReceiver = "Wireless mouse 8k dongle-L";
    private static bool IsAtkReceiver(DeviceBattery d) =>
        d.Kind == DeviceKind.Mouse && d.Id == "compx:373B:1278" &&
        d.Name.Equals(AtkReceiver, StringComparison.OrdinalIgnoreCase);

    internal static bool IsAtkF1(DeviceBattery d) =>
        d.Kind == DeviceKind.Mouse &&
        d.Id is "compx:373B:12A7" or "compx:373B:12A8" or "compx:373B:12A9" &&
        string.Equals(d.Name.Replace(" ", ""), "ATKF1V3ULTIMATE+", StringComparison.OrdinalIgnoreCase);

    internal static bool LegacyAtkCopy(DeviceBattery d) =>
        (IsAtkF1(d) && d.Id != "compx:373B:12A7") ||
        d is { Kind: DeviceKind.Mouse, Id: "compx:373B:1278", Name: "L" };

    internal sealed class AtkTransition
    {
        private int? _level;
        private long _observed;
        private DateTime _receivedUtc;

        internal void Merge(List<DeviceBattery> devices, long now)
        {
            var radio = devices.Find(IsAtkReceiver);
            var cable = devices.Find(IsAtkF1);
            if (radio != null || cable is not { Id: "compx:373B:12A7", State: ChargeState.Charging })
            {
                _level = radio is { State: ChargeState.Discharging, Stale: false, Offline: false, Sleeping: false,
                    Percent: > 0 and <= 100 } ? radio.Percent : null;
                _observed = now;
                _receivedUtc = radio?.UpdatedUtc is DateTime time && time != default ? time : DateTime.UtcNow;
            }
            MergeAtkF1(devices);
            // #27. The receiver can stop answering as soon as USB takes over.
            if (radio == null && _level is int last && now - _observed is >= 0 and <= 120000 &&
                devices.Find(IsAtkF1) is { State: ChargeState.Charging, Percent: int usb } current &&
                usb - last >= 10)
            {
                devices[devices.IndexOf(current)] = current with { Percent = last, Stale = true, UpdatedUtc = _receivedUtc };
            }
            else if (radio == null) _level = null;
        }
    }

    internal static void MergeAtkF1(List<DeviceBattery> devices)
    {
        DeviceBattery? best = null;
        static int Rank(DeviceBattery d) => d.State switch
        {
            ChargeState.Charging => 3, ChargeState.Full => 2, _ => 1
        };
        foreach (var d in devices)
            if (IsAtkF1(d) && (best == null || Rank(d) > Rank(best))) best = d;
        if (best == null) return;
        var radio = devices.Find(IsAtkReceiver);
        bool paired = radio != null;
        // #27: cable voltage can jump on plug-in. Use only a simultaneous
        // receiver reading, never a cached or extrapolated percentage.
        if (best is { Id: "compx:373B:12A7", State: ChargeState.Charging, Percent: int usb } &&
            radio is { State: ChargeState.Discharging, Stale: false, Offline: false, Sleeping: false, Percent: > 0 and <= 100 } &&
            usb - radio.Percent >= 10)
            best = best with { Percent = radio.Percent };
        if (paired) devices.RemoveAll(IsAtkReceiver);
        int index = devices.FindIndex(IsAtkF1);
        devices.RemoveAll(IsAtkF1);
        devices.Insert(index, best with { Id = "compx:373B:12A7", Name = "ATK F1 V3 ULTIMATE+",
            Transport = paired && best.Id == "compx:373B:12A7" ? "USB" : null });
    }

    private static readonly Dictionary<int, int> Compx = new()
    {
        [0xF50D] = 0xF50F, [0xF58A] = 0xF58C, [0xF58E] = 0xF58F,
        [0xF503] = 0xF502, [0xFB3E] = 0xFB3D, [0xF524] = 0xF526, [0xF5F7] = 0xF5F6
    };

    // Keep the 0.4.4 ID so the user's wired name, order and thresholds survive.
    internal const string PhantomCable = "compx:3554:F52E";
    internal static bool IsCable(int vendor, int product) =>
        (vendor == 0x3554 && product == 0xF52E) || Compx.ContainsValue(product);

    internal static bool Covered(int vendor, int receiver, HashSet<(int, int)> cables) =>
        (vendor == 0x3554 && receiver == 0xF52D && cables.Contains((vendor, 0xF52E))) ||
        (Compx.TryGetValue(receiver, out int cable) && cables.Contains((vendor, cable)));

    internal static string CompxId(int vid, int pid)
    {
        if (vid == 0x3554 && pid == 0xF52E) return PhantomCable;
        string prefix = IsCable(vid, pid) ? "compx-usb" : "compx";
        if (vid == 0x3554 && pid is 0xF50D or 0xF50F) return $"{prefix}:lamzu";
        return $"{prefix}:{vid:X4}:{pid:X4}";
    }

    private static readonly Dictionary<string, string> RadioToCable = BuildPairs();
    private static Dictionary<string, string> BuildPairs()
    {
        var result = new Dictionary<string, string>
        {
            ["compx:3554:F52D"] = PhantomCable,
            ["lamzu:373E:001D"] = "lamzu-usb:373E:001C",
            ["lamzu:373E:001E"] = "lamzu-usb:373E:001C"
        };
        foreach (int vendor in new[] { 0x3554, 0x373B })
            foreach (var (radio, cable) in Compx)
                result.Add(CompxId(vendor, radio), CompxId(vendor, cable));
        return result;
    }

    internal static bool CanHaveWirelessCopy(string id) =>
        id == PhantomCable ||
        id.StartsWith("compx-usb:", StringComparison.Ordinal) ||
        id.StartsWith("lamzu-usb:", StringComparison.Ordinal) ||
        (id.StartsWith("logi:", StringComparison.Ordinal) && id.EndsWith("|255", StringComparison.Ordinal));

    internal static bool SameDevice(DeviceBattery a, DeviceBattery b)
    {
        if (a.Id == b.Id || a.Kind != b.Kind) return false;
        if ((IsAtkReceiver(a) && IsAtkF1(b)) || (IsAtkReceiver(b) && IsAtkF1(a))) return true;
        if (RadioToCable.GetValueOrDefault(a.Id) == b.Id ||
            RadioToCable.GetValueOrDefault(b.Id) == a.Id) return true;
        if (a.Id.StartsWith("compx", StringComparison.Ordinal) || b.Id.StartsWith("compx", StringComparison.Ordinal))
            return false;
        if (a.Id.StartsWith("logi:", StringComparison.Ordinal) && b.Id.StartsWith("logi:", StringComparison.Ordinal))
            return CanHaveWirelessCopy(a.Id) != CanHaveWirelessCopy(b.Id) &&
                a.Name != "Logitech" && a.Name == b.Name;
        return a.Name == b.Name;
    }
}
