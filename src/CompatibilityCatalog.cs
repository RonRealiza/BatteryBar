using System;
using System.Collections.Generic;
using System.Linq;
using BatteryBar.Providers;

namespace BatteryBar;

internal enum CatalogLink { Receiver, Cable, Bluetooth }

internal sealed record CatalogEntry(string Model, DeviceKind Kind, CatalogLink Link,
    string UsbId = "", bool Verified = false, int? Issue = null, string Note = "")
{
    public string Detail => Note switch
    {
        "voltage" => L.CatalogEstimate,
        "manual" => L.CatalogManual,
        "generic-55" => L.CatalogGeneric,
        _ => Note
    };
    public string ReportTitle => Issue.HasValue ? $"#{Issue}" : "";
    public string Category => CompatibilityCatalog.KindName(Kind);
    public string Connection => CompatibilityCatalog.LinkName(Link);
    public string Status => Verified ? L.VerifiedSupport : L.TrialSupport;
    private readonly string _usb = UsbId.Replace(":", "");
    private readonly string _key = CompatibilityCatalog.Normalize(Model + " " + (Note == "generic-55" ? "0x55" : Note));

    internal bool Matches(string query, DeviceKind? kind, CatalogLink? link) =>
        (kind == null || Kind == kind) && (link == null || Link == link) &&
        (_key.Contains(query, StringComparison.Ordinal) ||
         _usb.Contains(query, StringComparison.Ordinal));
}

internal static class CompatibilityCatalog
{
    internal static string KindName(DeviceKind kind) => L.IconName(kind switch
    {
        DeviceKind.Mouse => DeviceIcon.Mouse,
        DeviceKind.Keyboard => DeviceIcon.Keyboard,
        DeviceKind.Headset => DeviceIcon.Headset,
        DeviceKind.Gamepad => DeviceIcon.Gamepad,
        _ => DeviceIcon.Other
    });

    internal static string LinkName(CatalogLink link) => link switch
    {
        CatalogLink.Cable => L.CatalogCable,
        CatalogLink.Bluetooth => "Bluetooth",
        _ => L.CatalogReceiver
    };

    internal static readonly IReadOnlyList<CatalogEntry> Entries = Build();
    private static readonly HashSet<string> KnownIds = Entries.Select(e => e.UsbId)
        .Where(id => id.Length > 0).ToHashSet();

    internal static string? LookupId(ReportCandidate device)
    {
        if (device.VendorId is not int vendor || device.ProductId is not int product) return null;
        string id = $"{vendor:X4}:{product:X4}";
        return KnownIds.Contains(id) ? id : null;
    }

    internal static string Normalize(string value) =>
        string.Concat(value.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    internal static IEnumerable<CatalogEntry> Search(string input, DeviceKind? kind = null, CatalogLink? link = null)
    {
        string query = Normalize(input);
        if (query.StartsWith("VID", StringComparison.Ordinal) && query.Length >= 7 && query[3..7].All(char.IsAsciiHexDigit))
            query = query[3..].Replace("PID", "");
        else if (query.StartsWith("PID", StringComparison.Ordinal) && query.Length == 7) query = query[3..];
        return Entries.Where(row => row.Matches(query, kind, link));
    }

    private static IReadOnlyList<CatalogEntry> Build()
    {
        const DeviceKind mouse = DeviceKind.Mouse, keys = DeviceKind.Keyboard,
            audio = DeviceKind.Headset, pad = DeviceKind.Gamepad;
        const CatalogLink radio = CatalogLink.Receiver, usb = CatalogLink.Cable, bt = CatalogLink.Bluetooth;
        var rows = new List<CatalogEntry>
        {
            new("Attack Shark X6", mouse, radio, "1D57:FA60", true, 104, "Beken · 0x10"),
            new("Attack Shark X11", mouse, radio, "1D57:FA60", true, 63, "generic-55"),
            new("Attack Shark X11", mouse, radio, "1D57:FA60", false, 102, "LXDDZ"),
            new("Attack Shark G3 Pro", mouse, radio, "1D57:FA60", true, 68, "0x0E"),
            new("Attack Shark X11PRO V2", mouse, radio, "1D57:FA60"),
            new("Furycube G11", mouse, radio, "1D57:FA60"),
            new("ATK F1 V3 ULTIMATE+", mouse, radio, "373B:1278", true, 27, "8K"),
            new("ATK F1 V3 ULTIMATE+", mouse, usb, "373B:12A7", true, 27),
            new("LAMZU Maya X", mouse, usb, "373E:001C", true),
            new("LAMZU Maya X", mouse, radio, "373E:001D", Note: "1K"),
            new("LAMZU Maya X", mouse, radio, "373E:001E", true, Note: "8K"),
            new("Logitech PRO X Superlight 2", mouse, radio, Verified: true, Note: "LIGHTSPEED"),
            new("Razer Cobra Pro", mouse, radio, Verified: true, Note: "Mouse Dock Pro"),
            new("Razer Basilisk V3 Pro", mouse, radio, Verified: true),
            new("Apple AirPods Pro 2", audio, bt, Verified: true),
            new("AULA AU75", keys, radio, "3554:FA09", true),
            new("AULA F75", keys, radio, "3554:FA09"),
            new("AULA F87", keys, radio, "3554:FA09"),
            new("HyperX Cloud III Wireless", audio, radio, "03F0:05B7", true),
            new("HyperX Cloud III Wireless", audio, radio, "03F0:0C9D", true),
            new("HyperX Cloud III S Wireless", audio, radio, "03F0:06BE"),
            new("HyperX Cloud III S Wireless", audio, radio, "03F0:02CC"),
            new("Dark Project HS5", audio, radio, "10D6:B011", Issue: 75),
            new("MCHOSE S9 PRO", audio, radio, "291D:385D", Issue: 68),
            new("MCHOSE V9 PRO", audio, radio, "291D:385D"),
            new("MCHOSE V9 Turbo+", audio, radio, "3837:600A"),
            new("FIFINE HT6", audio, radio, "3142:00C3", Issue: 109),
            new("MCHOSE K7 V2 Ultra+", mouse, radio, "3837:1018", Issue: 94),
            new("MCHOSE G75 V2", keys, radio, "3837:3033", Issue: 89),
            new("Razer BlackShark V3 X", audio, radio, "1532:057D", Issue: 106),
            new("Razer BlackShark V3 X", audio, usb, "1532:057C", Issue: 106),
            new("MCHOSE K7 Ultra", mouse, radio, "3837:4150"),
            new("Logitech G435", audio, radio, "046D:0ADF", Note: "voltage"),
            new("Logitech G435", audio, radio, "046D:0ACB", Note: "manual"),
            new("Graphite 2 Wireless", audio, radio, "10D6:4801"),
            new("IO Nova SE", mouse, radio, "1D57:FA60", Issue: 65),
            new("IO Nova SE V2", mouse, radio, "1D57:FA60", Issue: 65),
            new("IO Nova SE", mouse, usb, "1D57:2015"),
            new("IO Nova SE V2", mouse, usb, "1D57:2015"),
            new("Attack Shark X98 Pro", keys, radio, "3151:4011", Issue: 78),
            new("Zornher ZH870", keys, radio, "05AC:024F", true),
            new("CIDOO QK75", keys, radio, "36B0:3002", Note: "VIA"),
            new("Logitech G735", audio, radio, "046D:0AD8"),
            new("Logitech G325 LIGHTSPEED", audio, radio, "046D:0B21"),
            new("Sony PULSE Explore", audio, radio, "054C:0ECC", Note: "PlayStation Link"),
            new("Xbox", pad, radio, Verified: true),
            new("Xbox", pad, usb, Verified: true),
            new("Xbox", pad, bt, Verified: true),
            new("DualShock 4", pad, radio, "054C:0BA0")
        };
        foreach (var (model, pid, verified) in new[]
        {
            ("DualSense", "0CE6", true), ("DualSense Edge", "0DF2", true),
            ("DualShock 4", "05C4", false), ("DualShock 4", "09CC", false)
        })
        {
            rows.Add(new(model, pad, usb, "054C:" + pid, verified));
            rows.Add(new(model, pad, bt, "054C:" + pid, verified));
        }
        foreach (string pid in new[] { "054E", "0550", "0552" })
            rows.Add(new("Razer Barracuda X", audio, radio, "1532:" + pid));

        foreach (var (id, profile) in Profile.Catalog)
        {
            // A protocol family alone is not a retail model or a confirmed reading.
            if (profile.Protocol is Family.Rongyuan or Family.SonixInfo or Family.ViaDongle ||
                profile.Name is "SONiX" or "Incott" or "CompX" or "Keychron" or "MCHOSE" or "LAMZU" or "DriverCore" or "Corsair" or "WLMOUSE")
                continue;
            var kind = profile.Protocol == Family.Keychron && (profile.Name.Contains("BM25") || profile.Name.Contains("G6 HE"))
                ? keys : FamilyProvider.Kind(profile.Protocol);
            int? confirmation = id == 0x373E_0047 ? 110 : null;
            rows.Add(new(profile.Name, kind, profile.Cable ? usb : radio, $"{id >> 16:X4}:{id & 0xFFFF:X4}",
                Verified: confirmation.HasValue, Issue: confirmation));
        }
        return rows.OrderBy(r => r.Model, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Link)
            .ThenBy(r => r.UsbId).ToArray();
    }
}
