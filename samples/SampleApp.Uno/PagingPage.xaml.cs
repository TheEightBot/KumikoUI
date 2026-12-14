using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Paging (#345, ← SampleApp.Maui PagingPage): 1,234 orders shown 25 at a time, as local items or from the simulated server, with the
/// drawn pager or the app's own buttons. The footer totals every page and the page shown. Make the next server page fail
/// to see the rows stay and the pager offer a retry.
/// </summary>
public sealed partial class PagingPage : Page
{
    private readonly RemoteQueryOrderService _server = new(1234);

    public PagingPage()
    {
        this.InitializeComponent();
        kumiko.ItemsSource = _server.Orders;
        kumiko.DataSource.Paging.StateChanged += (_, _) => ShowStatus();
        ApplyPager(own: false);
    }

    private void ApplyPager(bool own)
    {
        kumiko.PagerPosition = own ? KumikoPagerPosition.None : KumikoPagerPosition.Bottom;
        previousButton.Visibility = nextButton.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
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

    private void OnServerChanged(object sender, RoutedEventArgs e) => kumiko.RemoteSource = serverCheck.IsChecked == true ? _server : null;

    private void OnFailChanged(object sender, RoutedEventArgs e) => _server.FailNextRequest = failCheck.IsChecked == true;

    private void OnOwnChanged(object sender, RoutedEventArgs e) => ApplyPager(ownCheck.IsChecked == true);

    private void OnPreviousClicked(object sender, RoutedEventArgs e) => kumiko.PreviousPage();

    private void OnNextClicked(object sender, RoutedEventArgs e) => kumiko.NextPage();

    private void OnPageChanged(object? sender, KumikoPageChangedEventArgs e) =>
        System.Diagnostics.Debug.WriteLine($"Page {e.PageIndex + 1} of {e.PageCount}: {e.RowsOnPage} rows");

    private void OnPageLoadFailed(object? sender, KumikoPageLoadFailedEventArgs e) =>
        e.ErrorText = "The server did not answer";
}
