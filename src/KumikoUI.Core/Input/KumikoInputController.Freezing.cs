using KumikoUI.Core.Components;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Freezing and unfreezing columns by the user (#381): the column menu's items, and dragging the line beside a frozen pane.
public sealed partial class KumikoInputController
{
    // The line under the press, until the press turns out to be something else; then the line being dragged.
    private ColumnFreezeMode _dividerPress;
    private ColumnFreezeMode _dividerDrag;
    private int _dividerColumns;

    /// <summary>
    /// Whether the user can freeze and unfreeze columns: the column menu (<see cref="IsColumnMenuEnabled"/>) gets items
    /// for it, and the line beside the frozen columns can be dragged over the rows, to the edge of the last column that
    /// should be frozen. <see cref="KumikoColumn.AllowFreezing"/> leaves a column out. Default: false.
    /// </summary>
    public bool AllowColumnFreezing { get; set; }

    /// <summary>
    /// Raised after the user froze or unfroze a column, once for each column that changed. Not raised when code sets
    /// <see cref="KumikoColumn.FreezeMode"/> or calls <see cref="KumikoSource.SetColumnFreezeMode"/>; see
    /// <see cref="KumikoSource.ColumnsChanged"/> for those.
    /// </summary>
    public event EventHandler<KumikoColumnFreezeChangedEventArgs>? ColumnFreezeChanged;

    /// <summary>The line being dragged, or <see cref="ColumnFreezeMode.None"/>.</summary>
    internal ColumnFreezeMode FrozenDividerDrag => _dividerDrag;

    /// <summary>Where the dragged line would land: the viewport x of a column edge.</summary>
    internal float FrozenDividerX { get; private set; }

    /// <summary>
    /// The line's share of a pointer event. A press on it is an ordinary press on the cell below until it moves sideways;
    /// then it drags the line. Returns whether the event ends here.
    /// </summary>
    private bool HandleDividerPointer(KumikoPointerEventArgs e, InputAction action, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (action == InputAction.Pressed)
        {
            EndDividerDrag();
            _dividerPress = AllowColumnFreezing && !IsOnOpenEditor(e) ? DividerAt(e.X, e.Y, e.DeviceType, scroll, style, dataSource) : ColumnFreezeMode.None;
            return false;
        }

        if (_dividerDrag != ColumnFreezeMode.None)
        {
            switch (action)
            {
                case InputAction.Moved:
                    TrackDivider(e.X, scroll, style, dataSource);
                    break;
                case InputAction.Released:
                    TrackDivider(e.X, scroll, style, dataSource);
                    var side = _dividerDrag;
                    EndDividerDrag();
                    FreezeUpTo(side, _dividerColumns, dataSource);
                    RequestHaptic(KumikoHapticKind.Drop, _pressDeviceType);
                    break;
                case InputAction.Cancelled:
                    EndDividerDrag();
                    break;
                case not InputAction.LongPress:
                    return false;
            }
            e.Handled = true;
            return true;
        }

        if (_dividerPress == ColumnFreezeMode.None) return false;
        if (action != InputAction.Moved || _isPanning || _isDraggingRow)
        {
            if (action is not (InputAction.Moved or InputAction.Hover)) _dividerPress = ColumnFreezeMode.None;
            return false;
        }

        float dx = MathF.Abs(e.X - _pressOriginX), dy = MathF.Abs(e.Y - _pressOriginY);
        if (MathF.Sqrt(dx * dx + dy * dy) <= DragThreshold) return false;
        var pressed = _dividerPress;
        _dividerPress = ColumnFreezeMode.None;
        if (dy >= dx || !CommitEditBeforeViewChange(dataSource, selection)) return false; // scrolls, or drags the row

        _dividerDrag = pressed;
        _swipeCandidate = false;
        _feedback.EndPress();
        SetCursor(KumikoCursor.ResizeHorizontal);
        RequestHaptic(KumikoHapticKind.DragStart, _pressDeviceType);
        TrackDivider(e.X, scroll, style, dataSource);
        e.Handled = true;
        return true;
    }

    /// <summary>The line of a frozen pane at a point over the rows, or <see cref="ColumnFreezeMode.None"/>.</summary>
    private ColumnFreezeMode DividerAt(float x, float y, KumikoPointerDeviceType device, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        var hit = _hitTester.HitTestCore(x, y, scroll, style, dataSource.Columns, dataSource.RowCount, dataSource, device, frozenDivider: true);
        return hit.Region == HitRegion.FrozenDivider ? KumikoHitTester.FrozenDividerAt(x, dataSource.Columns, scroll, style, device) : ColumnFreezeMode.None;
    }

    private bool IsOnOpenEditor(KumikoPointerEventArgs e) =>
        _editSession is { IsEditing: true, ActiveEditor: { } editor } && editor.HitTest(e.X, e.Y);

    private void TrackDivider(float x, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        _dividerColumns = FrozenDivider.Snap(dataSource, _dividerDrag, x, scroll, style, out float edge);
        FrozenDividerX = edge;
        Redraw();
    }

    private void EndDividerDrag()
    {
        if (_dividerDrag == ColumnFreezeMode.None) return;
        _dividerDrag = ColumnFreezeMode.None;
        SetCursor(KumikoCursor.Default);
        Redraw();
    }

    /// <summary>
    /// Freezes the first (or, on the right, the last) <paramref name="count"/> columns on screen on that side and unfreezes
    /// the others of that pane, in their order on screen.
    /// </summary>
    private void FreezeUpTo(ColumnFreezeMode side, int count, KumikoSource dataSource)
    {
        if (count == FrozenDivider.PinnedCount(dataSource, side)) return; // back where it was
        var columns = dataSource.DisplayColumns.ToArray();
        if (side == ColumnFreezeMode.Right) Array.Reverse(columns);

        var changed = new List<(KumikoColumn Column, ColumnFreezeMode Old)>();
        dataSource.BeginUpdate();
        try
        {
            // Each one goes to the edge of its new pane: outermost first when freezing, innermost first when unfreezing
            for (int i = 0; i < count; i++) Set(columns[i], side);
            for (int i = columns.Length - 1; i >= count; i--)
                if (columns[i].FreezeMode == side) Set(columns[i], ColumnFreezeMode.None);
        }
        finally
        {
            dataSource.EndUpdate();
        }
        foreach (var (column, old) in changed) OnColumnFrozen(column, old, dataSource);
        Redraw();

        void Set(KumikoColumn column, ColumnFreezeMode mode)
        {
            if (column.FreezeMode == mode) return;
            changed.Add((column, column.FreezeMode));
            dataSource.SetColumnFreezeMode(column, mode);
        }
    }

    private void OnColumnFrozen(KumikoColumn column, ColumnFreezeMode oldMode, KumikoSource dataSource)
    {
        Announce(KumikoAnnouncements.ColumnFreezeChanged(dataSource.Strings, column,
            DisplayIndexOrIndex(dataSource, IndexOfColumn(dataSource.Columns, column))));
        ColumnFreezeChanged?.Invoke(this, new KumikoColumnFreezeChangedEventArgs(column, oldMode, column.FreezeMode));
    }

    /// <summary>
    /// The column menu's freeze items: the panes the column is not in. One whose frozen columns would not fit the viewport
    /// is disabled, because the layout would unpin a column again.
    /// </summary>
    private void AddFreezeMenuItems(List<DrawnMenuItem> items, KumikoColumn column, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (!AllowColumnFreezing || !column.AllowFreezing) return;
        var strings = dataSource.Strings;
        if (items.Count > 0 && !items[^1].IsSeparator) items.Add(DrawnMenuItem.Separator());
        Add(KumikoColumnMenuItems.FreezeLeft, strings.ColumnMenuFreezeLeft, ColumnFreezeMode.Left);
        Add(KumikoColumnMenuItems.FreezeRight, strings.ColumnMenuFreezeRight, ColumnFreezeMode.Right);
        Add(KumikoColumnMenuItems.Unfreeze, strings.ColumnMenuUnfreeze, ColumnFreezeMode.None);

        void Add(string id, string text, ColumnFreezeMode mode)
        {
            if (column.FreezeMode == mode) return;
            items.Add(new DrawnMenuItem(id, text, () =>
            {
                var old = column.FreezeMode;
                if (old == mode || IndexOfColumn(dataSource.Columns, column) < 0 || !CommitEditBeforeViewChange(dataSource, selection)) return;
                dataSource.SetColumnFreezeMode(column, mode);
                OnColumnFrozen(column, old, dataSource);
                Redraw();
            })
            {
                IsEnabled = FrozenDivider.CanFreeze(column, mode, dataSource, style, scroll.ViewportWidth),
            });
        }
    }
}
