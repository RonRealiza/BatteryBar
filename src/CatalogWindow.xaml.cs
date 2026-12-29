using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace BatteryBar;

internal partial class CatalogWindow : Window
{
    private static readonly DeviceKind[] Types = [DeviceKind.Mouse, DeviceKind.Keyboard, DeviceKind.Headset, DeviceKind.Gamepad];
    private static readonly CatalogLink[] Transports = Enum.GetValues<CatalogLink>();

    internal CatalogWindow(string initialQuery = "")
    {
#pragma warning disable WPF0001
        ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Kinds.Items.Add(L.CatalogKinds);
        foreach (var kind in Types) Kinds.Items.Add(CompatibilityCatalog.KindName(kind));
        Links.Items.Add(L.CatalogLinks);
        foreach (var link in Transports) Links.Items.Add(CompatibilityCatalog.LinkName(link));
        Query.Text = initialQuery;
        Kinds.SelectedIndex = Links.SelectedIndex = 0;
        Loaded += (_, _) => Query.Focus();
    }

    private void FiltersChanged(object sender, RoutedEventArgs e)
    {
        if (Kinds?.SelectedIndex is not >= 0 || Links?.SelectedIndex is not >= 0) return;
        var rows = CompatibilityCatalog.Search(Query.Text,
            Kinds.SelectedIndex == 0 ? null : Types[Kinds.SelectedIndex - 1],
            Links.SelectedIndex == 0 ? null : Transports[Links.SelectedIndex - 1]).ToList();
        Matches.ItemsSource = rows;
        Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (rows.Count > 0) Matches.ScrollIntoView(rows[0]);
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        Kinds.SelectedIndex = Links.SelectedIndex = 0;
        Query.Clear();
        Query.Focus();
    }

    private void Report_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CatalogEntry { Issue: int number } }) return;
        try
        {
            Process.Start(new ProcessStartInfo($"{DeviceReport.RepoUrl}/issues/{number}") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, L.UpdateFailed(ex.Message), L.CatalogTitle); }
    }
}
