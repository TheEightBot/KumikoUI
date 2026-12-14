using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>The kind of problem a <see cref="KumikoHierarchySource"/> found in the data.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoHierarchyIssueKind
{
    /// <summary>A parent-id item names a parent id that no item has. The item is shown as a root.</summary>
    Orphan,

    /// <summary>
    /// The item is its own ancestor. For a parent-id binding the item is shown as a root, which breaks the
    /// cycle; for a child-collection binding the repeated occurrence is left out.
    /// </summary>
    Cycle,

    /// <summary>
    /// A child-collection binding met the same item a second time, outside its own ancestors. The second
    /// occurrence is left out.
    /// </summary>
    DuplicateItem,

    /// <summary>
    /// A parent-id item has the same id as an earlier item. It is shown, but children name the earlier item
    /// as their parent.
    /// </summary>
    DuplicateId,
}

/// <summary>A problem found while building the hierarchy; the build always finishes.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoHierarchyIssue
{
    internal KumikoHierarchyIssue(KumikoHierarchyIssueKind kind, object dataItem, KumikoHierarchyNode? owner)
    {
        Kind = kind;
        DataItem = dataItem;
        Owner = owner;
    }

    /// <summary>What was wrong.</summary>
    public KumikoHierarchyIssueKind Kind { get; }

    /// <summary>The item the problem is about.</summary>
    public object DataItem { get; }

    /// <summary>The node whose children were being read when the problem was found (null at the roots).</summary>
    internal KumikoHierarchyNode? Owner { get; }

    /// <summary>Returns the kind and item.</summary>
    /// <returns>A short description.</returns>
    public override string ToString() => $"{Kind}: {DataItem}";
}
