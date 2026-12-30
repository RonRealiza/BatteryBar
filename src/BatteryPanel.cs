using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BatteryBar;

internal sealed partial class BatteryPanel : Window
{
    private readonly StackPanel _rows = new();
    private readonly bool _notice;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    internal static bool CanNotify()
    {
        // QUNS_ACCEPTS_NOTIFICATIONS. Respect locked desktops, presentation and game modes.
        if (SHQueryUserNotificationState(out int state) != 0 || state != 5) return false;
        var hwnd = Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || !Native.GetWindowRect(hwnd, out var r)) return true;
        var bounds = Forms.Screen.FromHandle(hwnd).Bounds;
        var name = new System.Text.StringBuilder(128);
        Native.GetClassName(hwnd, name, name.Capacity);
        return name.ToString() is "Progman" or "WorkerW" || r.Left > bounds.Left ||
            r.Top > bounds.Top || r.Right < bounds.Right || r.Bottom < bounds.Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void ApplyBackdrop()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) || SystemParameters.HighContrast ||
            !SystemParameters.ClientAreaAnimation) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        int corner = 2, acrylic = 3;
        if (_notice)
        {
            int dark = _light ? 0 : 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
        }
        DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int));
        if (DwmSetWindowAttribute(hwnd, 38, ref acrylic, sizeof(int)) != 0) return;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
        {
            GlassFrameThickness = new Thickness(-1), CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false
        });
        Background = _notice ? Ink(_light ? 0xFAFAFC : 0x141519, 118) : Brushes.Transparent;
    }

    internal BatteryPanel(Action? settings = null, Action? refresh = null)
    {
        _notice = settings == null;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = !_notice;
        Width = _notice ? 364 : 390;
        SourceInitialized += (_, _) => ApplyBackdrop();
        SizeToContent = SizeToContent.Height;
        if (_notice)
        {
            InitializeNotice();
            return;
        }
        if (!SystemParameters.HighContrast)
            SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var content = new StackPanel { Margin = new Thickness(18,14,18,14) };
        Content = new Border { Child = content, BorderBrush = new SolidColorBrush(Color.FromArgb(95,128,128,128)), BorderThickness = new Thickness(1) };
        content.Children.Add(new TextBlock { Text = L.Quick, FontSize = 17, FontWeight = FontWeights.SemiBold });
        content.Children.Add(new ScrollViewer { Content = _rows, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var actions = new WrapPanel { Margin = new Thickness(0,12,0,0) };
        var update = new Button { Content = L.MenuRefresh, Margin = new Thickness(0,0,8,0) };
        var open = new Button { Content = L.MenuSettings };
        update.Click += (_, _) => refresh?.Invoke();
        open.Click += (_, _) => { Close(); settings!(); };
        actions.Children.Add(update);
        actions.Children.Add(open);
        content.Children.Add(actions);
        Deactivated += (_, _) => Dispatcher.BeginInvoke(() => { if (IsVisible && !IsActive) Close(); });
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        var area = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var anchor = Forms.Cursor.Position;
        SizeChanged += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !Native.GetWindowRect(handle, out var rect)) return;
            int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
            int x = anchor.X - width / 2;
            int y = anchor.Y >= area.Bottom ? area.Bottom : anchor.Y - height / 2;
            if (anchor.Y < area.Top) y = area.Top;
            Native.SetWindowPos(handle, Native.HWND_TOPMOST,
                Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - width - 12)),
                Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - height - 12)),
                0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        };
    }

    private static FrameworkElement ForecastRow(TimeSpan remaining, ForecastConfidence confidence, bool light)
    {
        var line = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        string hint = L.ForecastHint(confidence);
        line.ToolTip = new ToolTip { Content = new TextBlock { Text = hint, MaxWidth = 250, TextWrapping = TextWrapping.Wrap } };
        var duration = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 8, 2) };
        duration.Children.Add(new TextBlock { Text = "\uE823", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) });
        duration.Children.Add(new TextBlock { Text = L.Estimate(remaining), FontSize = 12, FontWeight = FontWeights.SemiBold });
        line.Children.Add(duration);

        var badge = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2),
            Background = SystemParameters.HighContrast ? SystemColors.ControlBrush :
                new SolidColorBrush(light ? Color.FromArgb(16, 0, 0, 0) : Color.FromArgb(24, 255, 255, 255)) };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        if (confidence != ForecastConfidence.Session)
        {
            var bars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0) };
            for (int i = 1; i <= 3; i++)
            {
                var bar = new Border { Width = 3, Height = 2 + i * 3, CornerRadius = new CornerRadius(1),
                    VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 0),
                    Opacity = i <= (int)confidence ? 1 : .25, Background = SystemColors.ControlTextBrush };
                if (!SystemParameters.HighContrast) bar.SetResourceReference(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
                bars.Children.Add(bar);
            }
            content.Children.Add(bars);
        }
        var caption = new TextBlock { Text = L.ForecastSource(confidence), FontSize = 11 };
        if (SystemParameters.HighContrast) caption.Foreground = SystemColors.ControlTextBrush;
        content.Children.Add(caption);
        badge.Child = content;
        line.Children.Add(badge);
        System.Windows.Automation.AutomationProperties.SetName(line, L.Estimate(remaining) + ". " + hint);
        return line;
    }

    internal void UpdateRows(IEnumerable<DeviceBattery> devices)
    {
        _rows.Children.Clear();
#pragma warning disable WPF0001
        bool light = !_notice && (ThemeMode == ThemeMode.Light ||
            ThemeMode != ThemeMode.Dark && SettingsWindow.AppsUseLightTheme());
#pragma warning restore WPF0001
        foreach (var d in devices)
        {
            if (_notice)
            {
                _rows.Children.Add(NoticeRow(d));
                continue;
            }
            var row = new DockPanel { Margin = new Thickness(0,12,0,2), Opacity = d.Sleeping ? .65 : 1 };
            var value = new TextBlock { Text = d.Percent is int p ? $"{p}%" : "—",
                FontWeight = FontWeights.SemiBold, FontSize = 18, VerticalAlignment = VerticalAlignment.Center };
            Brush? warning = d.IsLow ? (SystemParameters.HighContrast ? SystemColors.WindowTextBrush :
                Ink(OverlayStyle.WarningInk(d, light).ToArgb())) : null;
            if (warning != null) value.Foreground = warning;
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);
            var icon = new System.Windows.Shapes.Path { Data = DeviceIcons.Geometry(d), Width = 24, Height = 24,
                Stretch = Stretch.Uniform, Margin = new Thickness(0,0,12,0) };
            icon.SetBinding(System.Windows.Shapes.Shape.FillProperty,
                new System.Windows.Data.Binding(nameof(Foreground)) { Source = this });
            row.Children.Add(icon);
            var labels = new StackPanel { Margin = new Thickness(0,0,8,0) };
            labels.Children.Add(new TextBlock { Text = d.Name, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
            labels.Children.Add(new TextBlock { Text = L.Status(d), FontSize = 12, Opacity = .8, TextWrapping = TextWrapping.Wrap });
            if (d.OriginalName != null)
                labels.Children.Add(new TextBlock { Text = d.OriginalName, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
            labels.Children.Add(new TextBlock { Text = L.Detail(d), FontSize = 12, Opacity = .8, TextWrapping = TextWrapping.Wrap });
            if (d.Remaining is TimeSpan remaining)
                labels.Children.Add(ForecastRow(remaining, d.Confidence, light));
            row.Children.Add(labels);
            var card = new StackPanel();
            card.Children.Add(row);
            if (d.Percent is int percent)
            {
                var bar = new ProgressBar { Value = Math.Clamp(percent, 0, 100), Height = 4,
                    Margin = new Thickness(36,5,0,6), IsHitTestVisible = false };
                if (!SystemParameters.HighContrast)
                {
                    if (warning != null) bar.Foreground = warning;
                    else if (d.State == ChargeState.Charging) bar.Foreground = Brushes.SeaGreen;
                    else bar.SetResourceReference(ForegroundProperty, "AccentFillColorDefaultBrush");
                }
                card.Children.Add(bar);
            }
            _rows.Children.Add(card);
        }
        if (_rows.Children.Count == 0) _rows.Children.Add(new TextBlock { Text = L.NoDevices, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,10,0,0) });
    }
}
