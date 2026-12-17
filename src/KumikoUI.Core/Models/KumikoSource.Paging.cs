using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

// Paging (#345): the pager's state machine is KumikoPager; this file slices the published view for client paging and
// answers the pager's questions about it. The slice itself is a stage of the view build (ViewBuilder.Paging.cs).
public partial class KumikoSource
{
    private KumikoPager? _paging;

    /// <summary>
    /// The paging state: set <see cref="KumikoPager.PageSize"/> to show the rows in pages. Never null; off by default.
    /// </summary>
    public KumikoPager Paging => _paging ??= new KumikoPager(this);

    /// <summary>The pager when one was created, else null.</summary>
    internal KumikoPager? PagingOrNull => _paging;

    /// <summary>Whether paging is on, in memory or from a server.</summary>
    internal bool IsPagingActive => _paging?.IsActive == true;

    /// <summary>
    /// Whether the user can put rows in another order at all: not those of a page (#345), of a virtual source (#360) or of a
    /// hierarchy (#461). Their strip shows no drag handles then; it still selects rows.
    /// </summary>
    internal bool CanDragRows => !IsPagingActive && !IsVirtualActive && !IsTree;

    /// <summary>Whether the rows are, or are about to be, a page of the items in memory.</summary>
    private bool IsClientPaged => _view.AllIndices != null || _paging is { IsActive: true } && !IsRemoteActive;

    /// <summary>How many rows all pages hold (every row of the view without paging).</summary>
    internal int PagedItemCount
    {
        get
        {
            EnsureView();
            return (_view.AllIndices ?? _view.ViewIndices).Count;
        }
    }

    /// <summary>How many items the page shown holds, the rows of collapsed groups included.</summary>
    internal int PageItemCount
    {
        get
        {
            EnsureView();
            return _view.AllIndices != null ? _view.PageRowCount : _view.ViewIndices.Count;
        }
    }

    /// <summary>How many rows come before the page shown (client paging).</summary>
    internal int ViewPageStart
    {
        get
        {
            EnsureView();
            return _view.PageIndex * _view.PageSize;
        }
    }

    /// <summary>The culture texts are formatted in: <see cref="Culture"/>, or the current one.</summary>
    internal System.Globalization.CultureInfo CultureOrCurrent => Culture ?? System.Globalization.CultureInfo.CurrentCulture;

    internal void VerifyOwnerThread() => VerifyAccess();

    /// <summary>Paging was turned on or off: build the view again.</summary>
    internal void RequestPagingRebuild()
    {
        if (!_disposed) RequestRebuild();
    }

    /// <summary>
    /// Show the pager's page: cut it from the filtered and sorted rows the view already has, at once even where other
    /// rebuilds run in the background, and raise one structural change.
    /// </summary>
    internal void Repage()
    {
        VerifyAccess();
        if (_disposed) return;
        if (_viewStale)
        {
            EnsureView(); // builds the page asked for; the open batch raises its notification
            return;
        }
        SlicePublishedView();
        if (_updateDepth > 0)
        {
            _pendingStructural = true;
            return;
        }
        if (_viewChanged != null)
        {
            var newRowKeys = GetRowKeys();
            RaiseStructural(newRowKeys, KumikoViewChangedEventArgs.Rebuild(_rowKeys!, newRowKeys));
        }
        _paging?.Notify();
    }

    private void SlicePublishedView()
    {
        var view = _view;
        // A rebuild that is still to come may have changed the summaries; then compute them all from what is there.
        bool allSummaries = IsViewUpdatePending || _pendingRebuild || _pendingSummaries;
        ViewBuilder.Repage(view, CaptureBuildSettings(view.Items, view.ItemsAreCopy, forWorker: false), allSummaries);
        ViewVersion++;
        InvalidateCellText();
        _rowLayout?.OnViewRebuilt();
        SyncPage();
    }

    /// <summary>
    /// A view was published: cut it again when it was built for another page than the pager now wants (a background
    /// build), and tell the pager which page there really is.
    /// </summary>
    private void SyncPage()
    {
        if (_paging is not { IsActive: true } pager || IsRemoteActive || _disposed) return;
        if (_view.PageSize != pager.PageSize || _view.RequestedPageIndex != pager.RequestedIndex)
        {
            SlicePublishedView(); // comes back here once, with the right page
            return;
        }
        pager.OnViewPublished(_view.PageIndex, (_view.AllIndices ?? _view.ViewIndices).Count);
        _view.RequestedPageIndex = pager.RequestedIndex;
    }

    /// <summary>The position of <paramref name="item"/> in the filtered and sorted rows of every page, or -1.</summary>
    internal int PositionOfItem(object item)
    {
        EnsureView();
        var all = _view.AllIndices ?? _view.ViewIndices;
        for (int i = 0; i < all.Count; i++)
            if (RowKeyComparer.Instance.Equals(_view.Items[all[i]], item)) return i;
        return -1;
    }

    /// <summary>With client paging, go to the page <paramref name="item"/> is on.</summary>
    private void GoToPageOf(object item)
    {
        if (_paging is not { Mode: KumikoPagingMode.Client } pager || IndexOfItem(item) >= 0) return;
        int page = pager.PageOf(item);
        if (page >= 0) pager.GoToPage(page);
    }

    /// <summary>
    /// Compute the summaries that cover only the page again after an item's <paramref name="changed"/> property changed.
    /// A page is small, so nothing is updated in place.
    /// </summary>
    private void UpdatePageSummaries(string changed)
    {
        var view = _view;
        if (view.PageAggregates.Count == 0 || _pendingRebuild || _pendingSummaries) return;
        bool affected = false;
        foreach (var aggregate in view.PageAggregates.Values)
            affected |= aggregate.DependsOnValues && NameAffected(aggregate.PropertyName, changed);
        if (!affected) return;
        if (_updateDepth > 0)
        {
            _pendingSummaries = true;
            return;
        }
        ViewBuilder.ComputeTableSummaries(view, CaptureBuildSettings(view.Items, view.ItemsAreCopy, forWorker: false),
            CancellationToken.None, pageOnly: true);
    }
}
