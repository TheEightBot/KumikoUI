using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Paging (#345): 1,234 orders shown 25 at a time, as local items or from the simulated server, with the
/// drawn pager or the app's own buttons. The footer totals every page and the page shown. Make the next server page fail
/// to see the rows stay and the pager offer a retry.
/// </summary>
public partial class PagingPage : ContentPage
{
    private readonly RemoteQueryOrderService _server = new(1234);

    public PagingPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = _server.Orders;
        kumiko.DataSource.Paging.StateChanged += (_, _) => ShowStatus();
        ApplyPager(own: false);
    }

    private void ApplyPager(bool own)
    {
        kumiko.PagerPosition = own ? KumikoPagerPosition.None : KumikoPagerPosition.Bottom;
        previousButton.IsVisible = nextButton.IsVisible = own;
        ShowStatus();
    }

    private void ShowStatus()
    {
        var pager = kumiko.DataSource.Paging;
        previousButton.IsEnabled = pager.CanGoPrevious;
        nextButton.IsEnabled = pager.CanGoNext;
        failCheck.IsChecked = _server.FailNextRequest;
        statusLabel.Text = pager.State switch
        {
            KumikoPagerState.Loading => $"Loading page {pager.PageIndex + 1}...",
            KumikoPagerState.Failed => pager.ErrorText ?? "The page could not be loaded",
            _ => $"Page {pager.PageIndex + 1} of {pager.PageCount}",
        };
    }

    private void OnServerChanged(object? sender, CheckedChangedEventArgs e) => kumiko.RemoteSource = e.Value ? _server : null;

    private void OnFailChanged(object? sender, CheckedChangedEventArgs e) => _server.FailNextRequest = e.Value;

    private void OnOwnChanged(object? sender, CheckedChangedEventArgs e) => ApplyPager(e.Value);

    private void OnPreviousClicked(object? sender, EventArgs e) => kumiko.PreviousPage();

    private void OnNextClicked(object? sender, EventArgs e) => kumiko.NextPage();

    private void OnPageChanged(object? sender, KumikoPageChangedEventArgs e) =>
        System.Diagnostics.Debug.WriteLine($"Page {e.PageIndex + 1} of {e.PageCount}: {e.RowsOnPage} rows");

    private void OnPageLoadFailed(object? sender, KumikoPageLoadFailedEventArgs e) =>
        e.ErrorText = "The server did not answer";
}
