using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// The keyboard on the column headers and the grouping panel's chips (#370): the focus, and what can be done there. Which
// key does what is in KumikoInputController.HeaderKeys.cs.
public sealed partial class KumikoInputController
{
    private KumikoColumn? _focusedHeader;
    private GroupDescription? _focusedChip;
    private (KumikoFocusArea Area, KumikoColumn? Header) _reportedFocus;

    /// <summary>
    /// Whether the keyboard can reach the column headers and the grouping panel: Ctrl/Cmd+Up, or Up on the first row, goes
    /// to the current column's header, where the arrow keys move, Enter sorts and Alt+Down opens the filter popup. It also
    /// makes Alt+Down open the current column's filter popup from the rows, and the context-menu key (the Menu key or
    /// Shift+F10) raise <see cref="ContextRequested"/> with <see cref="KumikoContextTrigger.Keyboard"/>. Default false:
    /// those keys do what they did before.
    /// </summary>
    public bool AllowHeaderKeyboardNavigation { get; set; }

    /// <summary>The part of the grid the keyboard acts on.</summary>
    public KumikoFocusArea FocusArea =>
        _focusedHeader != null ? KumikoFocusArea.ColumnHeaders
        : _focusedChip != null ? KumikoFocusArea.GroupPanel
        : _filterRowColumn != null ? KumikoFocusArea.FilterRow
        : KumikoFocusArea.Cells;

    /// <summary>The column whose header has the keyboard, or null.</summary>
    public KumikoColumn? FocusedHeader => _focusedHeader;

    /// <summary>Raised after <see cref="FocusArea"/> or <see cref="FocusedHeader"/> changed.</summary>
    public event EventHandler? FocusAreaChanged;

    /// <summary>The grouping level whose chip has the keyboard, or null.</summary>
    internal GroupDescription? FocusedChip => _focusedChip;

    /// <summary>
    /// Gives the keyboard to the header of <paramref name="column"/> and scrolls it into view. The current cell and the
    /// selection stay as they are. Works whether or not <see cref="AllowHeaderKeyboardNavigation"/> is on, but the keys
    /// act on the header only while it is.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The grid's data source.</param>
    /// <returns>False for a column that is not shown, or while the grid is disabled.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public bool FocusColumnHeader(KumikoColumn column, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        if (!_isEnabled || dataSource.GetDisplayIndex(column) < 0) return false;

        _focusedChip = null;
        _focusedHeader = column; // before leaving the filter row, so one change of focus is reported
        LeaveFilterRow(dataSource);
        int index = IndexOfColumn(dataSource.Columns, column);
        scroll.ScrollTo(KumikoScroller.GetColumnOffsetX(dataSource.Columns, style, scroll, index), scroll.OffsetY);
        Announce(KumikoAnnouncements.ColumnHeader(dataSource.Strings, column, DisplayIndexOrIndex(dataSource, index)));
        ReportFocusArea();
        Redraw();
        return true;
    }

    /// <summary>Gives the keyboard to the chip of grouping level <paramref name="level"/>; false when there is no such level.</summary>
    private bool FocusChip(int level, KumikoStyle style, KumikoSource dataSource)
    {
        var groups = dataSource.GroupDescriptions;
        if (level < 0 || level >= groups.Count || KumikoGridGeometry.Compute(style, dataSource).GroupPanelHeight <= 0) return false;
        _focusedHeader = null;
        _focusedChip = groups[level];
        AnnounceGroupedBy(_focusedChip, dataSource);
        ReportFocusArea();
        Redraw();
        return true;
    }

    /// <summary>Gives the keyboard back to the rows when a header or a chip has it.</summary>
    internal void LeaveHeaders()
    {
        if (_focusedHeader == null && _focusedChip == null) return;
        _focusedHeader = null;
        _focusedChip = null;
        ReportFocusArea();
        Redraw();
    }

    /// <summary>Raises <see cref="FocusAreaChanged"/> when the focus is elsewhere than last reported.</summary>
    private void ReportFocusArea()
    {
        var now = (FocusArea, _focusedHeader);
        if (now == _reportedFocus) return;
        _reportedFocus = now;
        FocusAreaChanged?.Invoke(this, EventArgs.Empty);
    }

    // ── Actions, shared by the pointer and the keyboard ──

    /// <summary>
    /// What a tap on a column header does, at viewport point (<paramref name="x"/>, <paramref name="y"/>): commits an open
    /// edit, sorts (Ctrl or Shift adds to the sort) or selects the column (#336), and raises <see cref="HeaderTapped"/>. False when the edit could not be
    /// committed.
    /// </summary>
    private bool ActivateColumnHeader(KumikoColumn column, int columnIndex, InputModifiers modifiers, float x, float y,
        KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (!CommitEditBeforeViewChange(dataSource, selection)) return false;
        if (!TrySelectClickedColumn(columnIndex, modifiers, selection) && AllowSorting)
        {
            if ((modifiers & (InputModifiers.Control | InputModifiers.Shift)) != 0)
                dataSource.ToggleMultiSort(column);
            else
                dataSource.ToggleSort(column);
        }

        HeaderTapped?.Invoke(this, new KumikoHeaderTappedEventArgs(columnIndex, column, ToControl(x), ToControl(y), modifiers));
        Redraw();
        return true;
    }

    /// <summary>What a tap on a selection column's header does: checks every row, or none.</summary>
    private void ActivateSelectionHeader(KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (!selection.HasCheckAll || !CommitEditBeforeViewChange(dataSource, selection) || !selection.ToggleCheckAll()) return;
        CheckAllToggled?.Invoke(this, new KumikoCheckAllToggledEventArgs(selection.CheckAllState == true));
        Redraw();
    }

    /// <summary>What a tap on a header's filter icon does; false when the column cannot be filtered, or the edit not committed.</summary>
    private bool OpenColumnFilter(KumikoColumn column, int columnIndex, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (!AllowFiltering || !column.AllowFiltering || !CommitEditBeforeViewChange(dataSource, selection)) return false;
        ShowFilterPopup(column, columnIndex, scroll, style, dataSource);
        return true;
    }

    /// <summary>
    /// Swaps the focused header's column with its neighbor on screen, as a header drag would: within its pane and its
    /// header band. The host applies the move (<see cref="ColumnReordered"/>).
    /// </summary>
    private void MoveFocusedColumn(int direction, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (_focusedHeader is not { AllowReorder: true } column) return;
        var columns = dataSource.DisplayColumns;
        int display = dataSource.GetDisplayIndex(column), target = display + direction;
        if (display < 0 || target < 0 || target >= columns.Count) return;
        var neighbor = columns[target];
        if (neighbor.Pane != column.Pane || neighbor.IsChrome ||
            !ReferenceEquals(dataSource.BandNodeOf(neighbor), dataSource.BandNodeOf(column)) ||
            !CommitEditBeforeViewChange(dataSource, selection)) return;

        ColumnReordered?.Invoke(this, new KumikoColumnReorderedEventArgs(
            IndexOfColumn(dataSource.Columns, column), IndexOfColumn(dataSource.Columns, neighbor), column));
        int index = IndexOfColumn(dataSource.Columns, column), now = dataSource.GetDisplayIndex(column);
        if (index < 0 || now == display) return; // the host refused
        scroll.ScrollTo(KumikoScroller.GetColumnOffsetX(dataSource.Columns, style, scroll, index), scroll.OffsetY);
        Announce(KumikoAnnouncements.ColumnMoved(dataSource.Strings,
            KumikoAnnouncements.ColumnName(dataSource.Strings, column, now), now + 1, dataSource.DisplayColumns.Count));
        Redraw();
    }

    /// <summary>The header cell of a column in viewport coordinates, filter row excluded.</summary>
    private static KumikoRect HeaderBounds(KumikoColumn column, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        var bands = KumikoGridGeometry.Compute(style, dataSource);
        return new KumikoRect(HeaderScreenX(column, scroll, dataSource, style), bands.GroupPanelHeight + bands.ColumnHeaderTop,
            column.Width, bands.ColumnHeaderBottom - bands.ColumnHeaderTop);
    }

    /// <summary>
    /// The context-menu key on a header: raises <see cref="ContextRequested"/> at the header's bottom left, then opens the
    /// menu the grid shows for a right click there, unless a handler took it. Returns whether something opened.
    /// </summary>
    private bool RequestHeaderContextByKey(KumikoColumn column, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        var bounds = HeaderBounds(column, scroll, style, dataSource);
        var args = new KumikoContextRequestedEventArgs(KumikoContextTrigger.Keyboard, HitRegion.HeaderCell, -1,
            IndexOfColumn(dataSource.Columns, column), column, null,
            ToControl(Math.Max(0f, bounds.X)), ToControl(bounds.Bottom), KumikoPointerDeviceType.Mouse);
        ContextRequested?.Invoke(this, args);
        if (args.Handled) return true;
        if (IsColumnMenuEnabled)
            return OpenColumnMenu(column, point: null, KumikoPointerDeviceType.Mouse, highlightFirst: true, scroll, selection, style, dataSource);
        OpenColumnChooserForContextRequest(args, scroll, selection, style, dataSource);
        return _popupManager.HasActivePopups;
    }

    /// <summary>
    /// The context-menu key on the current cell: raises <see cref="ContextRequested"/> at its bottom left, as a right click
    /// there would (the row becomes the selection when it is not in it). Returns whether a handler took it.
    /// </summary>
    private bool RequestCellContextByKey(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        var (row, columnIndex) = (selection.CurrentCell.Row, selection.CurrentCell.Column);
        var columns = dataSource.Columns;
        if (row < 0 || row >= dataSource.RowCount || columnIndex < 0 || columnIndex >= columns.Count) return false;
        bool group = dataSource.IsGroupHeaderRow(row);
        if (!group && dataSource.IsNonDataRow(row)) return false;

        if (!group) selection.SelectForContextMenu(row, columnIndex, KumikoSelectionChangeReason.Keyboard);
        EnsureCurrentCellVisible(scroll, selection, style, columns, dataSource);
        float x = group ? 0f : Math.Max(0f, HeaderScreenX(columns[columnIndex], scroll, dataSource, style));
        float bottom = GetInteractiveCellBounds(row, columnIndex, scroll, style, dataSource).Bottom;
        var args = new KumikoContextRequestedEventArgs(KumikoContextTrigger.Keyboard,
            group ? HitRegion.GroupHeaderRow : HitRegion.Cell, row, group ? -1 : columnIndex, group ? null : columns[columnIndex],
            group ? null : dataSource.GetItem(row), ToControl(x), ToControl(bottom), KumikoPointerDeviceType.Mouse);
        ContextRequested?.Invoke(this, args);
        Redraw();
        return args.Handled;
    }
}
