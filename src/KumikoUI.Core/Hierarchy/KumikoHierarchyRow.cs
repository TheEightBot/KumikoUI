using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// A data row in the flattened view of a <see cref="KumikoHierarchySource"/>: the item, its level, and
/// whether it has children and is expanded. The values are read live from <see cref="Node"/>.
/// </summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoHierarchyRow : IEquatable<KumikoHierarchyRow>
{
    internal KumikoHierarchyRow(KumikoHierarchyNode node) => Node = node;

    /// <summary>The tree node the row shows, or null for a default row.</summary>
    public KumikoHierarchyNode? Node { get; }

    /// <summary>The data item, or null for a default row.</summary>
    public object? DataItem => Node?.DataItem;

    /// <summary>The depth of the row: 0 for a root.</summary>
    public int Level => Node?.Level ?? 0;

    /// <summary>Whether the row has children it can show when expanded.</summary>
    public bool HasChildren => Node?.HasChildren ?? false;

    /// <summary>Whether the row's children follow it in the flattened view.</summary>
    public bool IsExpanded => Node?.IsExpanded ?? false;

    /// <summary>Whether both rows show the same node.</summary>
    /// <param name="other">The row to compare with.</param>
    /// <returns>True when the nodes are the same instance.</returns>
    public bool Equals(KumikoHierarchyRow other) => ReferenceEquals(Node, other.Node);

    /// <summary>Whether <paramref name="obj"/> is a row showing the same node.</summary>
    /// <param name="obj">The object to compare with.</param>
    /// <returns>True when <paramref name="obj"/> is an equal row.</returns>
    public override bool Equals(object? obj) => obj is KumikoHierarchyRow other && Equals(other);

    /// <summary>A hash code of the node reference.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => Node is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Node);

    /// <summary>Whether two rows show the same node.</summary>
    /// <param name="left">The first row.</param>
    /// <param name="right">The second row.</param>
    /// <returns>True when they are equal.</returns>
    public static bool operator ==(KumikoHierarchyRow left, KumikoHierarchyRow right) => left.Equals(right);

    /// <summary>Whether two rows show different nodes.</summary>
    /// <param name="left">The first row.</param>
    /// <param name="right">The second row.</param>
    /// <returns>True when they differ.</returns>
    public static bool operator !=(KumikoHierarchyRow left, KumikoHierarchyRow right) => !left.Equals(right);
}
