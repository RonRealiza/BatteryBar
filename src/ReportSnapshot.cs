using System;
using System.Linq;
using System.Collections.Generic;

namespace BatteryBar;

internal static class ReportPrivacy
{
    internal static string Product(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value.Replace('\r', ' ').Replace('\n', ' '),
            @"(?i)^.+?[’'\x60]s\s+|\s+пользователя\s+.*$", "").Trim();

    // Only fixed-format technical events. Older logs can contain arbitrary aliases,
    // paths, Windows account names and localized exception messages.
    internal static bool Technical(string line) =>
        System.Text.RegularExpressions.Regex.IsMatch(line,
            @"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} (?:[a-z0-9_-]+: (?:slow poll \d+ ms|poll timed out)|receiver [A-F0-9]{4}:[A-F0-9]{4}: no valid battery reply)\z");
}

// Editing the description must not trigger another HID or Bluetooth scan.
internal sealed record ReportSnapshot(string Header, string Details)
{
    // Prefer full diagnostics, then trim the log, unrelated hardware and repeated HID strings.
    internal string? Fit(string comment, Func<string, bool> fits)
    {
        string full = WithComment(comment);
        if (fits(full)) return full;
        string prefix = full[..(full.Length - Details.Length)];
        int log = Details.IndexOf("\nLog (recent):", StringComparison.Ordinal);
        if (log >= 0)
        {
            int start = Details.IndexOf('\n', log + 1);
            if (start >= 0)
            {
                string heading = prefix + Details[..(start + 1)];
                while ((start = Details.IndexOf('\n', start + 1)) >= 0 && start + 1 < Details.Length)
                {
                    string shorter = heading + Details[(start + 1)..];
                    if (fits(shorter)) return shorter;
                }
            }
            string core = prefix + Details[..log];
            if (fits(core)) return core;
        }
        string shown = Details.Split('\n', 2)[0].TrimEnd();
        if (fits(prefix + shown)) return prefix + shown;
        string compact = string.Join("\n", Header.Split('\n').Select(line =>
        {
            if (!line.StartsWith("  ", StringComparison.Ordinal)) return line.TrimEnd();
            int name = line.IndexOf("  '", StringComparison.Ordinal);
            return (name < 0 ? line : line[..name]).TrimEnd()
                .Replace("  usage=", " ").Replace(" ids(in/out/feature)=", " ids=")
                .Replace("  in=", " in=").Replace(" feature=", " feat=");
        }));
        string reduced = compact + prefix[Header.Length..] + shown;
        if (fits(reduced)) return reduced;
        // Keep the version, every device and the complete comment even for very large selections.
        var lines = Header.Split('\n');
        var devices = lines.Where(line => line.StartsWith("Device: ", StringComparison.Ordinal)).ToArray();
        if (devices.Length == 0) return null;
        string summary = lines[0].TrimEnd() + "\n" + string.Join("\n", devices.Select(s => s.TrimEnd())) +
            "\n[Summary: HID interfaces and log omitted]\n" + prefix[Header.Length..] + shown;
        return fits(summary) ? summary : null;
    }

    internal string WithComment(string comment) => string.IsNullOrWhiteSpace(comment)
        ? Header + Details
        : Header + "Comment: " + comment.Trim() + Environment.NewLine + Environment.NewLine + Details;
}

// Keep a few confirmed samples from this run only. No HID paths, device names or extra polls.
internal static class ReceiverReadings
{
    private static readonly Dictionary<int, Queue<string>> Samples = new();

    internal static bool JieliG435(int? vendor, int? product, string name) =>
        vendor == 0x4C4A && product == 0x4155 &&
        name.Split("  (")[0].Trim().Equals("G435 Wireless Gaming Headset", StringComparison.OrdinalIgnoreCase);

    private static bool Supported(int vendor, int product) =>
        (vendor == 0x3554 && product is 0xF52D or 0xF52E) ||
        (vendor == 0x35BB && product == 0xD3FB) ||
        (vendor == 0x373B && product is 0x1278 or 0x12A7 or 0x12A8 or 0x12A9);

    internal static void Record(int vendor, int product, ReadOnlySpan<byte> reply, DateTime utc)
    {
        if (!Supported(vendor, product) || reply.Length != 17) return;
        string fields = $"{reply[6]}% state={reply[7]} extra={reply[8]:X2}{reply[9]:X2}";
        lock (Samples)
        {
            if (!Samples.TryGetValue(product, out var history)) Samples[product] = history = new();
            if (history.Count >= 3) history.Dequeue();
            history.Enqueue($"{utc:HH:mm:ss} UTC {fields}");
        }
    }

    internal static string[] For(int vendor, int product)
    {
        lock (Samples)
            return Supported(vendor, product) && Samples.TryGetValue(product, out var history)
                ? history.ToArray() : Array.Empty<string>();
    }
}
