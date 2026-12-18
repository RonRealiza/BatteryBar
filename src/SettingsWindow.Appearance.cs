using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BatteryBar;

internal partial class SettingsWindow
{
    private static readonly string[] Families = ["Segoe UI", "Arial", "Calibri", "Consolas", "Tahoma", "Verdana"];
    private static readonly OverlayStyle[] Styles =
    [
        new(SeparatorStyle.Gap, ChargeDisplay.Percent, 1, 1, null, 1, null, "Segoe UI", 1, false, false),
        new(SeparatorStyle.Gap, ChargeDisplay.Percent, .85f, .9f, 8, 1, null, "Segoe UI", 1, false, true),
        new(SeparatorStyle.Line, ChargeDisplay.Ring, 1.15f, 1, 16, 1, null, "Segoe UI", 1, true, false),
        new(SeparatorStyle.Line, ChargeDisplay.Percent, 1.25f, 1.35f, 22, 2, null, "Segoe UI", 2, false, false)
    ];

    private void LoadAppearance()
    {
        var style = _host.Settings.Appearance();
        FontBox.ItemsSource = Families;
        FontBox.SelectedIndex = Math.Max(0, Array.IndexOf(Families, style.FontName));
        WeightBox.SelectedIndex = Math.Clamp(style.Weight, 0, 2);
        ChargeCombo.SelectedIndex = Math.Clamp((int)style.Charge, 0, 3);
        SeparatorCombo.SelectedIndex = Math.Clamp((int)style.Separator, 0, 1);
        ScaleSlider.Value = Math.Round(style.Scale * 100);
        TextScaleSlider.Value = Math.Round(style.TextScale * 100);
        LineSlider.Value = style.LineWidth;
        GapSlider.Value = style.Gap ?? 20;
        ColorLevels.IsChecked = style.LevelColors;
        NoSign.IsChecked = style.HidePercent;
        RefreshAppearance();
    }

    private void RefreshAppearance()
    {
        var style = _host.Settings.Appearance();
        bool loading = _loading;
        _loading = true;
        try
        {
            PresetBox.SelectedIndex = Array.IndexOf(Styles, style) + 1;
            LineOptions.Visibility = style.Separator == SeparatorStyle.Line ? Visibility.Visible : Visibility.Collapsed;
            NoSign.IsEnabled = style.Charge is ChargeDisplay.Percent or ChargeDisplay.Both;
            ResetLineButton.IsEnabled = style.LineColor.HasValue;
            LineSwatch.Background = style.LineColor is int n ?
                new SolidColorBrush(Color.FromRgb((byte)(n>>16), (byte)(n>>8), (byte)n)) : Foreground;
            ((ComboBoxItem)WeightBox.Items[1]).IsEnabled = FontBox.SelectedIndex == 0;
            bool light = TaskbarLocator.IsLightTheme();
            PreviewSurface.Background = new SolidColorBrush(light ? Color.FromRgb(242,244,249) : Color.FromRgb(32,34,40));
            using var bmp = OverlayWindow.Preview(style, light, 192);
            var data = bmp.LockBits(new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                StyleImage.Source = BitmapSource.Create(bmp.Width,bmp.Height,192,192,PixelFormats.Pbgra32,
                    null,data.Scan0,data.Stride*bmp.Height,data.Stride);
            }
            finally { bmp.UnlockBits(data); }
        }
        finally { _loading = loading; }
    }

    private void AppearanceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || sender is not ComboBox box || box.SelectedIndex < 0) return;
        var settings = _host.Settings;
        if (box == PresetBox)
        {
            if (box.SelectedIndex == 0) return;
            var preset = Styles[box.SelectedIndex-1];
            settings.IconScale = (int)Math.Round(preset.Scale*100);
            settings.TextScale = (int)Math.Round(preset.TextScale*100);
            settings.DeviceGap = preset.Gap;
            settings.LineColor = preset.LineColor;
            settings.LineWidth = preset.LineWidth;
            settings.LabelFont = preset.FontName;
            settings.LabelWeight = preset.Weight;
            settings.Charge = preset.Charge;
            settings.Separator = preset.Separator;
            settings.LevelColors = preset.LevelColors;
            settings.HidePercent = preset.HidePercent;
            _loading = true;
            LoadAppearance();
            _loading = false;
        }
        else
        {
            if (box == FontBox && box.SelectedIndex != 0 && WeightBox.SelectedIndex == 1)
            {
                _loading = true;
                WeightBox.SelectedIndex = 0;
                _loading = false;
            }
            settings.LabelFont = Families[FontBox.SelectedIndex];
            settings.LabelWeight = WeightBox.SelectedIndex;
            settings.Charge = (ChargeDisplay)ChargeCombo.SelectedIndex;
            settings.Separator = (SeparatorStyle)SeparatorCombo.SelectedIndex;
            RefreshAppearance();
        }
        _host.ApplySettings();
    }

    private void AppearanceSlide(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        var settings = _host.Settings;
        settings.IconScale = (int)ScaleSlider.Value;
        settings.TextScale = (int)TextScaleSlider.Value;
        if (sender == GapSlider) settings.DeviceGap = (int)GapSlider.Value;
        settings.LineWidth = (int)LineSlider.Value;
        RefreshAppearance();
        _host.Preview();
        _saveOffset.Stop();
        _saveOffset.Start();
    }

    private void AppearanceClick(object sender, RoutedEventArgs e)
    {
        _host.Settings.HidePercent = NoSign.IsChecked == true;
        _host.Settings.LevelColors = ColorLevels.IsChecked == true;
        RefreshAppearance();
        _host.ApplySettings();
    }

    private void PickLine(object sender, RoutedEventArgs e)
    {
        using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true,
            Color = System.Drawing.Color.FromArgb((_host.Settings.LineColor ?? 0x808080) | unchecked((int)0xff000000)) };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        _host.Settings.LineColor = picker.Color.ToArgb() & 0xFFFFFF;
        RefreshAppearance();
        _host.ApplySettings();
    }

    private void ResetLine(object sender, RoutedEventArgs e)
    {
        _host.Settings.LineColor = null;
        RefreshAppearance();
        _host.ApplySettings();
    }
}
