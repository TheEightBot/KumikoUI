using System.Collections;
using KumikoUI.Core.Hierarchy;

namespace KumikoUI.Core.Models;

/// <summary>
/// The hierarchy a view shows (#461): the nodes behind the view's items, and, until the source adopts it, the build
/// they came from. The view's own lists hold the rest: <see cref="ViewSnapshot.FlatView"/> has one data row per shown
/// node, <see cref="ViewSnapshot.GroupOrder"/> every node the filter keeps, in display order with everything expanded,
/// and <see cref="ViewSnapshot.ViewIndices"/> the ones that match it themselves.
/// </summary>
internal sealed class TreeViewData
{
    /// <summary>The node of each of the view's items (by source index).</summary>
    public List<KumikoHierarchyNode> Nodes { get; } = new();

    /// <summary>Each item's position in <see cref="ViewSnapshot.GroupOrder"/>, or -1 for an item the filter hides.</summary>
    public int[] Positions { get; set; } = Array.Empty<int>();

    /// <summary>The build this view was made from, until it is adopted.</summary>
    public HierarchyBuilder.Result? Result { get; set; }

    /// <summary>The order within each sibling set, or null for source order.</summary>
    public IComparer<object>? Comparer { get; init; }

    /// <summary>Which items match, or null for all.</summary>
    public Predicate<object>? Filter { get; init; }

    /// <summary>The expansion state the build read.</summary>
    public int ExpansionVersion { get; init; }
}

/// <summary>Orders items by the captured sort columns, as <see cref="ViewBuilder"/> sorts flat rows: nulls first when ascending.</summary>
internal sealed class SortSpecComparer(SortSpec[] sorts) : IComparer<object>
{
    public int Compare(object? x, object? y)
    {
        foreach (var spec in sorts)
        {
            var a = x is null ? null : spec.Reader.Read(x);
            var b = y is null ? null : spec.Reader.Read(y);
            int result;
            if (a == null && b == null) result = 0;
            else if (a == null) result = -spec.Direction;
            else if (b == null) result = spec.Direction;
            else result = spec.Comparer.Compare(a, b) * spec.Direction;
            if (result != 0) return result;
        }
        return 0; // the hierarchy keeps equal siblings in source order
    }
}

// A view of a hierarchy: the hierarchy builder links, sorts and filters the nodes; this fills the view's lists.
internal sealed partial class ViewBuilder
{
    private void BuildTree(KumikoHierarchySource.HostedBuild input)
    {
        var s = _s;
        Predicate<object>? filter = s.HasFilter
            ? item => Passes(item, s.Predicate, s.Filters, s.Comparer, s.Search, s.Expression)
            : null;
        IComparer<object>? comparer = s.Sorts.Length > 0 ? new SortSpecComparer(s.Sorts) : null;
        var result = HierarchyBuilder.Build(input.Items, new HierarchyBuilder.Settings
        {
            Binding = input.Binding,
            Comparer = comparer,
            Filter = filter,
            IsExpanded = input.IsExpanded,
        }, _ct);

        _view.Tree = new TreeViewData
        {
            Result = result,
            Comparer = comparer,
            Filter = filter,
            ExpansionVersion = input.ExpansionVersion,
        };
        FillTree(_view, result.AllRoots, result.VisibleRoots, result.Rows, _ct);
    }

    /// <summary>
    /// Fill the lists of a tree view from its nodes: every node's item (hidden ones too) with its source index, the
    /// nodes the filter keeps in display order, the ones that match, and the shown rows.
    /// </summary>
    public static void FillTree(ViewSnapshot view, IReadOnlyList<KumikoHierarchyNode> allRoots,
        IReadOnlyList<KumikoHierarchyNode> visibleRoots, IReadOnlyList<KumikoHierarchyRow> rows, CancellationToken ct)
    {
        var tree = view.Tree!;
        var items = new List<object?>();
        tree.Nodes.Clear();
        int visited = 0;
        HierarchyBuilder.PreOrder(allRoots, visibleOnly: false, node =>
        {
            if ((visited++ & CheckMask) == 0) ct.ThrowIfCancellationRequested();
            node.ItemIndex = items.Count;
            items.Add(node.DataItem);
            tree.Nodes.Add(node);
        });

        var order = new List<int>(items.Count);
        var positions = new int[items.Count];
        Array.Fill(positions, -1);
        view.ViewIndices.Clear();
        HierarchyBuilder.PreOrder(visibleRoots, visibleOnly: true, node =>
        {
            positions[node.ItemIndex] = order.Count;
            order.Add(node.ItemIndex);
            if (node.IsMatch) view.ViewIndices.Add(node.ItemIndex);
        });

        view.Items = items;
        view.ItemsAreCopy = false;
        view.GroupOrder = order.ToArray();
        view.SourceIndexByItem = null;
        view.RowKeyIndex = null;
        tree.Positions = positions;
        FillTreeRows(view, rows);
    }

    /// <summary>Fill the shown rows of a tree view.</summary>
    public static void FillTreeRows(ViewSnapshot view, IReadOnlyList<KumikoHierarchyRow> rows)
    {
        var flat = view.FlatViewBuffer;
        flat.Clear();
        flat.EnsureCapacity(rows.Count);
        for (int i = 0; i < rows.Count; i++)
            flat.Add(FlatViewRow.Data(rows[i].Node!.ItemIndex));
        view.FlatView = flat;
        view.RowKeyIndex = null;
    }
}
