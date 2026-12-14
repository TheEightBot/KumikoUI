using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Event data for <see cref="KumikoInputController.GroupDropping"/>: a column header dropped on the grouping panel. Set
/// <see cref="Cancel"/> to keep the grouping as it is.
/// </summary>
public sealed class KumikoGroupDroppingEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="column">The column whose header was dropped.</param>
    /// <param name="group">The grouping level the drop adds or moves.</param>
    /// <param name="insertIndex">The level's index after the drop.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public KumikoGroupDroppingEventArgs(KumikoColumn column, GroupDescription group, int insertIndex)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(group);
        Column = column;
        Group = group;
        InsertIndex = insertIndex;
    }

    /// <summary>The column whose header was dropped.</summary>
    public KumikoColumn Column { get; }

    /// <summary>
    /// The grouping level the drop adds: a new description a handler can complete, with a
    /// <see cref="GroupDescription.KeySelector"/> that groups dates by month, say. For a column the grid is grouped by
    /// already it is that level's description, which the drop moves.
    /// </summary>
    public GroupDescription Group { get; }

    /// <summary>The index of the level in <see cref="KumikoSource.GroupDescriptions"/> after the drop; 0 is the outermost.</summary>
    public int InsertIndex { get; }

    /// <summary>Whether to keep the grouping as it is. Default false.</summary>
    public bool Cancel { get; set; }
}
