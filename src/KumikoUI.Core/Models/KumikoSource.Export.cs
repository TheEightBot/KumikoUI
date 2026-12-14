using System.Collections;
using KumikoUI.Core.Export;

namespace KumikoUI.Core.Models;

// Export (#323): the view an export snapshot is taken from. The snapshot copies what it needs right away, on the
// source's thread, so the view returned here is never kept.
public partial class KumikoSource
{
    /// <summary>The key text of the group of <paramref name="description"/> that <paramref name="item"/> belongs to.</summary>
    internal string GetGroupKeyText(GroupDescription description, object item) =>
        ComputeGroupKey(description, FindColumnByValueName(description.PropertyName), item).DisplayText;

    /// <summary>
    /// The view an export of <paramref name="rows"/> in <paramref name="layout"/> reads: the published view when it
    /// already is what the export needs, otherwise a view built on the side (the live view is not touched) with every
    /// group expanded and, for <see cref="KumikoExportGroupLayout.None"/>, without grouping. For
    /// <see cref="KumikoExportRows.All"/> the view is null and <paramref name="allItems"/> is the bound collection.
    /// </summary>
    internal ViewSnapshot? CaptureExportView(KumikoExportRows rows, KumikoExportGroupLayout layout, out IList? allItems)
    {
        VerifyAccess();
        EnsureView();
        allItems = null;
        if (rows == KumikoExportRows.All || IsVirtualActive) // with a virtual source, the rows loaded so far (#360)
        {
            allItems = ReadItems; // the view's copy while other threads may change the collection (#410)
            return null;
        }

        var live = _view;
        if (rows == KumikoExportRows.Visible || live.FlatView == null && live.AllIndices == null) return live;

        if (live.Tree != null) return CaptureTreeExportView(live);

        // Under client paging (#345) the live view holds one page, and an export of the filtered rows covers all pages.
        // Grouping is active. The flat view hides the rows of collapsed groups, so use it only when nothing is
        // collapsed and the layout keeps the groups.
        if (live.AllIndices == null && layout != KumikoExportGroupLayout.None && live.Groups.All(g => g.IsExpanded)) return live;

        var items = ReadItems; // the view's copy while other threads may change the collection (#410)
        return ViewBuilder.Build(
            CaptureBuildSettings(items, itemsAreCopy: !ReferenceEquals(items, _sourceItems), forWorker: false,
                forceExpanded: true, noGroups: layout == KumikoExportGroupLayout.None, noPaging: true),
            reuse: null, CancellationToken.None);
    }
}
