using System;

namespace BatteryBar;

// Editing the description must not trigger another HID or Bluetooth scan.
internal sealed record ReportSnapshot(string Header, string Details)
{
    internal string WithComment(string comment) => string.IsNullOrWhiteSpace(comment)
        ? Header + Details
        : Header + "Comment: " + comment.Trim() + Environment.NewLine + Environment.NewLine + Details;
}
