namespace KumikoUI.Core.Data;

/// <summary>How <see cref="KumikoPager"/> pages the rows. Derived from what is set, never assigned.</summary>
public enum KumikoPagingMode
{
    /// <summary>Paging is off (<see cref="KumikoPager.PageSize"/> is 0): the view shows every row.</summary>
    None,

    /// <summary>Every item is in memory: the grid filters and sorts all of them and shows one page of the result.</summary>
    Client,

    /// <summary>A <see cref="IKumikoRemoteSource"/> loads one page at a time.</summary>
    Server,
}

/// <summary>What <see cref="KumikoPager"/> is doing.</summary>
public enum KumikoPagerState
{
    /// <summary>The requested page is shown.</summary>
    Idle,

    /// <summary>The requested page is loading (server paging); the rows of the previous page stay on screen.</summary>
    Loading,

    /// <summary>The requested page could not be loaded; the rows of the previous page stay on screen.</summary>
    Failed,
}

/// <summary>Why a page changes (<see cref="KumikoPageChangingEventArgs.Reason"/>).</summary>
public enum KumikoPageChangeReason
{
    /// <summary>The user used the drawn pager or a paging shortcut.</summary>
    User,

    /// <summary>Code changed the page.</summary>
    Programmatic,

    /// <summary>The sort or the filter changed, which goes back to the first page.</summary>
    QueryChanged,

    /// <summary>The page size changed; the new page is the one that holds the first row of the old one.</summary>
    PageSizeChanged,

    /// <summary>
    /// The items were replaced, or the rows now end before the page. Only <see cref="KumikoPager.PageChanged"/> reports it:
    /// it cannot be canceled.
    /// </summary>
    RowsChanged,
}

/// <summary>Where the grid draws its pager.</summary>
public enum KumikoPagerPosition
{
    /// <summary>No pager is drawn: the app shows its own, bound to the grid's paging properties.</summary>
    None,

    /// <summary>A bar at the bottom of the grid, below the rows and the summary footer.</summary>
    Bottom,
}

/// <summary>Data for <see cref="KumikoPager.PageChanging"/>, raised before the page changes.</summary>
public sealed class KumikoPageChangingEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="oldPageIndex">The zero-based page being left.</param>
    /// <param name="newPageIndex">The zero-based page asked for.</param>
    /// <param name="reason">Why the page changes.</param>
    public KumikoPageChangingEventArgs(int oldPageIndex, int newPageIndex, KumikoPageChangeReason reason)
    {
        OldPageIndex = oldPageIndex;
        NewPageIndex = newPageIndex;
        Reason = reason;
    }

    /// <summary>The zero-based page being left.</summary>
    public int OldPageIndex { get; }

    /// <summary>The zero-based page asked for.</summary>
    public int NewPageIndex { get; }

    /// <summary>Why the page changes.</summary>
    public KumikoPageChangeReason Reason { get; }

    /// <summary>Set to <c>true</c> to stay on the current page.</summary>
    public bool Cancel { get; set; }
}

/// <summary>Data for <see cref="KumikoPager.PageChanged"/>, raised when another page is shown.</summary>
public sealed class KumikoPageChangedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="pageIndex">The zero-based page now shown.</param>
    /// <param name="pageCount">The number of pages, or -1 when unknown.</param>
    /// <param name="rowsOnPage">The number of rows on the page.</param>
    /// <param name="oldPageIndex">The zero-based page shown before.</param>
    /// <param name="reason">Why the page changed.</param>
    public KumikoPageChangedEventArgs(int pageIndex, int pageCount, int rowsOnPage, int oldPageIndex, KumikoPageChangeReason reason)
    {
        OldPageIndex = oldPageIndex;
        Reason = reason;
        PageIndex = pageIndex;
        PageCount = pageCount;
        RowsOnPage = rowsOnPage;
    }

    /// <summary>The zero-based page shown before.</summary>
    public int OldPageIndex { get; }

    /// <summary>Why the page changed: the last reason, when several changes led to the page now shown.</summary>
    public KumikoPageChangeReason Reason { get; }

    /// <summary>The zero-based page now shown.</summary>
    public int PageIndex { get; }

    /// <summary>The number of pages, or -1 when the server gave no total.</summary>
    public int PageCount { get; }

    /// <summary>The number of items on the page (the rows of collapsed groups included).</summary>
    public int RowsOnPage { get; }
}

/// <summary>Data for <see cref="KumikoPager.PageLoadFailed"/>.</summary>
public sealed class KumikoPageLoadFailedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="pageIndex">The zero-based page that could not be loaded.</param>
    /// <param name="error">What the source threw.</param>
    /// <param name="errorText">The initial <see cref="ErrorText"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="error"/> is null.</exception>
    public KumikoPageLoadFailedEventArgs(int pageIndex, Exception error, string? errorText = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        PageIndex = pageIndex;
        Error = error;
        ErrorText = errorText;
    }

    /// <summary>The zero-based page that could not be loaded.</summary>
    public int PageIndex { get; }

    /// <summary>What the source threw.</summary>
    public Exception Error { get; }

    /// <summary>
    /// The message the pager shows; null (the default) shows <see cref="Models.KumikoStrings.PagerLoadFailed"/>.
    /// </summary>
    public string? ErrorText { get; set; }
}
