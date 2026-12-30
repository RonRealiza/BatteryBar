using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using HidSharp;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace BatteryBar;

/// <summary>
/// Отчёт о неподдерживаемом устройстве для заявки на GitHub. Без серийных номеров и внутренних
/// идентификаторов Windows; имена владельцев из названий Bluetooth-устройств («Vladimir’s AirPods») убираются.
/// </summary>
internal static class DeviceReport
{
    public const string RepoUrl = "https://github.com/RonRealiza/BatteryBar";

    /// <summary>Подключённые HID-устройства (по одному на VID/PID) и сопряжённые Bluetooth-устройства.</summary>
    public static List<ReportCandidate> Candidates()
    {
        var list = new List<ReportCandidate>();
        foreach (var group in DeviceList.Local.GetHidDevices().GroupBy(d => (d.VendorID, d.ProductID)))
        {
            string name = group.Select(d => Safe(d.GetProductName)).FirstOrDefault(n => n.Length > 0) ?? "";
            if (name.Length == 0) name = L.ReportUnnamed;
            list.Add(new ReportCandidate($"{name}  ({group.Key.VendorID:X4}:{group.Key.ProductID:X4})",
                group.Key.VendorID, group.Key.ProductID, null, true));
        }

        foreach (var (name, connected) in BluetoothDevices())
            list.Add(new ReportCandidate($"{name}  (Bluetooth{(connected ? ", " + L.ReportConnected : "")})", null, null, name, connected));

        return list.OrderBy(c => c.BluetoothName != null).ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static ReportSnapshot Capture(IReadOnlyList<ReportCandidate> selected, IReadOnlyList<DeviceBattery> shown)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"BatteryBar {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}, {WindowsVersion()}");
        sb.AppendLine();

        if (selected.Count == 0)
            sb.AppendLine("No device selected.");
        foreach (var device in selected)
        {
            if (device.BluetoothName == null) sb.AppendLine($"Device: {device.Title}");
            else sb.AppendLine($"Device: Bluetooth ({(device.Connected ? "connected" : "disconnected")})");
            if (device.VendorId == 0x1D57 && device.ProductId is 0xFA60 or 0xFA61 or 0x2015)
                sb.AppendLine($"  Passive receiver: {Providers.AttackSharkProvider.LastBattery(device.ProductId.Value)}");
            if (device.VendorId == 0x320F && device.ProductId is 0x5088 or 0x5055)
                sb.AppendLine($"  Telink: {Providers.TelinkProvider.LastCheck}");
            if (device.VendorId == 0x046D && device.ProductId is int logi &&
                Providers.LogitechProvider.Diagnostic(logi) is { } reading)
                sb.AppendLine($"  Last Logitech reading: {reading}");
            if (device.VendorId == 0x10D6 && device.ProductId == 0x4801 &&
                device.Title.StartsWith("Graphite 2 Wireless", StringComparison.OrdinalIgnoreCase))
                sb.AppendLine($"  Passive Graphite: {Providers.GraphiteProvider.LastCheck}");
            if (device.VendorId == 0x25A7 && device.ProductId == 0xFA70)
                sb.AppendLine($"  CompX keyboard: {KeyboardFeature()}");
            if (device.VendorId == 0x3554 && device.ProductId == 0xFA09)
                sb.AppendLine($"  AULA: {Providers.AulaProvider.LastCheck}");
            if ((device.VendorId, device.ProductId) == (0x3837, 0x3033))
                sb.AppendLine($"  G75: {Providers.G75Provider.LastCheck}");
            if ((device.VendorId, device.ProductId) == (0x249A, 0x5C2F))
            {
                try
                {
                    bool match = DeviceList.Local.GetHidDevices(0x249A, 0x5C2F).Any(d =>
                        d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase) &&
                        d.GetMaxInputReportLength() == 33 && d.GetMaxOutputReportLength() == 33 &&
                        Providers.ReceiverProvider.HasUsage(d, 0x00010000));
                    sb.AppendLine("  " + Providers.ReceiverProfiles.AiroxDiagnostic(match));
                }
                catch (Exception ex) { sb.AppendLine($"  XCTECH: descriptor unavailable ({ex.GetType().Name})"); }
            }
            if ((device.VendorId, device.ProductId) is (0x3142, 0x00C3) or (0x3837, 0x1018) or
                (0x1532, 0x057C or 0x057D or 0x054E or 0x0550) or (0x10D6, 0xB011) or (0x291D, 0x385D) or (0x32C2, 0x0064))
                sb.AppendLine($"  Receiver query: {Providers.ReceiverProvider.LastCheck(device.VendorId.Value, device.ProductId.Value) ?? "no matching query this session"}");
            if (device.VendorId == 0x3151 && device.ProductId == 0x4015)
                sb.AppendLine("  ROYUAN USB keyboard: wired battery command unknown. Select 3151:4011 for radio diagnostics.");
            if (device.VendorId == 0x040B && device.ProductId == 0x0897)
                sb.AppendLine("  XiiSound USB audio: no verified battery command. If available, check the Windows Bluetooth reading.");
            if (ReceiverReadings.JieliG435(device.VendorId, device.ProductId, device.Title))
            {
                bool reported = shown.Any(d => d.Id.StartsWith("bt:", StringComparison.Ordinal) &&
                    !d.Offline && !d.Stale && d.Percent != null &&
                    (d.OriginalName ?? d.Name).Contains("G435", StringComparison.OrdinalIgnoreCase));
                sb.AppendLine($"  Jieli USB battery protocol unknown. Bluetooth G435 reading: {(reported ? "available" : "not observed")}");
            }
            foreach (var sample in ReceiverReadings.For(device.VendorId ?? 0, device.ProductId ?? 0))
                sb.AppendLine($"  CompX {device.ProductId:X4} {sample}");
            if (device.VendorId is { } vid && device.ProductId is { } pid)
                foreach (var d in DeviceList.Local.GetHidDevices(vid, pid))
                    sb.AppendLine($"  {Interface(d.DevicePath)}  usage={Usage(d)}  in={Len(d.GetMaxInputReportLength)} out={Len(d.GetMaxOutputReportLength)} feature={Len(d.GetMaxFeatureReportLength)}  '{Safe(d.GetProductName)}' / '{Safe(d.GetManufacturer)}'");
            sb.AppendLine();
        }

        string header = sb.ToString();
        sb.Clear();

        sb.AppendLine("BatteryBar shows: " + (shown.Count == 0 ? "nothing" : string.Join(", ",
            shown.Select(d => $"{d.Kind} {d.Percent?.ToString() ?? "?"}%"))));

        sb.AppendLine();
        sb.AppendLine("Other HID devices:");
        foreach (var group in DeviceList.Local.GetHidDevices().GroupBy(d => (d.VendorID, d.ProductID)).OrderBy(g => g.Key))
        {
            if (selected.Any(c => c.VendorId == group.Key.VendorID && c.ProductId == group.Key.ProductID)) continue;
            string name = group.Select(d => Safe(d.GetProductName)).FirstOrDefault(n => n.Length > 0) ?? "";
            sb.AppendLine($"  {group.Key.VendorID:X4}:{group.Key.ProductID:X4}  {name}  [{string.Join(" ", group.Select(d => Interface(d.DevicePath)).Distinct())}]");
        }

        var log = LogTail();
        if (log.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Log (recent):");
            foreach (var line in log) sb.AppendLine("  " + line);
        }
        return new ReportSnapshot(header, sb.ToString());
    }

    /// <summary>Ссылка на новую заявку с заполненными полями шаблона new-device.yml.</summary>
    public static string IssueUrl(string title, string model, string report)
    {
        static string E(string s) => Uri.EscapeDataString(s);
        // Формы заявок на GitHub одноязычные — открываем шаблон на языке интерфейса.
        string template = L.En ? "new-device-en.yml" : "new-device.yml";
        return $"{RepoUrl}/issues/new?template={template}&labels=device-request" +
               $"&title={E(title)}&model={E(model)}" +
               (string.IsNullOrWhiteSpace(report) ? "" : $"&report={E(report)}");
    }

    private static readonly BoundedPoll<List<(string, bool)>> Discovery = new(TimeSpan.FromSeconds(3));

    private static List<(string Name, bool Connected)> BluetoothDevices()
    {
        try { return Discovery.Run(DiscoverAsync); }
        catch (Exception ex) { Log.Error("report bluetooth", ex); return []; }
    }

    private static async Task<List<(string, bool)>> DiscoverAsync(CancellationToken token)
    {
        var result = new List<(string, bool)>();
        foreach (string selector in new[]
                 {
                     BluetoothDevice.GetDeviceSelectorFromPairingState(true),
                     BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
                 })
        {
            token.ThrowIfCancellationRequested();
            var endpoints = await DeviceInformation.FindAllAsync(selector, new[] { "System.Devices.Aep.IsConnected" },
                    DeviceInformationKind.AssociationEndpoint)
                .AsTask(token).ConfigureAwait(false);
            foreach (var e in endpoints)
            {
                bool connected = e.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var c) && c is true;
                result.Add((e.Name, connected));
            }
        }
        return result.GroupBy(r => r.Item1).Select(g => (g.Key, g.Any(x => x.Item2))).ToList();
    }

    /// <summary>Из пути устройства оставляем только интерфейс и коллекцию (mi_02&amp;col01) — без серийников.</summary>
    private static string Interface(string path)
    {
        var mi = Regex.Match(path, @"mi_[0-9a-f]{2}", RegexOptions.IgnoreCase);
        var col = Regex.Match(path, @"col[0-9a-f]{2}", RegexOptions.IgnoreCase);
        string s = string.Join("&", new[] { mi.Success ? mi.Value : "", col.Success ? col.Value : "" }.Where(x => x.Length > 0));
        return s.Length > 0 ? s.ToLowerInvariant() : "—";
    }

    private static string Usage(HidDevice d)
    {
        try
        {
            var descriptor = d.GetReportDescriptor();
            uint u = descriptor.DeviceItems.SelectMany(i => i.Usages.GetAllValues()).FirstOrDefault();
            string usage = $"{u >> 16:X4}:{u & 0xFFFF:X4}";
            if (u >> 16 < 0xFF00) return usage;
            // Only descriptor metadata, never input data, HID paths or serial numbers.
            static string Ids(IEnumerable<HidSharp.Reports.Report> reports) =>
                string.Join(",", reports.Select(r => r.ReportID).Distinct().OrderBy(id => id).Take(8)
                    .Select(id => id.ToString("X2")));
            return $"{usage} ids(in/out/feature)={Ids(descriptor.InputReports)}/{Ids(descriptor.OutputReports)}/{Ids(descriptor.FeatureReports)}";
        }
        catch
        {
            return "?";
        }
    }

    private static List<string> LogTail()
    {
        try
        {
            if (!File.Exists(Log.FilePath)) return new List<string>();
            return File.ReadLines(Log.FilePath)
                .Where(ReportPrivacy.Technical)
                .TakeLast(25)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static string WindowsVersion()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string build = key?.GetValue("CurrentBuild") as string ?? Environment.OSVersion.Version.Build.ToString();
            string display = key?.GetValue("DisplayVersion") as string ?? "";
            string product = int.TryParse(build, out int b) && b >= 22000 ? "Windows 11" : "Windows 10";
            return $"{product} {display} (build {build})".Replace("  ", " ");
        }
        catch
        {
            return Environment.OSVersion.VersionString;
        }
    }

    // #67: only when the user selects this receiver for a report. Never read
    // keyboard input, dump the payload or interpret unknown bytes as a level.
    private static string KeyboardFeature()
    {
        try
        {
            foreach (var d in DeviceList.Local.GetHidDevices(0x25A7, 0xFA70))
            {
                if (d.GetMaxFeatureReportLength() != 8 || d.GetMaxInputReportLength() != 0 ||
                    d.GetMaxOutputReportLength() != 0 || !Providers.ReceiverProvider.HasUsage(d, 0xFF020002) ||
                    !d.GetReportDescriptor().FeatureReports.Any(r => r.ReportID == 6) ||
                    !string.Equals(d.GetManufacturer()?.Trim(), "Compx", StringComparison.OrdinalIgnoreCase)) continue;
                if (!d.TryOpen(out var s)) return "feature 06 unavailable";
                using (s)
                {
                    var data = new byte[8];
                    data[0] = 6;
                    s.GetFeature(data);
                    if (data[0] != 6) return "unexpected feature ID";
                    return data.Skip(1).All(b => b == 0) ? "feature 06 empty" : "feature 06 contains data, layout unknown";
                }
            }
        }
        catch (Exception) { return "feature 06 read failed"; }
        return "no matching feature 06";
    }

    private static string Safe(Func<string> f)
    {
        try { return ReportPrivacy.Product(f() ?? ""); }
        catch { return ""; }
    }

    private static string Len(Func<int> f)
    {
        try { return f().ToString(); }
        catch { return "?"; }
    }
}
