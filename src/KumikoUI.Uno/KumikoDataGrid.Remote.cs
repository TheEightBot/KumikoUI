using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The remote view (#359): a server that runs the grid's sort, filter, grouping and summaries and returns the rows the
/// grid shows. The logic is Core's <see cref="KumikoRemoteView"/> (<see cref="KumikoSource.Remote"/>); this file maps the
/// dependency properties onto it and announces loading and failures. Same names and defaults as the MAUI grid.
/// </summary>
public partial class KumikoDataGrid
{
    private void InitializeRemote()
    {
        var remote = _dataSource.Remote;
        remote.StateChanged += OnRemoteStateChanged;
        remote.QueryFailed += OnRemoteQueryFailed;
    }

    /// <summary>Identifies the <see cref="RemoteSource"/> dependency property.</summary>
    public static readonly DependencyProperty RemoteSourceProperty =
        DependencyProperty.Register(
            nameof(RemoteSource), typeof(IKumikoRemoteSource), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d)._dataSource.RemoteSource = (IKumikoRemoteSource?)e.NewValue));

    /// <summary>
    /// The server that runs the grid's query (see <see cref="IKumikoRemoteSource"/>). While set, the grid shows the rows
    /// it returns instead of <see cref="ItemsSource"/>, sends a request whenever the sort, filter, grouping or row window
    /// changes, and does locally only what the source's capabilities lack. Incremental loading is inactive meanwhile.
    /// A filter predicate or a group key selector the source cannot be sent makes setting it throw. Default null.
    /// </summary>
    public IKumikoRemoteSource? RemoteSource
    {
        get => (IKumikoRemoteSource?)GetValue(RemoteSourceProperty);
        set => SetValue(RemoteSourceProperty, value);
    }

    /// <summary>Identifies the <see cref="RemoteWindowSize"/> dependency property.</summary>
    public static readonly DependencyProperty RemoteWindowSizeProperty =
        DependencyProperty.Register(
            nameof(RemoteWindowSize), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoRemoteView.DefaultWindowSize,
                (d, e) => ((KumikoDataGrid)d)._dataSource.Remote.WindowSize = Math.Max(1, (int)e.NewValue)));

    /// <summary>
    /// How many rows each remote request asks for, at the top level and for each expanded server group
    /// (<see cref="KumikoRemoteView.WindowSize"/>). Default <see cref="KumikoRemoteView.DefaultWindowSize"/> (200);
    /// values below 1 count as 1.
    /// </summary>
    public int RemoteWindowSize
    {
        get => (int)GetValue(RemoteWindowSizeProperty);
        set => SetValue(RemoteWindowSizeProperty, value);
    }

    /// <summary>Identifies the <see cref="RemoteState"/> dependency property. Read-only: the grid sets it.</summary>
    public static readonly DependencyProperty RemoteStateProperty =
        DependencyProperty.Register(
            nameof(RemoteState), typeof(KumikoRemoteState), typeof(KumikoDataGrid), new PropertyMetadata(KumikoRemoteState.Idle));

    /// <summary>The loading state of the <see cref="RemoteSource"/>, for status UI outside the grid. Read-only.</summary>
    public KumikoRemoteState RemoteState => (KumikoRemoteState)GetValue(RemoteStateProperty);

    /// <summary>
    /// Raised on the UI thread when a remote request failed; the rows on screen stay. A handler can set
    /// <see cref="KumikoRemoteQueryFailedEventArgs.ErrorText"/>, which is announced. The sender is the grid.
    /// </summary>
    public event EventHandler<KumikoRemoteQueryFailedEventArgs>? RemoteQueryFailed;

    /// <summary>
    /// Sends the current query to the <see cref="RemoteSource"/> again (a retry after a failure, or after the data
    /// changed on the server) and completes when its result is applied or it failed.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait and cancels the request (see <see cref="KumikoRemoteView.ReloadAsync"/>).</param>
    /// <returns>A task that completes when no remote request is in flight.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ReloadRemoteAsync(CancellationToken cancellationToken = default) => _dataSource.Remote.ReloadAsync(cancellationToken);

    private void OnRemoteQueryFailed(object? sender, KumikoRemoteQueryFailedEventArgs e) => RemoteQueryFailed?.Invoke(this, e);

    private void OnRemoteStateChanged(object? sender, EventArgs e)
    {
        var remote = _dataSource.Remote;
        if (!Equals(GetValue(RemoteStateProperty), remote.State)) SetValue(RemoteStateProperty, remote.State);
        if (remote.State == KumikoRemoteState.Idle && _dataSource.Paging.Mode == KumikoPagingMode.Server)
            AnnouncePage(); // the page and its rows, not the row count (KumikoDataGrid.Paging.cs)
        else if (KumikoAnnouncements.RemoteStateChanged(_dataSource.Strings, remote, _dataSource.DataRowCount, _dataSource.Culture)
            is { } message)
            Announce(message, important: remote.State != KumikoRemoteState.Loading);
        Invalidate();
    }
}
