using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Row resizing (#403): dragging the bottom edge of a row, and a double-click on it to fit the content.</summary>
public sealed partial class KumikoInputController
{
    private object? _resizeRowItem; // the item of the row being resized; null when none is
    private float _resizeRowStartHeight, _resizeRowStartY;
    private float _resizeRowPointerY;
    private float _resizeRowScrolled; // how far the drag scrolled the grid: the pointer is that much further down the row
    private KumikoSource? _resizeRowSource;
    private KumikoStyle? _resizeRowStyle;

    /// <summary>
    /// Raised once when the user let go of a row's bottom edge at another height, or fitted the row with a double-click
    /// (<see cref="KumikoStyle.AllowRowResize"/>). Not for <see cref="KumikoSource.SetRowHeight"/>.
    /// </summary>
    public event EventHandler<KumikoRowResizedEventArgs>? RowResized;

    /// <summary>
    /// Raised when the user double-clicked a row's resize grip. The host measures the row and sets
    /// <see cref="KumikoAutoFitRowEventArgs.Height"/>; the MAUI and Uno grids do.
    /// </summary>
    public event EventHandler<KumikoAutoFitRowEventArgs>? AutoFitRowRequested;

    private bool IsResizingRow => _resizeRowItem != null;

    /// <summary>The cursor of a resize in progress, which stays wherever the pointer goes; null when there is none.</summary>
    private KumikoCursor? ResizeCursor => _isResizingColumn ? KumikoCursor.ResizeHorizontal
        : IsResizingRow ? KumikoCursor.ResizeVertical : null;

    /// <summary>A press on a row's bottom edge starts a resize, and a double one fits the row. An open edit is committed first.</summary>
    private bool TryBeginRowResize(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (hit.Region != HitRegion.RowResizeGrip) return false;
        e.Handled = true;
        object item = dataSource.GetItem(hit.RowIndex);
        if (!CommitEditBeforeViewChange(dataSource, selection)) return true;
        int row = dataSource.IndexOfItem(item);
        if (row < 0) return true; // the commit filtered it out

        float height = dataSource.RowLayout.GetCellHeight(row, style);
        if (e.ClickCount == 2)
        {
            var args = new KumikoAutoFitRowEventArgs(row, item);
            AutoFitRowRequested?.Invoke(this, args);
            if (args.Height is { } fitted && float.IsFinite(fitted) && fitted > 0)
            {
                dataSource.SetRowHeight(item, RowResizeGeometry.Clamp(fitted, style) / style.TextScale);
                RaiseRowResized(item, height, style, dataSource);
            }
            return true;
        }

        _resizeRowItem = item;
        _resizeRowSource = dataSource;
        _resizeRowStyle = style;
        _resizeRowStartHeight = height;
        _resizeRowStartY = e.Y;
        _resizeRowScrolled = 0;
        _autoScrollVelocityY = 0;
        SetCursor(KumikoCursor.ResizeVertical);
        return true;
    }

    /// <summary>The bottom edge follows the pointer. Past the bottom of the rows the grid scrolls and the row keeps growing.</summary>
    private void UpdateRowResize(float pointerY, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        int row = dataSource.IndexOfItem(_resizeRowItem!);
        _resizeRowPointerY = pointerY;
        if (row < 0) // it left the view: there is no edge to drag
        {
            _autoScrollVelocityY = 0;
            return;
        }
        ResizeRowTo(pointerY, style, dataSource);

        float past = pointerY - RowDragGeometry.ScrollableBottom(scroll, style, dataSource);
        var settings = _inertialScroller.Settings;
        _autoScrollVelocityY = past > 0 && !dataSource.IsFixedRow(row) && settings.AutoScrollEdgeSize > 0
            ? Math.Max(0, settings.AutoScrollMaxSpeed) * Math.Min(1f, past / settings.AutoScrollEdgeSize)
            : 0;
        Redraw();
    }

    /// <summary>Returns whether the height changed.</summary>
    private bool ResizeRowTo(float pointerY, KumikoStyle style, KumikoSource dataSource)
    {
        object item = _resizeRowItem!;
        if (dataSource.IndexOfItem(item) < 0) return false; // it left the view meanwhile
        float height = RowResizeGeometry.Clamp(_resizeRowStartHeight + pointerY - _resizeRowStartY + _resizeRowScrolled, style);
        float current = dataSource.TryGetRowHeightOverride(item, out float set) ? set * style.TextScale : _resizeRowStartHeight;
        if (!InertialScroller.Differs(current, height)) return false;
        dataSource.SetRowHeight(item, height / style.TextScale); // kept as it is without the text scale (#367)
        return true;
    }

    /// <summary>One frame of autoscroll during a resize: the row grows by what the grid scrolls, until it is as tall as it may be.</summary>
    private bool StepRowResizeAutoScroll(ScrollState scroll, float seconds)
    {
        float step = _autoScrollVelocityY * seconds;
        _resizeRowScrolled += step;
        if (!ResizeRowTo(_resizeRowPointerY, _resizeRowStyle!, _resizeRowSource!))
        {
            _resizeRowScrolled -= step;
            _autoScrollVelocityY = 0;
            return false;
        }
        scroll.OffsetY += step; // the next frame measures the content, which grew by as much, and clamps the offset
        Redraw();
        return true;
    }

    /// <summary>Ends a resize; returns whether there was one. <paramref name="raise"/>: the user let go, so the event is raised.</summary>
    private bool EndRowResize(bool raise)
    {
        if (_resizeRowItem is not { } item) return false;
        var source = _resizeRowSource!;
        var style = _resizeRowStyle!;
        _resizeRowItem = null;
        _resizeRowSource = null;
        _resizeRowStyle = null;
        _autoScrollVelocityY = 0;
        if (raise) RaiseRowResized(item, _resizeRowStartHeight, style, source);
        return true;
    }

    private void RaiseRowResized(object item, float oldHeight, KumikoStyle style, KumikoSource dataSource)
    {
        Redraw();
        int row = dataSource.IndexOfItem(item);
        if (row < 0) return; // it left the view meanwhile
        float height = dataSource.RowLayout.GetCellHeight(row, style);
        if (InertialScroller.Differs(height, oldHeight))
            RowResized?.Invoke(this, new KumikoRowResizedEventArgs(row, item, oldHeight / style.TextScale, height / style.TextScale));
    }
}
