namespace KumikoUI.Core.Models;

/// <summary>
/// Describes a change of a source's pinned item lists (<see cref="KumikoSource.PinnedItemsChanged"/>): the lists as
/// they are now, and the items that joined or left them.
/// </summary>
public sealed class KumikoPinnedItemsChangedEventArgs : EventArgs
{
    internal KumikoPinnedItemsChangedEventArgs(IReadOnlyList<object> pinnedTop, IReadOnlyList<object> pinnedBottom,
        IReadOnlyList<object> added, IReadOnlyList<object> removed)
    {
        PinnedTop = pinnedTop;
        PinnedBottom = pinnedBottom;
        Added = added;
        Removed = removed;
    }

    /// <summary>The items pinned to the top now, in order (a copy that later changes do not touch).</summary>
    public IReadOnlyList<object> PinnedTop { get; }

    /// <summary>The items pinned to the bottom now, in order (a copy that later changes do not touch).</summary>
    public IReadOnlyList<object> PinnedBottom { get; }

    /// <summary>The items that were in neither list before. Empty when items only moved, within a list or between them.</summary>
    public IReadOnlyList<object> Added { get; }

    /// <summary>The items that are in neither list any more: unpinned, or removed from the bound collection.</summary>
    public IReadOnlyList<object> Removed { get; }
}
