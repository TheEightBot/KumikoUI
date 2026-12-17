using System.Windows.Input;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Paging (#345): the rows are one page of the items, or of a server's rows, with a pager drawn below them. The state
/// machine is Core's <see cref="KumikoPager"/> (<see cref="KumikoSource.Paging"/>); this file maps the dependency
/// properties onto it and announces the pages. Same names and defaults as the MAUI grid.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _pushingPageState;

    private void InitializePaging()
    {
        var pager = _dataSource.Paging;
        pager.StateChanged += OnPagerStateChanged;
        pager.PageChanging += OnPagerPageChanging;
        pager.PageChanged += OnPagerPageChanged;
        pager.PageLoadFailed += OnPagerPageLoadFailed;
    }

    // ── Properties ──

    /// <summary>Identifies the <see cref="PageSize"/> dependency property.</summary>
    public static readonly DependencyProperty PageSizeProperty =
        DependencyProperty.Register(
            nameof(PageSize), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(0, (d, e) => ((KumikoDataGrid)d).ApplyPageSize((int)e.NewValue)));

    /// <summary>
    /// How many items a page has; 0 (the default) turns paging off. With an <see cref="ItemsSource"/> the grid shows one
    /// page of the filtered and sorted items; with a <see cref="RemoteSource"/> it asks the server for one page at a time.
    /// Paging excludes incremental loading: while the page size is above 0 nothing loads more (the first time, a trace
    /// message says so). The pager's page-size menu changes it, so bind it two-way. Negative values count as 0.
    /// </summary>
    public int PageSize
    {
        get => (int)GetValue(PageSizeProperty);
        set => SetValue(PageSizeProperty, value);
    }

    /// <summary>Identifies the <see cref="PageIndex"/> dependency property.</summary>
    public static readonly DependencyProperty PageIndexProperty =
        DependencyProperty.Register(
            nameof(PageIndex), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(0, (d, e) => ((KumikoDataGrid)d).ApplyPageIndex((int)e.NewValue)));

    /// <summary>
    /// The page shown, from 0. Values past the last page show the last one; an index set before the items arrive is used once
    /// they do. The pager, the keyboard and the grid (a sort or a filter goes back to the first page) change it, so bind it
    /// two-way. While a server page loads it is already the page asked for.
    /// </summary>
    public int PageIndex
    {
        get => (int)GetValue(PageIndexProperty);
        set => SetValue(PageIndexProperty, value);
    }

    /// <summary>Identifies the <see cref="PageSizeOptions"/> dependency property.</summary>
    public static readonly DependencyProperty PageSizeOptionsProperty =
        DependencyProperty.Register(
            nameof(PageSizeOptions), typeof(IReadOnlyList<int>), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d).ApplyPageSizeOptions((IReadOnlyList<int>?)e.NewValue)));

    /// <summary>
    /// The page sizes the pager's menu offers, each at least 1. Null (the default) offers 10, 25, 50 and 100; a list with
    /// fewer than two entries hides the menu.
    /// </summary>
    public IReadOnlyList<int>? PageSizeOptions
    {
        get => (IReadOnlyList<int>?)GetValue(PageSizeOptionsProperty);
        set => SetValue(PageSizeOptionsProperty, value);
    }

    /// <summary>Identifies the <see cref="PagerPosition"/> dependency property.</summary>
    public static readonly DependencyProperty PagerPositionProperty =
        DependencyProperty.Register(
            nameof(PagerPosition), typeof(KumikoPagerPosition), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoPagerPosition.Bottom, (d, e) => ((KumikoDataGrid)d)._dataSource.Paging.Position = (KumikoPagerPosition)e.NewValue));

    /// <summary>
    /// Where the drawn pager is: <see cref="KumikoPagerPosition.Bottom"/> (the default), or
    /// <see cref="KumikoPagerPosition.None"/> for an app with its own pager over <see cref="KumikoSource.Paging"/>.
    /// </summary>
    public KumikoPagerPosition PagerPosition
    {
        get => (KumikoPagerPosition)GetValue(PagerPositionProperty);
        set => SetValue(PagerPositionProperty, value);
    }

    /// <summary>Identifies the <see cref="PageCount"/> dependency property. Read-only: the grid sets it.</summary>
    public static readonly DependencyProperty PageCountProperty =
        DependencyProperty.Register(nameof(PageCount), typeof(int), typeof(KumikoDataGrid), new PropertyMetadata(0));

    /// <summary>How many pages there are; -1 while a server has not told its total. 0 without rows. Read-only.</summary>
    public int PageCount => (int)GetValue(PageCountProperty);

    /// <summary>Identifies the <see cref="TotalItemCount"/> dependency property. Read-only: the grid sets it.</summary>
    public static readonly DependencyProperty TotalItemCountProperty =
        DependencyProperty.Register(nameof(TotalItemCount), typeof(int), typeof(KumikoDataGrid), new PropertyMetadata(0));

    /// <summary>How many items all pages have together, after the filter; -1 while a server has not told. Read-only.</summary>
    public int TotalItemCount => (int)GetValue(TotalItemCountProperty);

    /// <summary>Identifies the <see cref="IsPageLoading"/> dependency property. Read-only: the grid sets it.</summary>
    public static readonly DependencyProperty IsPageLoadingProperty =
        DependencyProperty.Register(nameof(IsPageLoading), typeof(bool), typeof(KumikoDataGrid), new PropertyMetadata(false));

    /// <summary>Whether a page is being loaded from the <see cref="RemoteSource"/>. Read-only.</summary>
    public bool IsPageLoading => (bool)GetValue(IsPageLoadingProperty);

    /// <summary>Identifies the <see cref="PageChangedCommand"/> dependency property.</summary>
    public static readonly DependencyProperty PageChangedCommandProperty =
        DependencyProperty.Register(
            nameof(PageChangedCommand), typeof(ICommand), typeof(KumikoDataGrid),
            new PropertyMetadata(null));

    /// <summary>
    /// Executed with the page index (from 0) when another page is shown, after <see cref="PageChanged"/>.
    /// </summary>
    public ICommand? PageChangedCommand
    {
        get => (ICommand?)GetValue(PageChangedCommandProperty);
        set => SetValue(PageChangedCommandProperty, value);
    }

    // ── Events and methods ──

    /// <summary>Raised before the page changes; a handler can keep it with <see cref="KumikoPageChangingEventArgs.Cancel"/>. The sender is the grid.</summary>
    public event EventHandler<KumikoPageChangingEventArgs>? PageChanging;

    /// <summary>Raised when another page is shown, with its rows in place (a server's page: once it arrived). The sender is the grid.</summary>
    public event EventHandler<KumikoPageChangedEventArgs>? PageChanged;

    /// <summary>
    /// Raised when a page could not be loaded; the rows on screen stay and the pager offers a retry. A handler can set
    /// <see cref="KumikoPageLoadFailedEventArgs.ErrorText"/>, which the pager shows. The sender is the grid.
    /// </summary>
    public event EventHandler<KumikoPageLoadFailedEventArgs>? PageLoadFailed;

    /// <summary>Shows a page; an index out of range shows the nearest one.</summary>
    /// <param name="pageIndex">The page, from 0.</param>
    /// <returns>Whether the page changes; false also when a handler or an invalid edit kept it.</returns>
    public bool GoToPage(int pageIndex) => _dataSource.Paging.GoToPage(pageIndex);

    /// <summary>Shows the next page.</summary>
    /// <returns>Whether the page changes; false on the last page.</returns>
    public bool NextPage() => _dataSource.Paging.GoToNext();

    /// <summary>Shows the previous page.</summary>
    /// <returns>Whether the page changes; false on the first page.</returns>
    public bool PreviousPage() => _dataSource.Paging.GoToPrevious();

    // ── To and from the pager ──

    // The quiet path: properties are set in any order by markup, so paging over an IncrementalSource does not throw here.
    private void ApplyPageSize(int value)
    {
        if (_pushingPageState) return;
        _dataSource.Paging.SetPageSize(Math.Max(0, value));
        PushPageState(); // a handler may have refused it
    }

    private void ApplyPageIndex(int value)
    {
        if (_pushingPageState) return;
        _dataSource.Paging.GoToPage(value);
        PushPageState(); // clamped, or refused
    }

    private void ApplyPageSizeOptions(IReadOnlyList<int>? value) =>
        _dataSource.Paging.PageSizeOptions = value ?? KumikoPager.DefaultPageSizeOptions;

    private void ApplyIncrementalSource(IKumikoIncrementalSource? value)
    {
        _dataSource.IncrementalLoading.ExplicitSource = value;
        if (_dataSource.Paging.IsActive) _dataSource.Paging.WarnIfIncremental();
    }

    private void PushPageState()
    {
        var pager = _dataSource.Paging;
        bool pushing = _pushingPageState;
        _pushingPageState = true;
        try
        {
            PushPageValue(PageSizeProperty, pager.PageSize);
            PushPageValue(PageIndexProperty, pager.PageIndex);
            PushPageValue(PageCountProperty, pager.PageCount);
            PushPageValue(TotalItemCountProperty, pager.TotalItemCount);
            PushPageValue(IsPageLoadingProperty, pager.IsLoading);
        }
        finally { _pushingPageState = pushing; }
    }

    private void PushPageValue(DependencyProperty property, int value)
    {
        if ((int)GetValue(property) != value) SetValue(property, value);
    }

    private void PushPageValue(DependencyProperty property, bool value)
    {
        if ((bool)GetValue(property) != value) SetValue(property, value);
    }

    private void OnPagerStateChanged(object? sender, EventArgs e)
    {
        PushPageState();
        Invalidate();
    }

    private void OnPagerPageChanging(object? sender, KumikoPageChangingEventArgs e) => PageChanging?.Invoke(this, e);

    private void OnPagerPageChanged(object? sender, KumikoPageChangedEventArgs e)
    {
        PageChanged?.Invoke(this, e);
        if (PageChangedCommand is { } command && command.CanExecute(e.PageIndex)) command.Execute(e.PageIndex);
        // A server's page is announced when its load ends (OnRemoteStateChanged).
        if (_dataSource.Paging.Mode == KumikoPagingMode.Client) AnnouncePage();
    }

    private void OnPagerPageLoadFailed(object? sender, KumikoPageLoadFailedEventArgs e) => PageLoadFailed?.Invoke(this, e);

    private void AnnouncePage()
    {
        if (KumikoAnnouncements.PageChanged(_dataSource.Strings, _dataSource.Paging, _dataSource.Culture) is { } message)
            Announce(message, important: true);
    }
}
