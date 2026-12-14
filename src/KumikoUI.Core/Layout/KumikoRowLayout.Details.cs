using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Layout;

// Row details (#341): an open panel is extra height of its row, below the cells. A row's height is the height of its
// cells plus the height of its panel, so everything that asks for rows (scroll extents, hit testing, ensure-visible)
// counts the panel; what draws or places cells asks for the cell height.
internal sealed partial class KumikoRowLayout
{
    // The first visible scrolling row as the last frame drew it, and how far it was scrolled. A panel that opens or
    // closes above it, or a row there that is given a height (#403), changes the content height: the next frame puts the
    // row back (see TakeDetailsAnchor).
    private int _anchorRow = -1;
    private float _anchorDelta, _anchorOffset;
    private bool _anchorMoved;

    private float _detailsWidth = -1f; // the width Auto panels were measured at

    private bool HasPanels => _source?.RowDetailsOrNull is { HasPanels: true };

    /// <summary>The height of the details panel of <paramref name="row"/> as laid out now; 0 when it shows none.</summary>
    public float GetDetailsHeight(int row, KumikoStyle style)
    {
        if (_source?.RowDetailsOrNull is not { HasPanels: true } details || (uint)row >= (uint)_source.RowCount ||
            _source.IsNonDataRow(row))
            return 0f;
        object item = _source.GetItem(row);
        if (!details.ShowsPanel(item)) return 0f;
        return PanelHeight(details, item);
    }

    /// <summary>
    /// The height of the cells of <paramref name="row"/>: <see cref="GetRowHeight"/> without its details panel, which is
    /// below them.
    /// </summary>
    public float GetCellHeight(int row, KumikoStyle style)
    {
        float height = GetRowHeight(row, style);
        float panel = HasPanels ? GetDetailsHeight(row, style) : 0f;
        return panel > 0 ? Math.Max(1f, height - panel) : height;
    }

    private float PanelHeight(KumikoRowDetails details, object item)
    {
        if (details.HeightMode == KumikoRowDetailsHeightMode.Fixed) return details.HeightAt(_style!);
        return _items.TryGetValue(item, out var entry) && entry.Panel > 0 ? entry.Panel : details.ClampHeight(details.HeightAt(_style!), _style!);
    }

    /// <summary>
    /// The height of a data row from what is known of its item: 0 when it is not measured, shows no panel and was given no
    /// height.
    /// </summary>
    private float KnownHeight(object item, KumikoRowDetails? openDetails, out int stamp)
    {
        stamp = 0;
        bool open = openDetails != null && openDetails.ShowsPanel(item);
        bool uniform = IsBaseUniform; // the estimate is the height of the cells, always
        bool given = _source!.TryGetRowHeightOverride(item, out float height);
        if (!open && !given && uniform) return 0f;
        float cells = 0f;
        if (_items.TryGetValue(item, out var entry))
        {
            stamp = entry.Stamp;
            if (!uniform) cells = entry.Height;
        }
        if (given) cells = RowResizeGeometry.Clamp(height * _style!.TextScale, _style);
        return open ? (cells > 0 ? cells : _estimate) + PanelHeight(openDetails!, item) : cells;
    }

    /// <summary>
    /// The details of <paramref name="item"/>, shown by <paramref name="row"/> (-1 for none), opened or closed, or the row was
    /// given another height (#403).
    /// </summary>
    internal void OnItemHeightChanged(object item, int row)
    {
        MarkAnchorMoved();
        _version++;
        if (!_active || _mapDirty) return; // the next query reads the state of every row
        InvalidateItem(item);
        if ((uint)row >= (uint)_count || _stamps[row] == NonDataRow) return;
        _stamps[row] = 0;
        SetRowHeight(row, KnownHeight(item, _source!.RowDetailsOrNull, out _));
    }

    /// <summary>
    /// Several rows changed (panels, or heights that were set), or an option their heights depend on: read every row again
    /// before the next query.
    /// </summary>
    internal void OnHeightsReset()
    {
        MarkAnchorMoved();
        InvalidateAll();
        _mapDirty = true;
        _version++;
    }

    /// <summary>Whether the rows are all <see cref="KumikoStyle.RowHeight"/> tall but for their panels (the last style queried).</summary>
    private bool IsBaseUniform => _snapMode == KumikoRowHeightMode.Fixed && _snapResolver == null;

    /// <summary>The panel of every row is measured at <paramref name="width"/>: another width measures Auto panels again.</summary>
    private void SyncDetailsWidth(float width)
    {
        if (!InertialScroller.Differs(width, _detailsWidth)) return;
        bool first = _detailsWidth < 0;
        _detailsWidth = width;
        if (!first && _source?.RowDetailsOrNull is { HasPanels: true, HeightMode: KumikoRowDetailsHeightMode.Auto })
            InvalidateAll();
    }

    // ── Scroll anchoring ─────────────────────────────────────────

    /// <summary>The frame's rows are laid out at <paramref name="offsetY"/>: remember the first visible scrolling row.</summary>
    internal void RememberAnchor(float offsetY, KumikoStyle style)
    {
        _anchorMoved = false;
        _anchorRow = GetScrollRowAt(offsetY, style);
        _anchorDelta = offsetY - GetScrollTop(_anchorRow, style);
        _anchorOffset = offsetY;
    }

    private void MarkAnchorMoved() => _anchorMoved = _anchorRow >= 0;

    private void ForgetAnchor()
    {
        _anchorRow = -1;
        _anchorMoved = false;
    }

    /// <summary>
    /// The offset that keeps the rows on screen still after panels opened or closed, or rows were given heights, since the
    /// last frame: the first visible row of that frame where it was (at the top when its panel, scrolled halfway, closed). False when no
    /// panel changed, the grid was scrolled since, or the view changed.
    /// </summary>
    internal bool TakeDetailsAnchor(float offsetY, KumikoStyle style, out float offset)
    {
        offset = offsetY;
        if (!_anchorMoved) return false;
        _anchorMoved = false;
        if (PendingScrollTarget != null || InertialScroller.Differs(offsetY, _anchorOffset) ||
            _anchorRow < FrozenRowCount || _anchorRow >= (_source?.RowCount ?? 0) - FixedBottomRowCount)
            return false;
        float delta = _anchorDelta < GetRowHeight(_anchorRow, style) ? _anchorDelta : 0f;
        offset = GetScrollTop(_anchorRow, style) + delta;
        return InertialScroller.Differs(offset, offsetY);
    }
}
