namespace KumikoUI.Core.Models;

/// <summary>
/// Where an item is pinned (<see cref="KumikoSource.Pin"/>, <see cref="KumikoSource.PinnedItemSelector"/>): its row
/// stays on screen whatever the sort, the filter and the scroll position.
/// </summary>
public enum KumikoPinPosition
{
    /// <summary>Not pinned: the row is sorted, grouped, filtered and scrolled with the others.</summary>
    None,

    /// <summary>Fixed at the top of the rows, above the frozen rows (<see cref="KumikoSource.FrozenRowCount"/>).</summary>
    Top,

    /// <summary>Fixed at the bottom of the rows, below the frozen bottom rows (<see cref="KumikoSource.FrozenBottomRowCount"/>).</summary>
    Bottom,
}
