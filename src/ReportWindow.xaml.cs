using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace BatteryBar;

/// <summary>
/// Окно «Устройство не определилось?»: сначала только выбор устройства, после выбора —
/// модель, подробности, предпросмотр отчёта и отправка.
/// </summary>
internal partial class ReportWindow : Window
{
    // Ссылки длиннее браузеры и GitHub обрезают — тогда отчёт идёт через буфер обмена.
    private const int MaxUrlLength = 7500;

    private readonly Func<IReadOnlyList<DeviceBattery>> _shown;

    public ReportWindow(Func<IReadOnlyList<DeviceBattery>> shown, ReportCandidate? initial = null)
    {
        _shown = shown;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Loaded += async (_, _) => await LoadAsync(initial);
    }

    private async Task LoadAsync(ReportCandidate? initial = null)
    {
        // Перечисление устройств и Bluetooth занимает до секунды — не держим окно.
        RescanButton.IsEnabled = false;
        List<ReportCandidate> candidates;
        try { candidates = await Task.Run(DeviceReport.Candidates); }
        catch (Exception ex) { ComboHint.Text = L.UpdateFailed(ex.Message); return; }
        finally { RescanButton.IsEnabled = true; }
        DeviceChecks.Children.Clear();
        foreach (var candidate in candidates)
        {
            var check = new CheckBox { Content = candidate.Title, Tag = candidate, Margin = new Thickness(0, 2, 0, 2) };
            check.Checked += DeviceCheck_Changed;
            check.Unchecked += DeviceCheck_Changed;
            DeviceChecks.Children.Add(check);
        }
        ComboHint.Text = L.ReportPick;
        if (initial != null)
        {
            var match = DeviceChecks.Children.OfType<CheckBox>().FirstOrDefault(c => Equals(c.Tag, initial));
            if (match != null) match.IsChecked = true;
        }
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        ++_revision;
        _snapshot = null;
        DetailsPanel.Visibility = Visibility.Collapsed;
        ComboHint.Visibility = Visibility.Visible;
        ComboHint.Text = L.ReportSearching;
        DeviceChecks.IsEnabled = false;
        try { await LoadAsync(); }
        finally { DeviceChecks.IsEnabled = true; }
    }

    private void Similar_Click(object sender, RoutedEventArgs e)
    {
        var device = Selected().FirstOrDefault();
        if (device == null) return;
        string term = ModelBox.Text.Split(',', 2)[0].Trim();
        if (term.Length == 0) term = device.Title.Split("  (")[0];
        string query = "is:issue " + term[..Math.Min(term.Length, 100)];
        string url = DeviceReport.RepoUrl + "/issues?q=" + Uri.EscapeDataString(query);
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = L.UpdateFailed(ex.Message); }
    }

    private List<ReportCandidate> Selected() =>
        DeviceChecks.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (ReportCandidate)c.Tag).ToList();

    // Модель подставляем из названий отмеченных устройств, пока пользователь не исправил её сам.
    private string _autoModel = "";
    private ReportSnapshot? _snapshot;
    private int _revision;
    private bool _opening;

    private async void DeviceCheck_Changed(object sender, RoutedEventArgs e)
    {
        int revision = ++_revision;
        _snapshot = null;
        StatusText.Text = "";
        var selected = Selected();
        JieliHint.Visibility = selected.Any(c => ReceiverReadings.JieliG435(c.VendorId, c.ProductId, c.Title))
            ? Visibility.Visible : Visibility.Collapsed;
        if (selected.Count > 0)
        {
            ComboHint.Visibility = Visibility.Collapsed;
            DetailsPanel.Visibility = Visibility.Visible;
        }
        else
        {
            ComboHint.Visibility = Visibility.Visible;
            DetailsPanel.Visibility = Visibility.Collapsed;
        }
        string auto = string.Join(", ", selected.Where(c => c.BluetoothName == null).Select(c => c.Title.Split("  (")[0]).Distinct());
        if (ModelBox.Text == _autoModel) ModelBox.Text = auto;
        _autoModel = auto;
        UpdatePreview();
        if (selected.Count == 0) return;
        await Task.Delay(180);
        if (revision != _revision || !IsVisible) return;
        try
        {
            var shown = _shown();
            var snapshot = await Task.Run(() => DeviceReport.Capture(selected, shown));
            if (revision != _revision || !IsVisible) return;
            _snapshot = snapshot;
            UpdatePreview();
        }
        catch (Exception ex)
        {
            Log.Error("report preview", ex);
            if (revision == _revision) StatusText.Text = L.UpdateFailed(ex.Message);
        }
    }

    private void Input_Changed(object sender, RoutedEventArgs e)
    {
        if (DetailsPanel.Visibility == Visibility.Visible)
            UpdatePreview();
    }

    private void UpdatePreview()
    {
        PreviewBox.Text = _snapshot?.WithComment(CommentBox.Text) ?? "";
        CopyButton.IsEnabled = _snapshot != null;
        SendButton.IsEnabled = !_opening && _snapshot != null && ModelBox.Text.Trim().Length > 0;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_snapshot == null) return;
            Clipboard.SetText(_snapshot.WithComment(CommentBox.Text));
            StatusText.Text = L.ReportCopied;
        }
        catch (System.Runtime.InteropServices.ExternalException ex) { StatusText.Text = L.UpdateFailed(ex.Message); }
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (_opening || _snapshot == null) return;
        _opening = true;
        SendButton.IsEnabled = false;
        try
        {
            OpenIssue();
            await Task.Delay(2000);
        }
        catch (Exception ex) { StatusText.Text = L.UpdateFailed(ex.Message); }
        finally
        {
            _opening = false;
            SendButton.IsEnabled = _snapshot != null && ModelBox.Text.Trim().Length > 0;
        }
    }

    private void OpenIssue()
    {
        string model = ModelBox.Text.Trim();
        string title = $"{L.ReportIssuePrefix} {model.Split(',', 2)[0]}";
        if (title.Length > 150) title = L.ReportIssuePrefix;
        string Link(string body) => DeviceReport.IssueUrl(title, model, body);
        string? report = _snapshot!.Fit(CommentBox.Text, body => Link(body).Length <= MaxUrlLength);
        string url = Link(report ?? "");
        if (url.Length > MaxUrlLength)
        {
            url = DeviceReport.IssueUrl(L.ReportIssuePrefix, "", "");
        }
        if (report == null)
        {
            Clipboard.SetText(_snapshot.WithComment(CommentBox.Text));
            StatusText.Text = L.ReportTooLong;
            if (MessageBox.Show(this, L.ReportTooLong, "BatteryBar", MessageBoxButton.OKCancel,
                MessageBoxImage.Information) != MessageBoxResult.OK) return;
        }
        else
        {
            bool shortened = report != _snapshot.WithComment(CommentBox.Text);
            StatusText.Text = shortened ? L.ReportShortened : L.ReportOpening;
            if (shortened) PreviewBox.Text = report;
        }
        Log.Write($"report: issue url {url.Length} chars");
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
