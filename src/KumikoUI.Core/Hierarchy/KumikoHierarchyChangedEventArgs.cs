using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>How the flattened rows of a <see cref="KumikoHierarchySource"/> changed.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoHierarchyChangeKind
{
    /// <summary>All rows may have changed (a full rebuild, a new sort or filter, expand-all or collapse-all).</summary>
    Reset,

    /// <summary>
    /// A contiguous range changed: <see cref="KumikoHierarchyChangedEventArgs.RemovedCount"/> rows from
    /// <see cref="KumikoHierarchyChangedEventArgs.StartIndex"/> were replaced by
    /// <see cref="KumikoHierarchyChangedEventArgs.InsertedCount"/> rows. Rows before the range are unchanged; rows
    /// after it moved by the difference.
    /// </summary>
    Replace,
}

/// <summary>Describes a change to <see cref="KumikoHierarchySource.Rows"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoHierarchyChangedEventArgs : EventArgs
{
    /// <summary>Creates the arguments.</summary>
    /// <param name="kind">How the rows changed.</param>
    /// <param name="startIndex">The first changed row (0 for a reset).</param>
    /// <param name="removedCount">The number of rows removed from <paramref name="startIndex"/>.</param>
    /// <param name="insertedCount">The number of rows inserted at <paramref name="startIndex"/>.</param>
    public KumikoHierarchyChangedEventArgs(KumikoHierarchyChangeKind kind, int startIndex, int removedCount, int insertedCount)
    {
        Kind = kind;
        StartIndex = startIndex;
        RemovedCount = removedCount;
        InsertedCount = insertedCount;
    }

    /// <summary>How the rows changed.</summary>
    public KumikoHierarchyChangeKind Kind { get; }

    /// <summary>The first changed row.</summary>
    public int StartIndex { get; }

    /// <summary>The number of rows removed at <see cref="StartIndex"/> (all old rows for a reset).</summary>
    public int RemovedCount { get; }

    /// <summary>The number of rows inserted at <see cref="StartIndex"/> (all new rows for a reset).</summary>
    public int InsertedCount { get; }
}
