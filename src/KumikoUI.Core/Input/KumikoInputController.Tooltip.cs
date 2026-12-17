using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Drawn tooltips (#344): the pointer resting on a cell or header arms a target, the host runs a one-shot timer, and the
/// frame after it fires decides (in <see cref="KumikoRenderer"/>, which can measure text) whether to show. The state is
/// <see cref="KumikoTooltip"/>.
/// </summary>
public sealed partial class KumikoInputController
{
    private KumikoTooltipMode _cellTooltipMode;
    private KumikoTooltipMode _headerTooltipMode;
    internal static readonly TimeSpan DefaultTooltipDelay = TimeSpan.FromMilliseconds(600);
    private TimeSpan _tooltipDelay = DefaultTooltipDelay;

    internal KumikoTooltip Tooltip { get; } = new();

    /// <summary>
    /// When a cell shows a tooltip with its full text while a mouse or pen rests on it. Default
    /// <see cref="KumikoTooltipMode.Never"/>: no change in behavior. A column's <see cref="KumikoColumn.TooltipMode"/>
    /// overrides it. Hovering is a mouse and pen idea; a finger gets a tooltip only through
    /// <see cref="ShowTooltipOnLongPress"/>.
    /// </summary>
    public KumikoTooltipMode CellTooltipMode
    {
        get => _cellTooltipMode;
        set
        {
            if (_cellTooltipMode == value) return;
            _cellTooltipMode = value;
            DropTooltip();
        }
    }

    /// <summary>
    /// When a column header shows a tooltip while a mouse or pen rests on it: its
    /// <see cref="KumikoColumn.HeaderTooltip"/>, else the header text (when it is cut, in
    /// <see cref="KumikoTooltipMode.WhenTruncated"/> mode). Default <see cref="KumikoTooltipMode.Never"/>.
    /// </summary>
    public KumikoTooltipMode HeaderTooltipMode
    {
        get => _headerTooltipMode;
        set
        {
            if (_headerTooltipMode == value) return;
            _headerTooltipMode = value;
            DropTooltip();
        }
    }

    /// <summary>
    /// How long the pointer must rest on a cell or header before its tooltip shows; moving within the same cell does not
    /// restart it. <see cref="TimeSpan.Zero"/> shows it as soon as the next frame is drawn. Default 600 ms; a negative value
    /// is treated as zero.
    /// </summary>
    public TimeSpan TooltipDelay
    {
        get => _tooltipDelay;
        set => _tooltipDelay = value < TimeSpan.Zero ? TimeSpan.Zero : value;
    }

    /// <summary>
    /// Whether a long press with a finger or a pen shows the tooltip of the cell or header under it, in place of
    /// <see cref="ContextRequested"/> (and of the column menu a long press on a header opens); it hides when the finger
    /// lifts. Only where <see cref="CellTooltipMode"/> or <see cref="HeaderTooltipMode"/> allows a tooltip. Default false:
    /// a long press stays the context menu.
    /// </summary>
    public bool ShowTooltipOnLongPress { get; set; }

    /// <summary>
    /// Raised on the UI thread when a tooltip is about to show, in the frame after its delay: set
    /// <see cref="KumikoTooltipOpeningEventArgs.Text"/> to show other text or <see cref="KumikoTooltipOpeningEventArgs.Cancel"/>
    /// to show none. Not raised for a cell or header that has no text, or whose text fits in
    /// <see cref="KumikoTooltipMode.WhenTruncated"/> mode.
    /// </summary>
    public event EventHandler<KumikoTooltipOpeningEventArgs>? TooltipOpening;

    /// <summary>
    /// Asks the host to start (or restart) its one-shot tooltip timer for this many milliseconds and call
    /// <see cref="TooltipTimerElapsed"/> when it fires; a negative value cancels the timer. Never raised when the modes
    /// are <see cref="KumikoTooltipMode.Never"/>.
    /// </summary>
    internal event Action<int>? TooltipTimerRequested;

    /// <summary>Whether a cell editor is open on the cell.</summary>
    internal bool IsEditingCell(int row, int column) => _editSession is { IsEditing: true } && _editSession.IsCellBeingEdited(row, column);

    /// <summary>Whether a tooltip is on screen, or armed and waiting for its delay.</summary>
    internal bool HasTooltipTarget => Tooltip.HasTarget;

    /// <summary>The tooltip mode of a hit: that of its column or of the grid for a cell, the grid's for a header.</summary>
    private KumikoTooltipMode TooltipModeFor(HitRegion region, int row, KumikoColumn? column, KumikoSource dataSource)
    {
        if (column == null) return KumikoTooltipMode.Never;
        if (region == HitRegion.HeaderCell)
            return column.ColumnType == KumikoColumnType.Selection ? KumikoTooltipMode.Never : _headerTooltipMode;
        if (region == HitRegion.Cell && row >= 0 && row < dataSource.RowCount && !dataSource.IsNonDataRow(row))
            return column.TooltipMode ?? _cellTooltipMode;
        return KumikoTooltipMode.Never;
    }

    /// <summary>
    /// A mouse or pen moved over a cell or header: arms its tooltip, or cancels the one of the target it left. A move
    /// that stays on the same target does nothing, so the delay is not restarted.
    /// </summary>
    private void UpdateTooltipTarget(HitRegion region, int rowIndex, int columnIndex, KumikoColumn? column,
        float x, float y, KumikoPointerDeviceType deviceType, KumikoSource dataSource)
    {
        var t = Tooltip;
        var mode = deviceType == KumikoPointerDeviceType.Touch || _isResizingColumn || IsResizingRow
            ? KumikoTooltipMode.Never
            : TooltipModeFor(region, rowIndex, column, dataSource);
        if (mode == KumikoTooltipMode.Never)
        {
            if (t.HasTarget || t.HasSuppressed) EndTooltipTarget();
            return;
        }

        int row = region == HitRegion.HeaderCell ? -1 : rowIndex;
        if (t.IsTarget(region, row, columnIndex)) return; // still resting on it

        if (t.HasSuppressed)
        {
            if (t.SuppressedRegion == region && t.SuppressedRow == row && t.SuppressedColumn == columnIndex)
                return; // dismissed with a key or a click: back only on another target
            t.HasSuppressed = false;
        }

        bool wasVisible = t.IsVisible;
        bool hadTarget = t.HasTarget;
        t.Clear();
        t.HasTarget = true;
        t.Region = region;
        t.Row = row;
        t.Column = columnIndex;
        t.PointerX = x;
        t.PointerY = y;
        if (wasVisible) Redraw();
        if (_tooltipDelay == TimeSpan.Zero)
        {
            if (hadTarget) TooltipTimerRequested?.Invoke(-1);
            TooltipTimerElapsed();
        }
        else
        {
            TooltipTimerRequested?.Invoke(ToMilliseconds(_tooltipDelay));
        }
    }

    /// <summary>Whole milliseconds for a timer, at least 1 for a delay that is not zero.</summary>
    private static int ToMilliseconds(TimeSpan delay) => (int)Math.Min(Math.Ceiling(delay.TotalMilliseconds), int.MaxValue - 1);

    /// <summary>The host's tooltip timer fired: the next frame decides whether the armed target shows a tooltip.</summary>
    internal void TooltipTimerElapsed()
    {
        var t = Tooltip;
        if (!t.HasTarget || t.IsVisible || t.ResolvePending) return;
        t.ResolvePending = true;
        Redraw();
    }

    /// <summary>
    /// Hides the tooltip and disarms the target, as a press, a scroll, a key, a popup or an edit does. The pointer has to
    /// move to another cell or header before a tooltip shows again (a click does not make it reappear under a still pointer).
    /// </summary>
    internal void HideTooltip()
    {
        var t = Tooltip;
        if (!t.HasTarget) return;
        bool wasVisible = t.IsVisible;
        if (!t.FromTouch)
        {
            t.HasSuppressed = true;
            t.SuppressedRegion = t.Region;
            t.SuppressedRow = t.Row;
            t.SuppressedColumn = t.Column;
        }
        t.Clear();
        TooltipTimerRequested?.Invoke(-1);
        if (wasVisible) Redraw();
    }

    /// <summary>The pointer left the grid, or the target is gone: forget everything, suppression included.</summary>
    private void EndTooltipTarget()
    {
        var t = Tooltip;
        bool wasVisible = t.IsVisible;
        bool hadTarget = t.HasTarget;
        t.HasSuppressed = false;
        t.Clear();
        if (hadTarget) TooltipTimerRequested?.Invoke(-1);
        if (wasVisible) Redraw();
    }

    /// <summary>A mode changed: whatever is armed or shown is dropped.</summary>
    private void DropTooltip() => EndTooltipTarget();

    /// <summary>Raises <see cref="TooltipOpening"/>; true when a handler asked for no tooltip.</summary>
    internal bool RaiseTooltipOpening(KumikoTooltipOpeningEventArgs args)
    {
        TooltipOpening?.Invoke(this, args);
        return args.Cancel;
    }

    /// <summary>
    /// A finger or pen long press: with <see cref="ShowTooltipOnLongPress"/> and a tooltip mode that allows it, arms the
    /// target for the next frame to show, and hides it again when the finger lifts. Returns whether the long press was taken.
    /// </summary>
    private bool TryShowTooltipOnLongPress(KumikoPointerEventArgs e, in KumikoHitTestResult hit, KumikoSource dataSource)
    {
        if (!ShowTooltipOnLongPress) return false;
        if (TooltipModeFor(hit.Region, hit.RowIndex, hit.Column, dataSource) == KumikoTooltipMode.Never) return false;

        var t = Tooltip;
        t.HasSuppressed = false;
        t.Clear();
        t.HasTarget = true;
        t.FromTouch = true;
        t.Region = hit.Region;
        t.Row = hit.Region == HitRegion.HeaderCell ? -1 : hit.RowIndex;
        t.Column = hit.ColumnIndex;
        t.PointerX = e.X;
        t.PointerY = e.Y;
        t.ResolvePending = true;
        Redraw();
        return true;
    }

    /// <summary>
    /// A key went down: any key hides the tooltip; Escape is taken by it while it shows, so Escape closes a tooltip
    /// before it clears the selection.
    /// </summary>
    private bool HideTooltipForKey(KumikoKeyEventArgs e)
    {
        var t = Tooltip;
        if (!t.HasTarget) return false;
        bool escapeTakes = e.Key == KumikoKey.Escape && t.IsVisible && !e.HasCommand && !e.HasAlt;
        HideTooltip();
        if (!escapeTakes) return false;
        e.Handled = true;
        return true;
    }
}
