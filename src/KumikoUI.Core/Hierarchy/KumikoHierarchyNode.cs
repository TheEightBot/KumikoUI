using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// One item in the read-only tree view of a <see cref="KumikoHierarchySource"/>: its place in the
/// hierarchy, its sorted and filtered children, and its expansion state.
/// </summary>
/// <remarks>
/// Nodes belong to the source and change only on its thread. A node that is removed from the
/// hierarchy keeps its last values and has a <see cref="RowIndex"/> of -1.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoHierarchyNode
{
    internal KumikoHierarchyNode(object dataItem, object key, KumikoHierarchyNode? parent, int ordinal)
    {
        DataItem = dataItem;
        Key = key;
        Parent = parent;
        Level = parent is null ? 0 : parent.Level + 1;
        Ordinal = ordinal;
    }

    /// <summary>The data item.</summary>
    public object DataItem { get; }

    /// <summary>The parent node, or null for a root.</summary>
    public KumikoHierarchyNode? Parent { get; internal set; }

    /// <summary>The depth of the node: 0 for a root, 1 for its children, and so on.</summary>
    public int Level { get; internal set; }

    /// <summary>
    /// The children that pass the filter (or have a descendant that does), sorted by the source's
    /// comparer within this sibling set. Empty when the node has none.
    /// </summary>
    public IReadOnlyList<KumikoHierarchyNode> Children =>
        (IReadOnlyList<KumikoHierarchyNode>?)VisibleChildren ?? Array.Empty<KumikoHierarchyNode>();

    /// <summary>Whether <see cref="Children"/> is not empty, so the node can be expanded.</summary>
    public bool HasChildren => VisibleChildren is { Count: > 0 };

    /// <summary>Whether the node's children are shown in the flattened rows (when its ancestors are expanded too).</summary>
    public bool IsExpanded { get; internal set; }

    /// <summary>
    /// Whether the item itself passes the source's filter. False for an ancestor that is kept only because a
    /// descendant matches. True when no filter is set.
    /// </summary>
    public bool IsMatch { get; internal set; } = true;

    /// <summary>
    /// The index of the node's row in <see cref="KumikoHierarchySource.Rows"/>, or -1 when the row is not shown
    /// (an ancestor is collapsed, the node is filtered out, or it was removed).
    /// </summary>
    public int RowIndex { get; internal set; } = -1;

    /// <summary>The key of the item (see <see cref="KumikoHierarchyBinding.GetKey"/>).</summary>
    internal object Key { get; }

    /// <summary>The position of the item in its source collection, used to keep sorting stable.</summary>
    internal int Ordinal { get; set; }

    /// <summary>The index of the item in the items of the <see cref="Models.KumikoSource"/> view the node belongs to, or -1.</summary>
    internal int ItemIndex { get; set; } = -1;

    /// <summary>
    /// What the binding read for the item when the node was built: the child collection, or the parent id. A hosted
    /// source compares it with the current value to see whether a property change moved the node.
    /// </summary>
    internal object? Relation { get; set; }

    /// <summary>Whether the node or a descendant passes the filter.</summary>
    internal bool IsVisible { get; set; } = true;

    /// <summary>Every child, sorted, including the ones the filter hides.</summary>
    internal List<KumikoHierarchyNode>? AllChildren { get; set; }

    /// <summary>The children that are visible; the same list as <see cref="AllChildren"/> when no filter is set.</summary>
    internal List<KumikoHierarchyNode>? VisibleChildren { get; set; }

    /// <summary>The child collection as read from the item, when it raises change notifications.</summary>
    internal INotifyCollectionChanged? ObservedChildren { get; set; }

    /// <summary>The handler subscribed to <see cref="ObservedChildren"/>, or null when not subscribed.</summary>
    internal NotifyCollectionChangedEventHandler? ChildrenHandler { get; set; }

    /// <summary>Whether a parent-id binding reached this node from a root (cycle detection).</summary>
    internal bool Reached { get; set; }

    /// <summary>Returns a short description of the node for debugging.</summary>
    /// <returns>The level and item.</returns>
    public override string ToString() => $"[{Level}] {DataItem}";
}
