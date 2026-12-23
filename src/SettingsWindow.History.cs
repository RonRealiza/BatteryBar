using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BatteryBar;

internal partial class SettingsWindow
{
    private sealed record HistoryItem(string Id, string Name);
    private HistoryItem[] _items = [];
    private ChargePoint[] _points = [];
    private int _revision = -1;
    private DateTime _start;
    private int _days;
    private string _summary = "";
    private readonly Ellipse _cursor = new() { Width = 9, Height = 9, Stroke = Brushes.White,
        StrokeThickness = 1.5, IsHitTestVisible = false };

    private void History_Click(object sender, RoutedEventArgs e)
    {
        _host.Settings.HistoryEnabled = HistoryCheck.IsChecked == true;
        _host.ApplySettings();
        UpdateHistory(true);
    }

    private void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.ConfirmClear, L.History, MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { _host.History.Clear(); UpdateHistory(true); }
        catch (Exception ex)
        {
            Log.Error("history clear", ex);
            MessageBox.Show(this, L.HistoryError, L.History);
        }
    }

    private void UpdateHistory(bool force = false)
    {
        HistoryPanel.Visibility = HistoryCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        if (HistoryPanel.Visibility != Visibility.Visible) return;
        var items = _host.Devices.Select(d => new HistoryItem(d.Id, d.Name)).ToArray();
        if (!_items.SequenceEqual(items))
        {
            var id = HistoryDevice.SelectedValue as string;
            HistoryDevice.ItemsSource = _items = items;
            HistoryDevice.SelectedIndex = Math.Max(0, Array.FindIndex(items, i => i.Id == id));
            force = true;
        }
        if (force || _revision != _host.History.Revision) DrawHistory();
    }

    private void HistoryResize(object sender, SizeChangedEventArgs e) => DrawHistory();
    private void HistorySelection(object sender, SelectionChangedEventArgs e) => DrawHistory();

    private double X(DateTime utc) => 42 + (HistoryPlot.ActualWidth - 52) * (utc - _start).TotalDays / _days;
    private static double Y(int percent) => 114 - percent;
    private Brush Curve => AppsUseLightTheme() ? Brushes.Teal : Brushes.Turquoise;

    private void DrawHistory()
    {
        if (HistoryPlot == null || HistoryPanel.Visibility != Visibility.Visible || HistoryPlot.ActualWidth < 100) return;
        _revision = _host.History.Revision;
        var canvas = HistoryPlot;
        canvas.Children.Clear();
        _days = HistoryRange.SelectedIndex switch { 1 => 7, 2 => 30, _ => 1 };
        var now = DateTime.UtcNow;
        _start = now.AddDays(-_days);
        _points = HistoryDevice.SelectedValue is string id ? _host.History.Read(id, _start) : [];
        HistoryMessage.Text = _host.History.SaveFailed ? L.HistoryError : _points.Length switch
        {
            0 => L.HistoryEmpty, 1 => L.HistoryStart, _ => ""
        };
        HistoryMessage.Visibility = HistoryMessage.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        canvas.Visibility = _points.Length < 2 ? Visibility.Hidden : Visibility.Visible;
        canvas.Height = _points.Length < 2 ? 0 : 148;
        _summary = _points.Length > 0 ? Describe(_points[^1]) : "";
        HistoryStats.Text = _summary;
        CyclePanel.Visibility = _points.Length >= 2 ? Visibility.Visible : Visibility.Collapsed;
        var cycles = ChargeHistory.RecentCycles(_points);
        CycleStats.Visibility = cycles.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        CycleStats.Text = string.Join(Environment.NewLine, cycles.Select(c => L.CycleRow(c.Start, c.Active, c.Drop)));
        if (_points.Length < 2) return;

        void Label(string text, double x, double y, double align)
        {
            var label = new TextBlock { Text = text, FontSize = 11, Opacity = .75 };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, Math.Clamp(x - align * label.DesiredSize.Width, 0, canvas.ActualWidth - label.DesiredSize.Width));
            Canvas.SetTop(label, y);
            canvas.Children.Add(label);
        }
        foreach (int value in new[] { 0, 50, 100 })
        {
            Label($"{value}%", 33, Y(value)-8, 1);
            canvas.Children.Add(new Line { X1 = 42, X2 = canvas.ActualWidth-10, Y1 = Y(value), Y2 = Y(value),
                Stroke = Foreground, Opacity = .18, StrokeThickness = 1 });
        }
        for (int i = 0; i <= 4; i++)
        {
            var t = _start.AddDays(_days * i / 4.0);
            Label(t.ToLocalTime().ToString(_days == 1 ? "HH:mm" : "dd.MM"), X(t), 124, .5);
        }
        var curve = Curve;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (int i = 0; i < _points.Length; i++)
            {
                var point = _points[i];
                var pos = new Point(X(point.Utc), Y(point.Level));
                if (i == 0 || !point.Follows(_points[i-1]))
                {
                    context.BeginFigure(pos, false, false);
                    context.LineTo(new Point(pos.X + .1, pos.Y), true, false);
                }
                else context.LineTo(pos, true, false);
            }
        }
        geometry.Freeze();
        canvas.Children.Add(new Path { Data = geometry, Stroke = curve, StrokeThickness = 2.4,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
        _cursor.Fill = curve;
        canvas.Children.Add(_cursor);
        var rate = ChargeHistory.Rate(_points);
        var last = _points.LastOrDefault(p => p.State == ChargeState.Charging);
        string drain = rate.HasValue ? $"{rate:0.##} {L.HistoryUnit}" : "—";
        string charge = last.Utc == default ? "—" : last.Utc.ToLocalTime().ToString("dd.MM HH:mm");
        _summary = $"{L.HistoryRate}  {drain}     ·     {L.HistoryLast}  {charge}";
        ShowPoint(_points[^1], false);
    }

    private static string Describe(ChargePoint p) => $"{p.Utc.ToLocalTime():dd.MM HH:mm}    ·    {p.Level}%";

    private void ShowPoint(ChargePoint point, bool hover)
    {
        Canvas.SetLeft(_cursor, X(point.Utc)-4.5);
        Canvas.SetTop(_cursor, Y(point.Level)-4.5);
        HistoryStats.Text = hover ? Describe(point) : _summary;
    }

    private void HistoryHover(object sender, MouseEventArgs e)
    {
        if (_points.Length < 2) return;
        double x = e.GetPosition(HistoryPlot).X;
        ShowPoint(_points.MinBy(p => Math.Abs(X(p.Utc) - x)), true);
    }

    private void HistoryLeave(object sender, MouseEventArgs e)
    {
        if (_points.Length >= 2) ShowPoint(_points[^1], false);
    }
}
