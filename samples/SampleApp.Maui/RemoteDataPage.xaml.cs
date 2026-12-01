using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// The remote view (#359): a simulated server runs the grid's sort, filters, grouping and totals and returns one window
/// of rows at a time. Page through the windows, group by region (the server returns the groups with their counts and
/// totals; a region's rows load when it is expanded), and make the next request fail to see the rows stay.
/// </summary>
public partial class RemoteDataPage : ContentPage
{
    private readonly RemoteQueryOrderService _server = new();

    public RemoteDataPage()
    {
        InitializeComponent();
        kumiko.DataSource.Remote.StateChanged += (_, _) => ShowStatus();
        kumiko.RemoteSource = _server;
    }

    private KumikoRemoteView Remote => kumiko.DataSource.Remote;

    private void ShowStatus()
    {
        var remote = Remote;
        failCheck.IsChecked = _server.FailNextRequest;
        statusLabel.Text = remote.State switch
        {
            KumikoRemoteState.Loading => "Loading...",
            KumikoRemoteState.Failed => $"Failed: {remote.ErrorText ?? remote.LastError?.Message}. Reload retries.",
            _ when kumiko.GroupDescriptions.Count > 0 => $"{remote.TotalCount:N0} orders in groups ({_server.RequestCount} requests).",
            _ => $"Rows {remote.WindowStart + 1:N0}-{Math.Min(remote.WindowStart + remote.WindowSize, remote.TotalCount ?? 0):N0} of {remote.TotalCount:N0} ({_server.RequestCount} requests).",
        };
    }

    private void OnPreviousClicked(object? sender, EventArgs e) =>
        Remote.SetWindow(Math.Max(0, Remote.WindowStart - Remote.WindowSize), Remote.WindowSize);

    private void OnNextClicked(object? sender, EventArgs e)
    {
        int next = Remote.WindowStart + Remote.WindowSize;
        if (Remote.TotalCount is not { } total || next < total) Remote.SetWindow(next, Remote.WindowSize);
    }

    private void OnGroupChanged(object? sender, CheckedChangedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
        if (!e.Value) return;
        kumiko.DataSource.CollapseAllGroups(); // collapsed groups load nothing until they are expanded
        kumiko.GroupDescriptions.Add(new GroupDescription(nameof(RemoteOrder.Region)));
    }

    private void OnFailChanged(object? sender, CheckedChangedEventArgs e) => _server.FailNextRequest = e.Value;

    private async void OnReloadClicked(object? sender, EventArgs e) => await kumiko.ReloadRemoteAsync();

    private void OnRemoteQueryFailed(object? sender, KumikoRemoteQueryFailedEventArgs e) =>
        e.ErrorText = "The server did not answer";
}
