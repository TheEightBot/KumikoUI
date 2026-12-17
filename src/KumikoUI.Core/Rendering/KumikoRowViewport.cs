using KumikoUI.Core.Models;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// The rows a grid laid out in its last frame: the range on screen and where each row sits, in the control's
/// coordinates. It is how a pane drawn beside the grid on the same surface (a Gantt chart's task bars, a pivot grid's
/// row headers) shares the grid's vertical scrolling and row virtualization: it draws rows <see cref="FirstRow"/> to
/// <see cref="LastRow"/> (plus the fixed rows) at <see cref="GetRowTop"/> with <see cref="GetRowHeight"/>, clipped
/// to <see cref="RowsTop"/>..<see cref="RowsBottom"/>, and scrolls by changing the <see cref="ScrollState"/> it shares
/// with the grid. Read it from <see cref="KumikoRenderer.RowViewport"/>.
/// </summary>
/// <remarks>
/// It describes the rows at rest: a transition in progress (a group sliding open) moves the grid's rows for a few
/// frames, and a sibling pane draws them where they settle. Reading it allocates nothing.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoRowViewport
{
    private KumikoSource? _source;
    private KumikoStyle? _style;
    private float _groupPanelOffset, _dataAreaTop, _bottomBandTop;

    internal KumikoRowViewport()
    {
    }

    /// <summary>Whether a frame has been laid out yet; before the first one the range is empty.</summary>
    public bool IsValid => _source != null;

    /// <summary>The number of rows in the grid's view (data rows, group header rows and group summary rows).</summary>
    public int RowCount => _source?.RowCount ?? 0;

    /// <summary>
    /// The number of rows fixed at the top of the data area whatever the scroll offset: the rows pinned to the top, then
    /// the frozen rows (<see cref="KumikoSource.FixedTopRowCount"/>).
    /// </summary>
    public int FrozenRowCount { get; private set; }

    /// <summary>
    /// The number of rows fixed at the bottom of the rows whatever the scroll offset, the last rows of the view
    /// (<see cref="KumikoSource.FixedBottomRowCount"/>). They are drawn from <see cref="ScrollingRowsBottom"/> on.
    /// </summary>
    public int FixedBottomRowCount { get; private set; }

    /// <summary>The first scrolling row on screen; greater than <see cref="LastRow"/> when none is.</summary>
    public int FirstRow { get; private set; }

    /// <summary>The last scrolling row on screen; less than <see cref="FirstRow"/> when none is.</summary>
    public int LastRow { get; private set; } = -1;

    /// <summary>The top of the data area (below the header and top summaries), in control coordinates.</summary>
    public float RowsTop { get; private set; }

    /// <summary>The top of the scrolling rows (below the frozen rows), in control coordinates.</summary>
    public float ScrollingRowsTop { get; private set; }

    /// <summary>
    /// The bottom of the scrolling rows, in control coordinates: the top of the rows fixed at the bottom, or
    /// <see cref="RowsBottom"/> when there are none.
    /// </summary>
    public float ScrollingRowsBottom { get; private set; }

    /// <summary>The bottom of the data area (above a pinned footer), in control coordinates.</summary>
    public float RowsBottom { get; private set; }

    /// <summary>The vertical scroll offset the frame was laid out at.</summary>
    public float OffsetY { get; private set; }

    /// <summary>The top of <paramref name="row"/>, in control coordinates; fixed rows do not move with the scroll.</summary>
    /// <param name="row">A row index in the grid's view.</param>
    /// <returns>The row's top edge; it may lie outside <see cref="RowsTop"/>..<see cref="RowsBottom"/>.</returns>
    public float GetRowTop(int row) =>
        _source is { } source && _style is { } style
            ? source.RowLayout.GetRowY(row, _dataAreaTop, OffsetY, _bottomBandTop, style) + _groupPanelOffset
            : 0f;

    /// <summary>The height of <paramref name="row"/> (rows can differ with variable row height).</summary>
    /// <param name="row">A row index in the grid's view.</param>
    /// <returns>The row's height, in logical units.</returns>
    public float GetRowHeight(int row) =>
        _source is { } source && _style is { } style ? source.RowLayout.GetRowHeight(row, style) : 0f;

    /// <summary>Records a frame's layout; called by the renderer while it lays the frame out.</summary>
    internal void Update(KumikoSource source, KumikoStyle style, float groupPanelOffset, float dataAreaTop,
        float scrollingRowsTop, float dataClipBottom, float offsetY, int frozenRowCount, int firstRow, int lastRow,
        int fixedBottomRowCount, float bottomBandTop)
    {
        _source = source;
        _style = style;
        _groupPanelOffset = groupPanelOffset;
        _dataAreaTop = dataAreaTop;
        RowsTop = dataAreaTop + groupPanelOffset;
        ScrollingRowsTop = scrollingRowsTop + groupPanelOffset;
        RowsBottom = dataClipBottom + groupPanelOffset;
        OffsetY = offsetY;
        FrozenRowCount = frozenRowCount;
        FixedBottomRowCount = fixedBottomRowCount;
        _bottomBandTop = bottomBandTop;
        ScrollingRowsBottom = Math.Min(dataClipBottom, bottomBandTop) + groupPanelOffset;
        FirstRow = firstRow;
        LastRow = lastRow;
    }
}
