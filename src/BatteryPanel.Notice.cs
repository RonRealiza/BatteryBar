using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BatteryBar;

internal sealed partial class BatteryPanel
{
    private bool _light;
    private static SolidColorBrush Ink(int rgb, byte alpha = 255) =>
        new(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private void InitializeNotice()
    {
        _light = TaskbarLocator.IsLightTheme();
        bool contrast = SystemParameters.HighContrast;
        Foreground = contrast ? SystemColors.WindowTextBrush : Ink(_light ? 0x19191D : 0xFAFAFC);
        Background = contrast ? SystemColors.WindowBrush : Ink(_light ? 0xF5F5F8 : 0x25262B);
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        var body = new StackPanel { Margin = new Thickness(16, 9, 12, 16) };
        Content = new Border
        {
            Child = body, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            BorderBrush = contrast ? Foreground : Ink(_light ? 0 : 0xffffff, _light ? (byte)30 : (byte)38)
        };
        var header = new DockPanel { Margin = new Thickness(0,0,0,4) };
        var close = new Button
        {
            Content = "\uE711", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 11, Width = 28, Height = 28, MinWidth = 0, MinHeight = 0,
            Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Foreground = Foreground,
            ToolTip = L.En ? "Dismiss" : "Закрыть", Focusable = false
        };
        System.Windows.Automation.AutomationProperties.SetName(close, (string)close.ToolTip);
        close.Click += (_, _) => Dismiss();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(new Image
        {
            Source = BitmapDecoder.Create(new Uri("pack://application:,,,/assets/BatteryBar.ico"),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(frame => frame.PixelWidth),
            Width = 17, Height = 17, Margin = new Thickness(1,0,8,0)
        });
        header.Children.Add(new TextBlock
        {
            Text = "BatteryBar", FontSize = 12, Opacity = contrast ? 1 : .82,
            VerticalAlignment = VerticalAlignment.Center
        });
        body.Children.Add(header);
        body.Children.Add(new ScrollViewer
        {
            Content = _rows, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        timer.Tick += (_, _) => { timer.Stop(); Dismiss(); };
        MouseEnter += (_, _) => timer.Stop();
        MouseLeave += (_, _) => { if (!_leaving && IsVisible) timer.Start(); };
        _rows.MouseLeftButtonUp += (_, _) => Dismiss();
        _motion = SystemParameters.ClientAreaAnimation && !contrast;
        _progress = _motion ? 0 : 1;
        Left = 0;
        Top = 0;
        SizeChanged += (_, _) => PlaceNotice();
        Loaded += (_, _) =>
        {
            PlaceNotice();
            if (_motion) StartSlide();
            if (!IsMouseOver) timer.Start();
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            CompositionTarget.Rendering -= Slide;
        };
    }

    private FrameworkElement NoticeRow(DeviceBattery d)
    {
        bool contrast = SystemParameters.HighContrast;
        int rgb = d.State == ChargeState.Full ? (_light ? 0x107C41 : 0x71DF9A) :
            d.Percent <= d.CriticalLevel ? (_light ? 0xB42318 : 0xFF918B) :
            (_light ? 0x985100 : 0xFFCA78);
        Brush accent = contrast ? Foreground : Ink(rgb);
        var row = new DockPanel { Margin = new Thickness(0, _rows.Children.Count == 0 ? 2 : 14, 5, 1),
            Background = Brushes.Transparent };
        row.Children.Add(new Border
        {
            Width = 46, Height = 46, CornerRadius = new CornerRadius(12),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,12,0),
            Background = contrast ? Background : Ink(rgb, _light ? (byte)24 : (byte)32),
            Child = new System.Windows.Shapes.Path
            {
                Data = DeviceIcons.Geometry(d), Width = 25, Height = 25,
                Fill = Foreground, Stretch = Stretch.Uniform
            }
        });
        var details = new StackPanel();
        var line = new DockPanel();
        var percent = new TextBlock
        {
            Text = d.Percent is int p ? $"{p}%" : "—", FontSize = 19,
            FontWeight = FontWeights.SemiBold, Foreground = accent, Margin = new Thickness(8,0,0,0)
        };
        DockPanel.SetDock(percent, Dock.Right);
        line.Children.Add(percent);
        line.Children.Add(new TextBlock { Text = d.Name, ToolTip = d.Name, FontSize = 15,
            FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center });
        details.Children.Add(line);
        details.Children.Add(new TextBlock { Text = L.Status(d), FontSize = 13, Opacity = contrast ? 1 : .85 });
        if (d.Percent is int value)
        {
            var track = new Border { Background = contrast ? Background : Ink(_light ? 0 : 0xffffff, 36),
                Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0,8,0,0) };
            var fill = new Border { Background = accent, CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left };
            track.Child = fill;
            track.SizeChanged += (_, _) => fill.Width = track.ActualWidth * Math.Clamp(value, 0, 100) / 100;
            details.Children.Add(track);
        }
        row.Children.Add(details);
        return row;
    }

    // Move the HWND together with its DWM backdrop. Layered WPF windows lose system acrylic.
    private bool _motion, _leaving, _clipped;
    private double _progress, _from;
    private TimeSpan? _firstFrame;

    private void Dismiss()
    {
        if (_leaving || !IsVisible) return;
        _leaving = true;
        if (!_motion) Close();
        else StartSlide();
    }

    private void StartSlide()
    {
        _from = _progress;
        _firstFrame = null;
        CompositionTarget.Rendering -= Slide;
        CompositionTarget.Rendering += Slide;
    }

    private void Slide(object? sender, EventArgs e)
    {
        // Start on the first composed frame so a cold WPF startup cannot skip the entrance.
        var now = ((RenderingEventArgs)e).RenderingTime;
        _firstFrame ??= now;
        double t = Math.Clamp((now - _firstFrame.Value).TotalMilliseconds / (_leaving ? 235 : 390), 0, 1);
        _progress = _leaving ? _from * (1 - t * t * t) : 1 - (1 - _from) * Math.Pow(1 - t, 3);
        PlaceNotice();
        if (t < 1) return;
        CompositionTarget.Rendering -= Slide;
        if (_leaving) Close();
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);

    private void PlaceNotice()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !Native.GetWindowRect(hwnd, out var rect)) return;
        var screen = Forms.Screen.PrimaryScreen!;
        var area = screen.WorkingArea;
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        int gap = (int)Math.Round(16 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        int x = Math.Max(area.Left, area.Right + gap - (int)Math.Round((width + 2 * gap) * _progress));
        int y = Math.Max(area.Top, area.Bottom - height - gap);
        // Never let an entering toast cross into a second display or cover a right-hand taskbar.
        if (x + width > area.Right && (Forms.Screen.AllScreens.Length > 1 || area.Right < screen.Bounds.Right))
        {
            var clip = CreateRectRgn(0, 0, Math.Max(0, area.Right - x), height);
            if (clip != IntPtr.Zero)
            {
                if (SetWindowRgn(hwnd, clip, true) == 0) Native.DeleteObject(clip);
                else _clipped = true;
            }
        }
        else if (_clipped)
        {
            SetWindowRgn(hwnd, IntPtr.Zero, true);
            _clipped = false;
        }
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
}
