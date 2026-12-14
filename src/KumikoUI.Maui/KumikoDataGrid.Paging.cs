using System.Windows.Input;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Paging (#345): the rows are one page of the items, or of a server's rows, with a pager drawn below them. The state
/// machine is Core's <see cref="KumikoPager"/> (<see cref="KumikoSource.Paging"/>); this file maps the bindable
/// properties onto it and announces the pages. Same names and defaults as the Uno grid.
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

    /// <summary>Bindable property for <see cref="PageSize"/>.</summary>
    public static readonly BindableProperty PageSizeProperty = BindableProperty.Create(
        nameof(PageSize), typeof(int), typeof(KumikoDataGrid), 0, BindingMode.TwoWay,
        validateValue: (_, v) => (int)v >= 0,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b).ApplyPageSize((int)n));

    /// <summary>
    /// How many items a page has; 0 (the default) turns paging off. With an <see cref="ItemsSource"/> the grid shows one
    /// page of the filtered and sorted items; with a <see cref="RemoteSource"/> it asks the server for one page at a time.
    /// Paging excludes incremental loading: while the page size is above 0 nothing loads more (the first time, a trace
    /// message says so). The pager's page-size menu changes it, so bind it two-way. Negative values are refused.
    /// </summary>
    public int PageSize
    {
        get => (int)GetValue(PageSizeProperty);
        set => SetValue(PageSizeProperty, value);
    }

    /// <summary>Bindable property for <see cref="PageIndex"/>.</summary>
    public static readonly BindableProperty PageIndexProperty = BindableProperty.Create(
        nameof(PageIndex), typeof(int), typeof(KumikoDataGrid), 0, BindingMode.TwoWay,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b).ApplyPageIndex((int)n));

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

    /// <summary>Bindable property for <see cref="PageSizeOptions"/>.</summary>
    public static readonly BindableProperty PageSizeOptionsProperty = BindableProperty.Create(
        nameof(PageSizeOptions), typeof(IReadOnlyList<int>), typeof(KumikoDataGrid),
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b).ApplyPageSizeOptions((IReadOnlyList<int>?)n));

    /// <summary>
    /// The page sizes the pager's menu offers, each at least 1. Null (the default) offers 10, 25, 50 and 100; a list with
    /// fewer than two entries hides the menu.
    /// </summary>
    public IReadOnlyList<int>? PageSizeOptions
    {
        get => (IReadOnlyList<int>?)GetValue(PageSizeOptionsProperty);
        set => SetValue(PageSizeOptionsProperty, value);
    }

    /// <summary>Bindable property for <see cref="PagerPosition"/>.</summary>
    public static readonly BindableProperty PagerPositionProperty = BindableProperty.Create(
        nameof(PagerPosition), typeof(KumikoPagerPosition), typeof(KumikoDataGrid), KumikoPagerPosition.Bottom,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._dataSource.Paging.Position = (KumikoPagerPosition)n);

    /// <summary>
    /// Where the drawn pager is: <see cref="KumikoPagerPosition.Bottom"/> (the default), or
    /// <see cref="KumikoPagerPosition.None"/> for an app with its own pager over <see cref="KumikoSource.Paging"/>.
    /// </summary>
    public KumikoPagerPosition PagerPosition
    {
        get => (KumikoPagerPosition)GetValue(PagerPositionProperty);
        set => SetValue(PagerPositionProperty, value);
    }

    private static readonly BindablePropertyKey PageCountPropertyKey = BindableProperty.CreateReadOnly(
        nameof(PageCount), typeof(int), typeof(KumikoDataGrid), 0);

    /// <summary>Bindable property for <see cref="PageCount"/>. Read-only: the grid sets it.</summary>
    public static readonly BindableProperty PageCountProperty = PageCountPropertyKey.BindableProperty;

    /// <summary>How many pages there are; -1 while a server has not told its total. 0 without rows. Read-only.</summary>
    public int PageCount => (int)GetValue(PageCountProperty);

    private static readonly BindablePropertyKey TotalItemCountPropertyKey = BindableProperty.CreateReadOnly(
        nameof(TotalItemCount), typeof(int), typeof(KumikoDataGrid), 0);

    /// <summary>Bindable property for <see cref="TotalItemCount"/>. Read-only: the grid sets it.</summary>
    public static readonly BindableProperty TotalItemCountProperty = TotalItemCountPropertyKey.BindableProperty;

    /// <summary>How many items all pages have together, after the filter; -1 while a server has not told. Read-only.</summary>
    public int TotalItemCount => (int)GetValue(TotalItemCountProperty);

    private static readonly BindablePropertyKey IsPageLoadingPropertyKey = BindableProperty.CreateReadOnly(
        nameof(IsPageLoading), typeof(bool), typeof(KumikoDataGrid), false);

    /// <summary>Bindable property for <see cref="IsPageLoading"/>. Read-only: the grid sets it.</summary>
    public static readonly BindableProperty IsPageLoadingProperty = IsPageLoadingPropertyKey.BindableProperty;

    /// <summary>Whether a page is being loaded from the <see cref="RemoteSource"/>. Read-only.</summary>
    public bool IsPageLoading => (bool)GetValue(IsPageLoadingProperty);

    /// <summary>Bindable property for <see cref="PageChangedCommand"/>.</summary>
    public static readonly BindableProperty PageChangedCommandProperty = BindableProperty.Create(
        nameof(PageChangedCommand), typeof(ICommand), typeof(KumikoDataGrid));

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
            if (PageCount != pager.PageCount) SetValue(PageCountPropertyKey, pager.PageCount);
            if (TotalItemCount != pager.TotalItemCount) SetValue(TotalItemCountPropertyKey, pager.TotalItemCount);
            if (IsPageLoading != pager.IsLoading) SetValue(IsPageLoadingPropertyKey, pager.IsLoading);
        }
        finally { _pushingPageState = pushing; }
    }

    private void PushPageValue(BindableProperty property, int value)
    {
        if ((int)GetValue(property) != value) SetValue(property, value);
    }

    private void OnPagerStateChanged(object? sender, EventArgs e)
    {
        PushPageState();
        InvalidateSurface();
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
            Announce(message);
    }
}
