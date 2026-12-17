namespace KumikoUI.Core.Models;

/// <summary>The texts of the pager (#345): its buttons, its labels and the announcement of a page change.</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The accessible name of the pager. Default: "Pagination".</summary>
    public string PagerLabel { get; init; } = "Pagination";

    /// <summary>The accessible name of the first-page button. Default: "First page".</summary>
    public string PagerFirst { get; init; } = "First page";

    /// <summary>The accessible name of the previous-page button. Default: "Previous page".</summary>
    public string PagerPrevious { get; init; } = "Previous page";

    /// <summary>The accessible name of the next-page button. Default: "Next page".</summary>
    public string PagerNext { get; init; } = "Next page";

    /// <summary>The accessible name of the last-page button. Default: "Last page".</summary>
    public string PagerLast { get; init; } = "Last page";

    /// <summary>A page by its number, <c>{0}</c>: the accessible name of a page button, and the label when the number of pages is unknown. Default: "Page {0}".</summary>
    public string PagerPage { get; init; } = "Page {0}";

    /// <summary>The label of a narrow pager. <c>{0}</c> is the page, <c>{1}</c> the number of pages. Default: "Page {0} of {1}".</summary>
    public string PagerPageOf { get; init; } = "Page {0} of {1}";

    /// <summary>The rows on the page: <c>{0}</c> the first, <c>{1}</c> the last, <c>{2}</c> the number of rows on all pages. Default: "{0}-{1} of {2}".</summary>
    public string PagerRows { get; init; } = "{0}-{1} of {2}";

    /// <summary>The rows on the page when the total is unknown: <c>{0}</c> the first, <c>{1}</c> the last. Default: "{0}-{1}".</summary>
    public string PagerRowsUnknownTotal { get; init; } = "{0}-{1}";

    /// <summary>The label of the page-size picker. Default: "Rows per page".</summary>
    public string PagerPageSize { get; init; } = "Rows per page";

    /// <summary>The message on the pager when a page could not be loaded and the app gave none. Default: "Could not load the page.".</summary>
    public string PagerLoadFailed { get; init; } = "Could not load the page.";

    /// <summary>The button that loads a failed page again. Default: "Retry".</summary>
    public string PagerRetry { get; init; } = "Retry";

    /// <summary>The note below a filter popup's value list when it only has the values of the rows loaded from a server. Default: "Showing values on this page".</summary>
    public string FilterPageValuesOnly { get; init; } = "Showing values on this page";

    /// <summary>
    /// The announcement of a page change: <c>{0}</c> the page, <c>{1}</c> the number of pages, <c>{2}</c> the first row and
    /// <c>{3}</c> the last. Default: "Page {0} of {1}, rows {2} to {3}.".
    /// </summary>
    public string AnnouncePageChanged { get; init; } = "Page {0} of {1}, rows {2} to {3}.";

    /// <summary>
    /// The announcement of a page change when the number of pages is unknown: <c>{0}</c> the page, <c>{1}</c> the first
    /// row and <c>{2}</c> the last. Default: "Page {0}, rows {1} to {2}.".
    /// </summary>
    public string AnnouncePageChangedUnknownTotal { get; init; } = "Page {0}, rows {1} to {2}.";
}
