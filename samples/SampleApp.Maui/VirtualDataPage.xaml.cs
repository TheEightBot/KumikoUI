using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Data virtualization (#360): two million orders behind a slow API, scrolled like a local list. Drag the scroll
/// bar anywhere and only the rows there are requested; the status counts the requests. A failed range keeps its
/// placeholders until "Reload shown rows" asks for it again. The first sort or filter of the whole table takes the pretend
/// server a few seconds.
/// </summary>
public partial class VirtualDataPage : ContentPage
{
    private readonly VirtualOrderService _orders = new();

    public VirtualDataPage()
    {
        InitializeComponent();
        kumiko.VirtualSource = _orders;
        kumiko.DataSource.ViewChanged += (_, _) => ShowStatus();
    }

    private void ShowStatus() => statusLabel.Text = $"{kumiko.DataSource.RowCount:N0} rows, {_orders.RangeRequests} requests";

    private void OnTopClicked(object? sender, EventArgs e) => kumiko.ScrollToRow(0);

    private void OnMiddleClicked(object? sender, EventArgs e) => kumiko.ScrollToRow(1_499_999);

    private void OnEndClicked(object? sender, EventArgs e) => kumiko.ScrollToRow(kumiko.DataSource.RowCount - 1);

    private void OnReloadClicked(object? sender, EventArgs e) => kumiko.InvalidateRange(0, kumiko.DataSource.RowCount);

    private void OnFailChanged(object? sender, CheckedChangedEventArgs e) => _orders.FailNextRange = e.Value;

    private void OnRangeLoadFailed(object? sender, KumikoRangeLoadFailedEventArgs e)
    {
        failCheck.IsChecked = _orders.FailNextRange;
        statusLabel.Text = $"Rows {e.Start + 1:N0} to {e.Start + e.Count:N0} could not be loaded";
    }
}
