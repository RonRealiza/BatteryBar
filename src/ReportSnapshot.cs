using System;

namespace BatteryBar;

// Editing the description must not trigger another HID or Bluetooth scan.
internal sealed record ReportSnapshot(string Header, string Details)
{
    // Keep every selected interface and the user's comment. Drop oldest log lines first.
    internal string? Fit(string comment, Func<string, bool> fits)
    {
        string full = WithComment(comment);
        if (fits(full)) return full;
        int log = Details.IndexOf("\nLog (recent):", StringComparison.Ordinal);
        if (log < 0) return null;
        int start = Details.IndexOf('\n', log + 1);
        if (start < 0) return null;
        string prefix = full[..(full.Length - Details.Length)];
        string heading = prefix + Details[..(start + 1)];
        while ((start = Details.IndexOf('\n', start + 1)) >= 0 && start + 1 < Details.Length)
        {
            string shorter = heading + Details[(start + 1)..];
            if (fits(shorter)) return shorter;
        }
        string core = prefix + Details[..log];
        return fits(core) ? core : null;
    }

    internal string WithComment(string comment) => string.IsNullOrWhiteSpace(comment)
        ? Header + Details
        : Header + "Comment: " + comment.Trim() + Environment.NewLine + Environment.NewLine + Details;
}
