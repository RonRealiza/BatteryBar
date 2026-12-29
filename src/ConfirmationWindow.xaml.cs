using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace BatteryBar;

internal partial class ConfirmationWindow : Window
{
    private readonly Func<DeviceBattery?> _current;
    private readonly string _version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    public ConfirmationWindow(Func<DeviceBattery?> current)
    {
        _current = current;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        if (current() is { } device)
        {
            DeviceTitle.Text = $"{device.Name} · {device.Percent}%";
            Connection.SelectedIndex = device.Transport switch
            {
                "USB" => 0, "Bluetooth" or "BT" => 1, "2.4" => 2, _ => -1
            };
        }
        Loaded += (_, _) => Model.Focus();
    }

    private void Changed(object sender, RoutedEventArgs e)
    {
        if (Preview == null) return;
        var model = Model.Text.Trim();
        var link = (Connection.SelectedItem as ComboBoxItem)?.Content as string;
        Preview.Text = $"{L.ConfirmStatement}\n\n{L.ReportModel} — {model}\n{L.ConfirmDetails} — {link}\nBatteryBar {_version}";
        bool valid = DeviceSupport.HasModel(model);
        Feedback.Text = model.Length > 0 && !valid ? L.ExactModel : "";
        OpenDraft.IsEnabled = valid && link != null;
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!OpenDraft.IsEnabled) return;
        if (_current() is not { } device || !DeviceSupport.CanConfirm(device))
        {
            Feedback.Text = L.NoReading;
            return;
        }
        string title = $"[{L.ConfirmWorks}] {Model.Text.Trim()}";
        string url = $"{DeviceReport.RepoUrl}/issues/new?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(Preview.Text)}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            DialogResult = true;
        }
        catch (Exception ex) { Feedback.Text = L.UpdateFailed(ex.Message); }
    }
}
