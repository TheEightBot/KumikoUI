using System.Runtime.InteropServices;

namespace KumikoUI.Core.Models;

// Client paging (#345): after the filter and the sort, the view keeps the whole list of source indices and shows one
// page of it, with the pinned rows (#356) around it on every page. Grouping, the row lookups and the Page-scope summaries then work on the page, so a page change costs a
// page, not the source.
internal sealed partial class ViewBuilder
{
    /// <summary>Keep the filtered and sorted rows aside and show the requested page of them.</summary>
    private void Page() => Slice(_view, _s.PageIndex, _s.PageSize);

    private static void Slice(ViewSnapshot view, int pageIndex, int pageSize)
    {
        bool paged = view.AllIndices != null;
        var all = view.AllIndices ?? view.ViewIndices;
        int pageCount = (int)(((long)all.Count + pageSize - 1) / pageSize);
        int page = Math.Clamp(pageIndex, 0, Math.Max(0, pageCount - 1));
        int start = (int)Math.Min(all.Count, (long)page * pageSize);
        int count = Math.Min(pageSize, all.Count - start);

        var slice = paged ? view.ViewIndices : new List<int>(count);
        slice.Clear();
        slice.AddRange(CollectionsMarshal.AsSpan(all).Slice(start, count));
        view.AllIndices = all;
        view.ViewIndices = slice;
        view.PageRowCount = count;
        view.PageSize = pageSize;
        view.PageIndex = page;
        view.RequestedPageIndex = pageIndex;
    }

    /// <summary>
    /// Show another page of an already filtered and sorted view: cut the page, group it and compute its summaries.
    /// <paramref name="allSummaries"/> computes the summaries over every row again too (their settings may have changed);
    /// otherwise they are kept, as they do not depend on the page.
    /// </summary>
    public static void Repage(ViewSnapshot view, ViewBuildSettings settings, bool allSummaries)
    {
        view.ResetRows();
        Slice(view, settings.PageIndex, settings.PageSize);
        var builder = new ViewBuilder(settings, view, CancellationToken.None);
        if (settings.Groups.Length > 0) builder.Group();
        else builder.SplicePinnedRows();
        ComputeTableSummaries(view, settings, CancellationToken.None, pageOnly: !allSummaries);
    }
}
