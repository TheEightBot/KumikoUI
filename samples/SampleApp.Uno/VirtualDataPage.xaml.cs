using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Data virtualization (#360, ← SampleApp.Maui VirtualDataPage): two million orders behind a slow API, scrolled like a local list. Drag the scroll
/// bar anywhere and only the rows there are requested; the status counts the requests. A failed range keeps its
/// placeholders until "Reload shown rows" asks for it again. The first sort or filter of the whole table takes the pretend
/// server a few seconds.
/// </summary>
public sealed partial class VirtualDataPage : Page
{
    private readonly VirtualOrderService _orders = new();

    public VirtualDataPage()
    {
        this.InitializeComponent();
        kumiko.VirtualSource = _orders;
        kumiko.DataSource.ViewChanged += (_, _) => ShowStatus();
    }

    private void ShowStatus() => statusLabel.Text = $"{kumiko.DataSource.RowCount:N0} rows, {_orders.RangeRequests} requests";

    private void OnTopClicked(object sender, RoutedEventArgs e) => kumiko.ScrollToRow(0);

    private void OnMiddleClicked(object sender, RoutedEventArgs e) => kumiko.ScrollToRow(1_499_999);

    private void OnEndClicked(object sender, RoutedEventArgs e) => kumiko.ScrollToRow(kumiko.DataSource.RowCount - 1);

    private void OnReloadClicked(object sender, RoutedEventArgs e) => kumiko.InvalidateRange(0, kumiko.DataSource.RowCount);

    private void OnFailChanged(object sender, RoutedEventArgs e) => _orders.FailNextRange = failCheck.IsChecked == true;

    private void OnRangeLoadFailed(object? sender, KumikoRangeLoadFailedEventArgs e)
    {
        failCheck.IsChecked = _orders.FailNextRange;
        statusLabel.Text = $"Rows {e.Start + 1:N0} to {e.Start + e.Count:N0} could not be loaded";
    }
}
