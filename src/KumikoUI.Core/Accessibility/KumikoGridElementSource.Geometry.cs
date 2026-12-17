using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// Where the grid's elements are, from the layout helpers the renderer, the hit tester and the scroller share, clipped to what
/// can be seen: a cell behind a frozen column, a pinned group header or the pinned footer has only its visible part, or none.
/// </summary>
public sealed partial class KumikoGridElementSource
{
    /// <summary>The horizontal bands of the grid, in viewport coordinates.</summary>
    private readonly record struct RowBands(float HeaderTop, float RowsTop, float FrozenBottom, float PinnedBottom, float ScrollBottom, float ClipBottom, bool IsFooterPinned);

    private RowBands MeasureRows()
    {
        var (source, style) = (Source, Style);
        var geometry = KumikoGridGeometry.Compute(style, source);
        float rowsTop = geometry.ViewportDataAreaTop;
        float frozenBottom = rowsTop + source.RowLayout.GetFrozenHeight(style);
        float clipBottom = Scroll.ViewportHeight - KumikoGridGeometry.PinnedBottomHeight(style, source);
        float scrollBottom = source.FixedBottomRowCount > 0 ? source.RowLayout.GetBottomBandTop(rowsTop, Scroll, style) : clipBottom;
        float pinnedBottom = PinnedGroupHeaders.Compute(source, style, frozenBottom, Scroll.OffsetY, source.FixedTopRowCount, _pinned);
        return new RowBands(geometry.GroupPanelHeight, rowsTop, frozenBottom, pinnedBottom, MathF.Min(scrollBottom, clipBottom), clipBottom,
            style.GetPinnedBottomSummaryHeight(source.BottomSummaryCount) > 0);
    }

    private bool IsPinned(int row, out float y)
    {
        foreach (var pinned in _pinned)
        {
            if (pinned.Row != row) continue;
            y = pinned.Y;
            return true;
        }
        y = 0;
        return false;
    }

    /// <summary>A row with its details panel.</summary>
    private KumikoRect RowBounds(int row, in RowBands bands) =>
        RowPart(row, KumikoScroller.GetRowHeight(Source, Style, row), bands);

    /// <summary>The cells of a row, without the details panel below them (#341).</summary>
    private KumikoRect CellRowBounds(int row, in RowBands bands) => RowPart(row, Source.RowLayout.GetCellHeight(row, Style), bands);

    private KumikoRect RowPart(int row, float height, in RowBands bands)
    {
        if (IsPinned(row, out float pinnedY)) return Band(pinnedY, Style.RowHeight, bands.FrozenBottom, bands.ScrollBottom);
        bool fixedTop = row < Source.FixedTopRowCount, fixedBottom = row >= Source.RowCount - Source.FixedBottomRowCount;
        return Band(KumikoScroller.GetRowY(Source, Style, Scroll, row), height,
            fixedTop || fixedBottom ? bands.RowsTop : bands.PinnedBottom, fixedTop || fixedBottom ? bands.ClipBottom : bands.ScrollBottom);
    }

    private KumikoRect SummaryBounds(int band, in RowBands bands)
    {
        float height = Style.SummaryRowHeight;
        if (band > 0)
            return Band(bands.RowsTop - KumikoGridGeometry.NewRowHeight(Style, Source, KumikoNewRowPosition.Top) -
                (Source.TopSummaryCount - band + 1) * height, height, 0, bands.ClipBottom);
        int index = -band - 1;
        if (bands.IsFooterPinned) return Band(bands.ClipBottom + index * height, height, 0, Scroll.ViewportHeight);
        float top = LoadMoreRowLayout.GetTop(Source, Style, bands.RowsTop, Scroll.OffsetY) + KumikoGridGeometry.BottomSummaryOffset(Style, Source);
        return Band(top + index * height, height, bands.FrozenBottom, bands.ClipBottom);
    }

    private KumikoRect LoadMoreBounds(in RowBands bands) =>
        Band(LoadMoreRowLayout.GetTop(Source, Style, bands.RowsTop, Scroll.OffsetY), LoadMoreRowLayout.GetHeight(Source, Style),
            bands.FrozenBottom, bands.ClipBottom);

    /// <summary>The visible part of a full-width band.</summary>
    private KumikoRect Band(float y, float height, float clipTop, float clipBottom)
    {
        float top = MathF.Max(y, clipTop), bottom = MathF.Min(y + height, clipBottom);
        return bottom > top ? new KumikoRect(0, top, Scroll.ViewportWidth, bottom - top) : KumikoRect.Empty;
    }

    /// <summary>The visible x range of a column: inside its pane, beside the row drag handle.</summary>
    private (float X, float Width) ColumnBounds(int column)
    {
        var (source, style) = (Source, Style);
        float x = KumikoScroller.GetColumnX(source.Columns, style, Scroll, column);
        if (float.IsNaN(x)) return (0, 0);
        var (left, right) = FrozenPanes.GetWidths(source.Columns);
        float start = 0, end = Scroll.ViewportWidth;
        if (style.ShowRowDragHandle)
        {
            if (style.RowDragHandlePosition == DragHandlePosition.Left) start = style.RowDragHandleWidth;
            else end -= style.RowDragHandleWidth;
        }
        var col = source.Columns[column];
        if (col.Pane == ColumnFreezeMode.None)
        {
            start += left;
            end -= right;
        }
        float from = MathF.Max(x, start), to = MathF.Min(x + col.Width, end);
        return to > from ? (from, to - from) : (0, 0);
    }

    private KumikoRect CellBounds(int column, in KumikoRect row)
    {
        var (x, width) = ColumnBounds(column);
        return width > 0 && !IsEmpty(row) ? new KumikoRect(x, row.Y, width, row.Height) : KumikoRect.Empty;
    }

    private KumikoRect HeaderRowBounds()
    {
        var bands = KumikoGridGeometry.Compute(Style, Source);
        return Band(bands.GroupPanelHeight + bands.ColumnHeaderTop, bands.ColumnHeaderBottom - bands.ColumnHeaderTop, 0, Scroll.ViewportHeight);
    }

    /// <summary>The zoom of the grid's content: the bounds of nodes, and the points asked for, are in the control's units.</summary>
    private static KumikoRect Zoomed(in KumikoRect rect, float zoom) =>
        zoom == 1f ? rect : new KumikoRect(rect.X * zoom, rect.Y * zoom, rect.Width * zoom, rect.Height * zoom);

    private KumikoRect ChipBounds(int chip) =>
        Input.HitTester.RenderedRegions is { } rendered && rendered.Matches(Source.GroupDescriptions, Style.GroupPanelHeight)
            ? Clip(rendered.Chips[chip].Bounds, new KumikoRect(0, 0, Scroll.ViewportWidth, Style.GroupPanelHeight))
            : KumikoRect.Empty;

    private KumikoRect ButtonBounds(in Element element, ActionButtonsCellRenderer cell)
    {
        var bounds = KumikoInputController.InteractiveBounds(_grid, element.Row, element.Column);
        var button = ActionButtonLayout.ComputeButtonRect(bounds, cell.Buttons.Count, element.Index, cell.CellPadding, cell.ButtonSpacing);
        return Clip(button, CellBounds(element.Column, CellRowBounds(element.Row, MeasureRows())));
    }

    private static KumikoRect Clip(in KumikoRect rect, in KumikoRect area)
    {
        float left = MathF.Max(rect.X, area.X), top = MathF.Max(rect.Y, area.Y);
        float right = MathF.Min(rect.Right, area.Right), bottom = MathF.Min(rect.Bottom, area.Bottom);
        return right > left && bottom > top ? new KumikoRect(left, top, right - left, bottom - top) : KumikoRect.Empty;
    }

    private static bool IsEmpty(in KumikoRect rect) => rect.Width <= 0 || rect.Height <= 0;

    // ── From a point to an element ───────────────────────────────

    /// <inheritdoc/>
    public KumikoSemanticId HitTest(float x, float y)
    {
        float zoom = _grid.ContentZoom;
        (x, y) = (x / zoom, y / zoom);
        if (x < 0 || y < 0 || x >= Scroll.ViewportWidth || y >= Scroll.ViewportHeight + Scroll.PagerHeight) return default;

        if (Input.PopupManager.HitTest(x, y) is { } popup) return ItemAt(popup, x, y) is { IsEmpty: false } item ? item : PopupId(popup);
        if (_grid.EditSession is { IsEditing: true, ActiveEditor: { } editor } && editor.HitTest(x, y))
            return ItemAt(editor, x, y) is { IsEmpty: false } item ? item : EditorId();

        // As a finger: the scroll bars over the rows' edges are no elements, so the cell below them is the answer
        var hit = Input.HitTester.HitTestCore(x, y, Scroll, Style, Source.Columns, Source.RowCount, Source, KumikoPointerDeviceType.Touch);
        switch (hit.Region)
        {
            case HitRegion.GroupPanelChip or HitRegion.GroupPanelChipRemove
                when hit.GroupDescriptionIndex >= 0 && hit.GroupDescriptionIndex < Source.GroupDescriptions.Count:
                return ChipId(Source.GroupDescriptions[hit.GroupDescriptionIndex]);
            case HitRegion.HeaderCell or HitRegion.HeaderResizeGrip or HitRegion.HeaderFilterIcon or HitRegion.HeaderMenuButton:
                return ColumnAt(x) is { } header ? HeaderId(header) : HeaderRowId; // a grip also covers the edge of its neighbor
            case HitRegion.BandHeader or HitRegion.BandResizeGrip or HitRegion.SelectAllCorner:
                return HeaderRowId;
            case HitRegion.FilterRowCell or HitRegion.FilterRowOperator or HitRegion.FilterRowClear:
                return ColumnAt(x) is { } filter && HasFilterCell(filter) ? FilterCellId(filter) : FilterRowId;
            case HitRegion.NewItemRow:
                return !_grid.EditSession.IsNewItemPending ? NewRowButtonId
                    : ColumnAt(x) is { IsChrome: false } added ? NewRowCellId(added) : NewRowId;
            case HitRegion.FilterPanel:
                return FilterTextId;
            case HitRegion.FilterPanelClearAll:
                return Input.CanClearFromPanel(Style, Source) ? ClearFiltersId : FilterTextId;
            case HitRegion.Pager when Pager is { } pager:
                return ItemAt(pager, x, y) is { IsEmpty: false } pagerItem ? pagerItem : PopupId(pager);
            case HitRegion.GroupHeaderRow or HitRegion.GroupChevron:
                return CellId(hit.RowIndex, null);
            case HitRegion.Cell or HitRegion.TreeExpander or HitRegion.RowDetailsToggle:
                return CellAt(hit.RowIndex, x, y);
            case HitRegion.RowDragHandle or HitRegion.SwipeItem or HitRegion.RowDetails:
                return RowId(hit.RowIndex);
            case HitRegion.GroupSummaryRow:
                return ColumnAt(x) is { } summary ? CellId(hit.RowIndex, summary) : RowId(hit.RowIndex);
            case HitRegion.TableSummaryRow:
                return SummaryAtPoint(x, y);
            case HitRegion.LoadMoreRow:
                return LoadMoreId;
            default:
                return y < KumikoGridGeometry.Compute(Style, Source).GroupPanelHeight ? GroupPanelId : Root;
        }
    }

    private KumikoSemanticId ItemAt(DrawnComponent component, float x, float y)
    {
        if (component is not IDrawnSemantics drawn) return default;
        _items.Clear();
        drawn.GetSemanticItems(_items);
        foreach (int item in _items)
            if (drawn.TryGetSemanticItem(item, out var info) && info.Bounds.Contains(x, y)) return ItemId(component, item);
        return default;
    }

    private KumikoSemanticId CellAt(int row, float x, float y)
    {
        if (ColumnAt(x) is not { } column) return RowId(row);
        if (KumikoInputController.ActionButtonsOf(column) is { } cell)
        {
            var bounds = KumikoInputController.InteractiveBounds(_grid, row, IndexOf(Source.Columns, column));
            int button = ActionButtonLayout.IndexAt(bounds, cell.Buttons.Count, cell.CellPadding, cell.ButtonSpacing, x, y);
            if (button >= 0) return CellButtonId(row, column, button);
        }
        if (HasLink(row, column)) return LinkId(row, column);
        return CellId(row, column);
    }

    private KumikoSemanticId SummaryAtPoint(float x, float y)
    {
        var bands = MeasureRows();
        for (int i = 1; i <= Math.Max(Source.TopSummaryCount, Source.BottomSummaryCount); i++)
        {
            int band = i <= Source.BottomSummaryCount && SummaryBounds(-i, bands).Contains(x, y) ? -i
                : i <= Source.TopSummaryCount && SummaryBounds(i, bands).Contains(x, y) ? i
                : 0;
            if (band != 0) return ColumnAt(x) is { } column ? SummaryCellId(band, column) : SummaryRowId(band);
        }
        return Root;
    }

    private KumikoColumn? ColumnAt(float x)
    {
        var columns = Source.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            var (left, width) = ColumnBounds(i);
            if (width > 0 && x >= left && x < left + width) return columns[i];
        }
        return null;
    }
}
