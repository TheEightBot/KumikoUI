using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>The header bands stacked over the column headers (#346).</summary>
public sealed partial class KumikoRenderer
{
    private readonly KumikoPaint _bandText = new() { IsAntiAlias = true };
    private readonly KumikoPaint _bandBackground = new();

    // The source of this frame while it has bands, else null: every header cell then starts at the top.
    private KumikoSource? _bandSource;
    private int _bandDepth;
    private float _bandHeight;

    // The columns of a dragged band, placed where its ghost draws them; reused every frame.
    private readonly List<(KumikoColumn Column, float X, int OriginalIndex)> _bandGhostCols = new();

    private void BeginBandsFrame(KumikoSource dataSource, KumikoStyle style)
    {
        _bandDepth = dataSource.BandDepth;
        _bandSource = _bandDepth > 0 ? dataSource : null;
        _bandHeight = Math.Max(0f, style.BandHeaderHeight);
    }

    /// <summary>Top of the column header row, where the sort, filter and menu glyphs are placed.</summary>
    private float ColumnHeaderTop => _frame.Bands.ColumnHeaderTop;

    /// <summary>Bottom of the column header row.</summary>
    private float ColumnHeaderBottom => _frame.Bands.ColumnHeaderBottom;

    /// <summary>How far the header glyphs, placed for a row <see cref="KumikoStyle.HeaderHeight"/> tall, move down to stay in the middle of this one.</summary>
    private float HeaderGlyphOffset(KumikoStyle style) =>
        ColumnHeaderTop + (ColumnHeaderBottom - ColumnHeaderTop - style.HeaderHeight) / 2;

    /// <summary>
    /// Top of <paramref name="column"/>'s header cell: below its innermost band. A column in fewer bands than others
    /// reaches up over the band rows it has no band in.
    /// </summary>
    private float HeaderCellTop(KumikoColumn column) =>
        _bandSource == null ? 0f : _bandSource.BandLevelOf(column) * _bandHeight;

    /// <summary>
    /// Draws the band cells over the columns of one pane, outermost row first. A label is placed in the part of its cell
    /// that is on screen, so a wide band stays labeled while it scrolls. Allocation-free.
    /// </summary>
    /// <param name="ctx">Where to draw.</param>
    /// <param name="cols">The pane's columns on screen, in on-screen order.</param>
    /// <param name="scroll">The scroll state, or null when the X positions already are screen positions.</param>
    /// <param name="style">The grid style.</param>
    /// <param name="firstLevel">The first band row to draw.</param>
    /// <param name="clipLeft">Left edge of the part on screen.</param>
    /// <param name="clipWidth">Width of the part on screen.</param>
    /// <param name="labelsOnly">Whether to leave out the background, for the drag ghost.</param>
    private void DrawBandCells(IDrawingContext ctx, List<(KumikoColumn Column, float X, int OriginalIndex)> cols,
        ScrollState? scroll, KumikoStyle style, int firstLevel, float clipLeft, float clipWidth, bool labelsOnly = false)
    {
        if (_bandSource is not { } source || _bandHeight <= 0f) return;

        // The lines last: the background of a neighboring cell would cover half of them
        for (int pass = 0; pass < 2; pass++)
        {
            for (int level = firstLevel; level < _bandDepth; level++)
            {
                float top = level * _bandHeight;
                for (int i = 0; i < cols.Count;)
                {
                    var band = source.BandAt(cols[i].Column, level);
                    int first = i++;
                    if (band == null) continue;
                    while (i < cols.Count && source.BandAt(cols[i].Column, level) == band) i++;

                    var (lastColumn, lastX, _) = cols[i - 1];
                    float left = ScreenX(cols[first].Column, cols[first].X);
                    float right = ScreenX(lastColumn, lastX) + lastColumn.Width;
                    if (pass == 0)
                    {
                        DrawBandCell(ctx, band, new KumikoRect(left, top, right - left, _bandHeight), clipLeft,
                            clipLeft + clipWidth, style, labelsOnly);
                        continue;
                    }

                    float bottom = top + _bandHeight;
                    var border = _paintCache.BandHeaderBorder;
                    ctx.DrawLine(left, bottom, right, bottom, border);
                    ctx.DrawLine(right, top, right, bottom, border);
                    // A band on the left draws this line itself; a column header reaching up there does not
                    if (first > 0 && source.BandAt(cols[first - 1].Column, level) == null)
                        ctx.DrawLine(left, top, left, bottom, border);
                }
            }
        }

        float ScreenX(KumikoColumn column, float x) => scroll == null ? x : ColumnScreenX(x, scroll, column.Pane);
    }

    /// <summary>The background of a band's cell and its label, within the part from <paramref name="clipLeft"/> to <paramref name="clipRight"/>.</summary>
    private void DrawBandCell(IDrawingContext ctx, KumikoColumnBand band, KumikoRect rect, float clipLeft, float clipRight,
        KumikoStyle style, bool labelOnly)
    {
        var cellStyle = band.HeaderCellStyle;
        if (!labelOnly)
        {
            var background = _paintCache.BandHeaderBackground;
            if (cellStyle?.BackgroundColor is { } color)
            {
                background = _bandBackground;
                background.Color = color;
            }
            ctx.FillRect(rect, background);
        }

        var paint = _paintCache.BandHeaderText;
        if (cellStyle != null && (cellStyle.TextColor.HasValue || cellStyle.Font != null))
        {
            paint = _bandText;
            paint.Color = cellStyle.TextColor ?? style.BandHeaderTextColor;
            paint.Font = cellStyle.Font is { } own ? style.ScaleFont(own) : style.BandHeaderFont;
        }

        float padding = cellStyle?.Padding ?? style.HeaderPadding;
        float left = Math.Max(rect.X, clipLeft) + padding, right = Math.Min(rect.Right, clipRight) - padding;
        if (right > left && !string.IsNullOrEmpty(band.Header))
            ctx.DrawTextInRect(band.Header, new KumikoRect(left, rect.Y, right - left, rect.Height), paint,
                cellStyle?.TextAlignment ?? band.HeaderTextAlignment, KumikoVerticalAlignment.Center);
    }

    private void DrawPaneBands(IDrawingContext ctx, GridFrame f, ColumnFreezeMode pane,
        List<(KumikoColumn Column, float X, int OriginalIndex)> cols, ScrollState scroll, KumikoStyle style)
    {
        var (left, width) = pane switch
        {
            ColumnFreezeMode.Left => (f.HandleOffset, f.FrozenWidth),
            ColumnFreezeMode.Right => (f.RightFrozenLeft, f.RightFrozenWidth),
            _ => (f.ScrollClipLeft, f.ScrollClipWidth),
        };
        DrawBandCells(ctx, cols, scroll, style, 0, left, width);
    }

    /// <summary>
    /// Draws the ghost of a dragged band at <paramref name="dragScreenX"/>: its header with its columns' headers below.
    /// False when the drag moves a single column.
    /// </summary>
    private bool DrawBandDragOverlay(IDrawingContext ctx, IReadOnlyList<KumikoColumn> columns, int firstColumnIndex,
        float dragScreenX, KumikoStyle style, float lift)
    {
        if (_bandSource is not { } source || _inputController?.DragBand is not { } band) return false;
        int display = source.ToDisplayIndex(firstColumnIndex);
        if (display < 0) return false;
        int level = Array.IndexOf(source.BandNodeOf(columns[firstColumnIndex])?.Path ?? [], band);
        if (level < 0) return false;

        _bandGhostCols.Clear();
        float width = 0f;
        var shown = source.DisplayColumnArray;
        var (first, last) = source.BandCell(display, level);
        for (int i = first; i <= last; i++)
        {
            _bandGhostCols.Add((shown[i], dragScreenX + width, source.ToColumnIndex(i)));
            width += shown[i].Width;
        }

        float top = level * _bandHeight;
        DrawGhostFrame(ctx, new KumikoRect(dragScreenX, top, width, ColumnHeaderBottom - top), lift);
        DrawBandCells(ctx, _bandGhostCols, null, style, level, dragScreenX, width, labelsOnly: true);
        foreach (var (column, x, index) in _bandGhostCols)
        {
            float cellTop = HeaderCellTop(column), height = ColumnHeaderBottom - cellTop;
            DrawHeaderContent(ctx, column, index, new KumikoRect(x, cellTop, column.Width, height),
                new KumikoRect(x + style.CellPadding, cellTop, GhostTextWidth(column, style), height), style,
                column.HeaderCellStyle, _paintCache.HeaderText);
        }
        return true;
    }

    /// <summary>
    /// <see cref="AutoFitColumn"/> for every column on screen in the cell of <paramref name="band"/> over
    /// <c>Columns[columnIndex]</c>, then wide enough together for the band's own header.
    /// </summary>
    internal void AutoFitBand(KumikoColumnBand band, int columnIndex, KumikoSource dataSource, IDrawingContext measuringContext,
        KumikoStyle style)
    {
        int display = dataSource.ToDisplayIndex(columnIndex);
        if (display < 0) return;
        int level = Array.IndexOf(dataSource.BandNodeOf(dataSource.Columns[columnIndex])?.Path ?? [], band);
        if (level < 0) return;

        var columns = dataSource.DisplayColumnArray;
        var (first, last) = dataSource.BandCell(display, level);
        for (int i = first; i <= last; i++)
            AutoFitColumn(columns[i], dataSource, measuringContext, style);

        // Inner bands first, so widening for an outer one keeps them whole
        for (int l = dataSource.BandDepth - 1; l >= level; l--)
        {
            for (int i = first; i <= last;)
            {
                var (cellFirst, cellLast) = dataSource.BandCell(i, l);
                if (dataSource.BandAt(columns[i], l) is { } cell)
                    WidenForBand(columns, cellFirst, cellLast, _layout.MeasureBandFitWidth(cell, measuringContext, style));
                i = cellLast + 1;
            }
        }
    }

    private static void WidenForBand(KumikoColumn[] columns, int first, int last, float needed)
    {
        float width = 0f;
        for (int i = first; i <= last; i++) width += columns[i].Width;
        if (width <= 0f || width >= needed) return;
        for (int i = first; i <= last; i++)
        {
            var column = columns[i];
            column.ApplyUserWidth(Math.Max(column.MinWidth, Math.Min(column.Width * needed / width, column.MaxWidth)));
        }
    }
}
