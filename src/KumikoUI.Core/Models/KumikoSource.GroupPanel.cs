using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

// Moving a grouping level (#347).
public sealed partial class KumikoSource
{
    /// <summary>
    /// Moves a grouping level: the description at <paramref name="fromIndex"/> of <see cref="GroupDescriptions"/> gets
    /// index <paramref name="toIndex"/>. The groups are built anew, and groups whose path changed lose their expanded or
    /// collapsed state. The same index twice does nothing.
    /// </summary>
    /// <param name="fromIndex">The level's current index.</param>
    /// <param name="toIndex">The index it has afterwards.</param>
    /// <exception cref="ArgumentOutOfRangeException">An index is not one of a grouping level.</exception>
    public void MoveGroupDescription(int fromIndex, int toIndex)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegative(fromIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(fromIndex, _groupDescriptions.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(toIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(toIndex, _groupDescriptions.Count);
        if (fromIndex == toIndex) return;

        var group = _groupDescriptions[fromIndex];
        _groupDescriptions.RemoveAt(fromIndex);
        _groupDescriptions.Insert(toIndex, group);
        PruneGroupExpandedState();
        RequestRebuild();
        RaiseGroupDescriptionsChanged();
        NoteQueryChanged(KumikoQueryChanges.Group);
    }
}
