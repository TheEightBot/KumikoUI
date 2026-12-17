using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>How a <see cref="KumikoHierarchyBinding"/> finds the children of an item.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoHierarchyShape
{
    /// <summary>
    /// The items source holds the root items, and each item exposes a collection of its children.
    /// </summary>
    ChildCollection,

    /// <summary>
    /// The items source is a flat list in which every item names the id of its parent; items with no
    /// parent id are roots.
    /// </summary>
    ParentId,
}
