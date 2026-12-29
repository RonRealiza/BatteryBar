using System;
using System.Collections.Generic;
using System.Linq;

namespace BatteryBar;

/// <summary>Устройство в списке «какое не определилось»: HID (по VID/PID) или Bluetooth.</summary>
internal sealed record ReportCandidate(string Title, int? VendorId, int? ProductId, string? BluetoothName, bool Connected)
{
    public override string ToString() => Title;
}

internal static class DeviceSupport
{
    internal static bool HasModel(string model)
    {
        string compact = string.Concat(model.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        return compact is not ("" or "24gwirelessreceiver" or "24ghzwirelessreceiver" or
            "24gwirelessdevice" or "usbreceiver" or "wirelessreceiver" or "usbwirelessreceiver" or
            "24gmouse" or "wirelessmouse" or "wirelesskeyboard" or "24gwirelessmouse");
    }

    internal static bool CanConfirm(DeviceBattery d) =>
        !d.Offline && !d.Stale && !d.Sleeping && d.Percent is >= 0 and <= 100;

    // Only list profiles with verified readings in the compatibility table.
    // Generic Bluetooth and shared receiver IDs do not identify a model.
    internal static string Status(DeviceBattery d)
    {
        string support = d.Id.Split(':', 2)[0] switch
        {
            "ds" or "xbox" or "zh870" => L.VerifiedSupport,
            "xenta" when d.Id is "xenta:fa60:x11" or "xenta:fa60:0e" => L.VerifiedSupport,
            "xenta" when d.VerifiedX6Receiver => L.VerifiedSupport,
            "lamzu" or "lamzu-usb" when d.Id is "lamzu:373E:001E" or "lamzu-usb:373E:001C" => L.VerifiedSupport,
            "hyperx" when d.Id is "hyperx:05B7" or "hyperx:0C9D" => L.VerifiedSupport,
            "xenta" or "mchose" or "compx" or "compx-usb" or "hyperx" or "ds4" or "g435" or "lamzu" or "lamzu-usb" => L.TrialSupport,
            _ => CanConfirm(d) ? L.BatteryRead : L.NoReading
        };
        return CanConfirm(d) || support == L.NoReading ? support : support + " · " + L.NoReading;
    }

    internal static string CandidateStatus(ReportCandidate c, IReadOnlyList<DeviceBattery> devices)
    {
        if (!c.Connected) return L.Offline;
        var match = (c.VendorId, c.ProductId) switch
        {
            (0x03F0, 0x05B7 or 0x0C9D) => $"hyperx:{c.ProductId:X4}",
            (0x291D, 0x385D) when c.Title.StartsWith("MCHOSE S9 PRO  (", StringComparison.OrdinalIgnoreCase) => "mchose:s9pro",
            (0x3554 or 0x373B, int pid) when c.VendorId is int vid => ConnectionPairs.CompxId(vid, pid),
            _ => null
        };
        if (match != null && devices.FirstOrDefault(d => d.Id == match) is { } device) return Status(device);
        return (c.VendorId, c.ProductId) switch
        {
            (0x373E, 0x001C or 0x001E) => L.VerifiedSupport,
            (0x03F0, 0x06BE or 0x02CC) or (0x373E, 0x001D) => L.TrialSupport,
            (0x054C, 0x0CE6 or 0x0DF2) or (0x03F0, 0x05B7 or 0x0C9D) => L.VerifiedSupport,
            (0x291D, 0x385D) when c.Title.StartsWith("Hide Wireless  (", StringComparison.OrdinalIgnoreCase) => L.UnsupportedProfile,
            (0x291D, 0x385D) when c.Title.StartsWith("MCHOSE S9 PRO  (", StringComparison.OrdinalIgnoreCase) => L.TrialSupport,
            _ => L.UnknownSupport
        };
    }
}
