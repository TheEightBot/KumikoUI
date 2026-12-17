using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// Grouping by dragging (#347): a column header dropped on the grouping panel groups by its column, a chip dragged
// within the panel moves its level, and one dragged out of the panel removes it.
public sealed partial class KumikoInputController
{
    private GroupDescription? _dragChip;

    /// <summary>
    /// Whether the user can group by dragging, while the grouping panel is always shown
    /// (<see cref="KumikoStyle.ShowGroupPanel"/>): drop a column header on the panel to group by the column
    /// (see <see cref="KumikoColumn.AllowGrouping"/>), drag a chip within the panel to change the order of the levels, or
    /// out of the panel to remove it. Default true.
    /// </summary>
    public bool AllowGroupingByDrag { get; set; } = true;

    /// <summary>
    /// Raised when the user drops a column header on the grouping panel, before the grid groups by the column. A handler
    /// may complete the new grouping level, or cancel the drop.
    /// </summary>
    public event EventHandler<KumikoGroupDroppingEventArgs>? GroupDropping;

    /// <summary>The grouping level whose chip is being dragged, or null.</summary>
    internal GroupDescription? DragChip => _dragChip;

    /// <summary>Where the pointer of a header or chip drag is, in viewport coordinates.</summary>
    internal KumikoPoint GroupDragPoint { get; private set; }

    /// <summary>
    /// The gap between the chips a drop would put the dragged header or chip in: 0 before the first one, the number of
    /// levels after the last. -1 while the pointer is not over the panel, or a drop there would do nothing.
    /// </summary>
    internal int GroupDropSlot { get; private set; } = -1;

    /// <summary>Whether dropping the header of <paramref name="column"/> on the grouping panel groups by it.</summary>
    private bool CanGroupByDrag(KumikoColumn? column, KumikoStyle style, KumikoSource dataSource) =>
        dataSource.CanGroup && style.ShowGroupPanel && AllowGroupingByDrag && column is { AllowGrouping: true } && CanGroupBy(column);

    /// <summary>Whether the column has values to group by.</summary>
    private static bool CanGroupBy(KumikoColumn column) =>
        !column.IsChrome && !string.IsNullOrEmpty(column.PropertyName);

    /// <summary>
    /// Whether a mouse or pen that moved off the press point is taking the pressed header up to the grouping panel. A
    /// finger moving up scrolls; it drags the header after a long press.
    /// </summary>
    private bool IsHeaderDragToGroupPanel(KumikoHitTestResult pressed, KumikoPointerEventArgs e, KumikoStyle style, KumikoSource dataSource) =>
        _pressDeviceType != KumikoPointerDeviceType.Touch && e.Y < _lastPanY &&
        pressed.Region == HitRegion.HeaderCell && CanGroupByDrag(pressed.Column, style, dataSource);

    /// <summary>
    /// A dragged header moved: finds the gap between the chips under it. Returns whether it is over the panel, where
    /// the columns neither scroll nor reorder.
    /// </summary>
    private bool TrackHeaderOverGroupPanel(KumikoPointerEventArgs e, KumikoStyle style, KumikoSource dataSource)
    {
        GroupDragPoint = new KumikoPoint(e.X, e.Y);
        GroupDropSlot = -1;
        var columns = dataSource.Columns;
        if (DragBand != null || _dragColumnIndex < 0 || _dragColumnIndex >= columns.Count) return false;
        var column = columns[_dragColumnIndex];
        if (!CanGroupByDrag(column, style, dataSource) || !IsOverGroupPanel(e.Y, style, dataSource)) return false;
        GroupDropSlot = DropSlotAt(e.X, LevelOf(dataSource, column.PropertyName), style, dataSource);
        return true;
    }

    /// <summary>
    /// A dragged header was released. When that was over the panel, groups by its column (or moves the level of a column
    /// the grid is grouped by already) and returns true: the columns keep their order.
    /// </summary>
    private bool TryDropHeaderOnGroupPanel(KumikoPointerEventArgs e, KumikoStyle style, KumikoSource dataSource)
    {
        bool overPanel = TrackHeaderOverGroupPanel(e, style, dataSource);
        int slot = GroupDropSlot;
        GroupDropSlot = -1;
        if (!overPanel) return false;
        if (slot < 0) return true;

        var column = dataSource.Columns[_dragColumnIndex];
        int from = LevelOf(dataSource, column.PropertyName);
        int to = from >= 0 && slot > from ? slot - 1 : slot;
        var group = from >= 0 ? dataSource.GroupDescriptions[from] : new GroupDescription(column.PropertyName);
        if (GroupDropping is { } handler)
        {
            var args = new KumikoGroupDroppingEventArgs(column, group, to);
            handler(this, args);
            if (args.Cancel) return true;
            // The handler may have changed the grouping itself
            from = LevelOf(dataSource, group);
            int levels = dataSource.GroupDescriptions.Count;
            to = Math.Min(to, from >= 0 ? levels - 1 : levels);
            if (from < 0 && IsGroupedBy(dataSource, group.PropertyName)) return true;
        }

        if (from >= 0) dataSource.MoveGroupDescription(from, to);
        else dataSource.InsertGroupDescription(to, group);
        AnnounceGroupedBy(group, dataSource);
        return true;
    }

    /// <summary>
    /// A press on a chip that moved past the drag threshold starts dragging the chip, whatever the device. Returns
    /// whether it did.
    /// </summary>
    private bool TryBeginChipDrag(KumikoPointerEventArgs e, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (_pressRegion != HitRegion.GroupPanelChip || !style.ShowGroupPanel || !AllowGroupingByDrag) return false;
        var groups = dataSource.GroupDescriptions;
        if (_pressGroupIndex < 0 || _pressGroupIndex >= groups.Count || !CommitEditBeforeViewChange(dataSource, selection)) return false;
        _dragChip = groups[_pressGroupIndex];
        RequestHaptic(KumikoHapticKind.DragStart, _pressDeviceType);
        return TryMoveDraggedChip(e, style, dataSource);
    }

    /// <summary>Moves a dragged chip with the pointer; false when none is dragged.</summary>
    private bool TryMoveDraggedChip(KumikoPointerEventArgs e, KumikoStyle style, KumikoSource dataSource)
    {
        if (_dragChip == null) return false;
        GroupDragPoint = new KumikoPoint(e.X, e.Y);
        GroupDropSlot = IsOverGroupPanel(e.Y, style, dataSource)
            ? DropSlotAt(e.X, LevelOf(dataSource, _dragChip), style, dataSource)
            : -1;
        Redraw();
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Drops a dragged chip: within the panel its level moves, outside the panel it is removed. False when no chip is
    /// dragged.
    /// </summary>
    private bool TryDropChip(KumikoPointerEventArgs e, KumikoStyle style, KumikoSource dataSource)
    {
        if (!TryMoveDraggedChip(e, style, dataSource) || _dragChip is not { } group) return false;
        int slot = GroupDropSlot;
        int from = LevelOf(dataSource, group);
        EndChipDrag();
        if (from < 0) return true; // the grouping changed meanwhile

        if (!IsOverGroupPanel(e.Y, style, dataSource))
        {
            RemoveGroupLevel(group, dataSource);
        }
        else if (slot >= 0)
        {
            dataSource.MoveGroupDescription(from, slot > from ? slot - 1 : slot);
            AnnounceGroupedBy(group, dataSource);
        }
        RequestHaptic(KumikoHapticKind.Drop, _pressDeviceType);
        return true;
    }

    /// <summary>Ends a chip drag without a drop; false when no chip is dragged.</summary>
    private bool EndChipDrag()
    {
        GroupDropSlot = -1;
        if (_dragChip == null) return false;
        _dragChip = null;
        Redraw();
        return true;
    }

    /// <summary>Removes a grouping level for the user, and says so.</summary>
    private void RemoveGroupLevel(GroupDescription group, KumikoSource dataSource)
    {
        string name = KumikoHitTester.ChipText(group, dataSource.Columns);
        dataSource.RemoveGroupDescription(group.PropertyName);
        Announce(KumikoAnnouncements.GroupRemoved(dataSource.Strings, name));
    }

    private void AnnounceGroupedBy(GroupDescription group, KumikoSource dataSource)
    {
        int level = LevelOf(dataSource, group);
        if (level >= 0)
            Announce(KumikoAnnouncements.GroupedBy(dataSource.Strings, KumikoHitTester.ChipText(group, dataSource.Columns), level));
    }

    private static bool IsOverGroupPanel(float y, KumikoStyle style, KumikoSource dataSource) =>
        y >= 0 && y < KumikoGridGeometry.Compute(style, dataSource).GroupPanelHeight;

    /// <summary>The gap between the chips nearest <paramref name="x"/>, or -1 when it would leave level <paramref name="from"/> in place.</summary>
    private int DropSlotAt(float x, int from, KumikoStyle style, KumikoSource dataSource)
    {
        int slot = 0, count = dataSource.GroupDescriptions.Count;
        while (slot < count && _hitTester.ChipBounds(slot, style, dataSource) is var chip && x > chip.X + chip.Width / 2) slot++;
        return from >= 0 && (slot == from || slot == from + 1) ? -1 : slot;
    }

    private static int LevelOf(KumikoSource dataSource, string propertyName)
    {
        var groups = dataSource.GroupDescriptions;
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].PropertyName == propertyName) return i;
        return -1;
    }

    private static int LevelOf(KumikoSource dataSource, GroupDescription group)
    {
        var groups = dataSource.GroupDescriptions;
        for (int i = 0; i < groups.Count; i++)
            if (ReferenceEquals(groups[i], group)) return i;
        return -1;
    }
}
