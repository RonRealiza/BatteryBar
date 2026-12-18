using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace BatteryBar;

internal partial class DeviceOptionsWindow : Window
{
    private readonly List<string> _ids;
    private int? _rgb;
    private DeviceOptions _saved;
    private bool _applied;
    internal event Action<DeviceOptions>? Applied;

    internal DeviceOptionsWindow(Settings settings, string id)
    {
#pragma warning disable WPF0001
        ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * .92;
        var old = _saved = settings.For(id);
        LocationBox.ItemsSource = new[] { L.Inherit, L.WhereTaskbar, L.WhereTray, L.WhereBoth };
        LocationBox.SelectedIndex = Math.Clamp((int)old.Placement, 0, 3);
        FormatBox.ItemsSource = new[] { L.Inherit, L.OnlyIcon, L.ChargePercent, L.IconPercent };
        FormatBox.SelectedIndex = Math.Clamp((int)old.Format, 0, 3);
        var screens = Screen.AllScreens.OrderBy(x => x.Bounds.X).ThenBy(x => x.Bounds.Y).ToList();
        _ids = screens.Select(x => x.DeviceName).ToList();
        var labels = screens.Select((x,i) => $"{L.Monitor} {i+1} · {x.Bounds.Width}×{x.Bounds.Height}").ToList();
        if (old.Monitor != null && !_ids.Contains(old.Monitor))
        {
            _ids.Add(old.Monitor);
            labels.Add(old.Monitor + " · " + L.Offline);
        }
        MonitorBox.ItemsSource = labels.Prepend(L.Inherit).ToArray();
        MonitorBox.SelectedIndex = _ids.IndexOf(old.Monitor ?? "") + 1;
        void UpdateMonitor() => MonitorBox.IsEnabled = (Placement)LocationBox.SelectedIndex switch
        {
            Placement.Default => settings.ShowOnTaskbar,
            Placement.Tray => false,
            _ => true
        };
        LocationBox.SelectionChanged += (_, _) => UpdateMonitor();
        UpdateMonitor();

        _rgb = old.ColorRgb;
        PreviewColor();
        HideDevice.IsChecked = old.Hidden;
        KeepOffline.IsChecked = old.KeepOffline;
        HideSleeping.IsChecked = old.HideSleeping;
        Mute.IsChecked = old.Muted;
        Full.IsChecked = old.NotifyFull;
        AlertsOff.Visibility = settings.AlertsEnabled ? Visibility.Collapsed : Visibility.Visible;

        Low.Value = Math.Clamp(old.Low, 2, 99);
        Critical.Value = Math.Clamp(old.Critical, 1, (int)Low.Value - 1);
        Low.ValueChanged += (_, _) =>
        {
            if (Critical.Value >= Low.Value) Critical.Value = Low.Value - 1;
        };
        Critical.ValueChanged += (_, _) =>
        {
            if (Low.Value <= Critical.Value) Low.Value = Critical.Value + 1;
        };
        foreach (var check in new[] { HideDevice, KeepOffline, HideSleeping, Mute, Full })
            check.Click += (_, _) => UpdateButtons();
        foreach (var box in new[] { LocationBox, MonitorBox, FormatBox })
            box.SelectionChanged += (_, _) => UpdateButtons();
        Low.ValueChanged += (_, _) => UpdateButtons();
        Critical.ValueChanged += (_, _) => UpdateButtons();
        UpdateButtons();
    }

    private void PreviewColor()
    {
        if (_rgb is int n)
            Swatch.Background = new SolidColorBrush(Color.FromRgb((byte)(n >> 16), (byte)(n >> 8), (byte)n));
        else Swatch.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "TextFillColorPrimaryBrush");
        ResetColor.IsEnabled = _rgb.HasValue;
    }

    private void Pick_Click(object sender, RoutedEventArgs e)
    {
        using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true,
            Color = System.Drawing.Color.FromArgb((_rgb ?? 0x0078D4) | unchecked((int)0xff000000)) };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        _rgb = picker.Color.ToArgb() & 0xFFFFFF;
        PreviewColor();
        UpdateButtons();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _rgb = null;
        PreviewColor();
        UpdateButtons();
    }

    private DeviceOptions ReadOptions() => _saved with
    {
        Hidden = HideDevice.IsChecked == true, HideSleeping = HideSleeping.IsChecked == true,
        Muted = Mute.IsChecked == true, NotifyFull = Full.IsChecked == true,
        Low = (int)Low.Value, Critical = (int)Critical.Value,
        Placement = (Placement)LocationBox.SelectedIndex, Format = (DeviceFormat)FormatBox.SelectedIndex,
        Monitor = MonitorBox.SelectedIndex > 0 ? _ids[MonitorBox.SelectedIndex - 1] : null,
        ColorRgb = _rgb, KeepOffline = KeepOffline.IsChecked == true
    };

    private void UpdateButtons()
    {
        bool changed = ReadOptions() != _saved;
        SaveButton.IsEnabled = changed;
        SaveButton.Content = !changed && _applied ? L.OptionsApplied : L.SaveOptions;
        CloseButton.Content = changed ? L.CancelOptions : L.CloseOptions;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var options = ReadOptions();
        Applied?.Invoke(options);
        _saved = options;
        _applied = true;
        UpdateButtons();
    }
}
