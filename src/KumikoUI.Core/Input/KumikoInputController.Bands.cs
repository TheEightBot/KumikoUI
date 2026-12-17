using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Header bands (#346): resizing and dragging a band with its columns.
public sealed partial class KumikoInputController
{
    private KumikoColumnBand? _resizeBand;

    // The columns a band resize changes, with their widths when it started; reused between drags.
    private readonly List<(KumikoColumn Column, float StartWidth, bool Held)> _resizeBandColumns = new();

    /// <summary>
    /// The band being dragged with its columns, or the one last dragged while its header settles into place; null when
    /// the last header drag moved a single column. <see cref="DragColumnIndex"/> is the first column of its cell.
    /// </summary>
    internal KumikoColumnBand? DragBand { get; private set; }

    /// <summary>A press on a band's right edge: a double-click fits its columns, anything else starts a resize.</summary>
    private bool TryBeginBandResize(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSource dataSource)
    {
        if (hit.Region != HitRegion.BandResizeGrip || hit.Band is not { } band) return false;
        e.Handled = true;

        if (e.ClickCount == 2)
        {
            AutoFitColumnRequested?.Invoke(this,
                new AutoFitColumnEventArgs(hit.ColumnIndex, dataSource.Columns[hit.ColumnIndex]) { Band = band });
            return true;
        }

        _resizeBandColumns.Clear();
        var columns = dataSource.DisplayColumnArray;
        var (first, last) = dataSource.BandCell(dataSource.ToDisplayIndex(hit.ColumnIndex), hit.HeaderLevel);
        for (int i = first; i <= last; i++)
            if (KumikoHitTester.IsResizable(columns[i])) _resizeBandColumns.Add((columns[i], columns[i].Width, false));

        _isResizingColumn = true;
        _resizeBand = band;
        _resizeColumnIndex = -1;
        _resizeStartX = e.X;
        SetCursor(KumikoCursor.ResizeHorizontal);
        return true;
    }

    /// <summary>
    /// Shares the pointer's movement among the band's columns in proportion to the widths they started with; what a
    /// column cannot take, because it reached its minimum or maximum, goes to the others.
    /// </summary>
    private void ResizeBandColumns(float pointerX)
    {
        var sizes = _resizeBandColumns;
        float rest = pointerX - _resizeStartX, weight = 0f;
        for (int i = 0; i < sizes.Count; i++)
        {
            sizes[i] = sizes[i] with { Held = false };
            weight += sizes[i].StartWidth;
        }

        // Hold the columns that reach a limit one by one, then give each of the others its share of the rest
        for (int i = 0; i < sizes.Count; i++)
        {
            var (column, start, held) = sizes[i];
            float target = start + Share(start);
            float bounded = Math.Max(column.MinWidth, Math.Min(target, column.MaxWidth));
            if (held || Math.Abs(bounded - target) < 0.01f) continue;

            SetBandColumnWidth(column, bounded);
            sizes[i] = (column, start, true);
            rest -= bounded - start;
            weight -= start;
            i = -1; // the others now share a different amount
        }
        foreach (var (column, start, held) in sizes)
            if (!held) SetBandColumnWidth(column, start + Share(start));
        Redraw();

        float Share(float start) => weight > 0.01f ? rest * start / weight : 0f;
    }

    private static void SetBandColumnWidth(KumikoColumn column, float width)
    {
        if (MathF.Abs(column.Width - width) > 0.001f) column.ApplyUserWidth(width);
    }

    /// <summary>The release that ends a band resize: raises <see cref="ColumnResized"/> for every column that changed.</summary>
    private bool TryFinishBandResize(IReadOnlyList<KumikoColumn> columns)
    {
        if (_resizeBand == null) return false;
        _resizeBand = null;
        for (int i = 0; i < columns.Count; i++)
        {
            foreach (var (column, start, _) in _resizeBandColumns)
            {
                if (!ReferenceEquals(column, columns[i]) || MathF.Abs(column.Width - start) <= 0.01f) continue;
                ColumnResized?.Invoke(this, new ColumnResizedEventArgs(i, column));
                break;
            }
        }
        _resizeBandColumns.Clear();
        return true;
    }

    /// <summary>
    /// Whether a drag from <paramref name="hit"/> moves the header under it: a column's, or a band's with its columns.
    /// </summary>
    private bool CanDragHeader(KumikoHitTestResult hit, KumikoStyle style, KumikoSource dataSource) =>
        hit.Region == HitRegion.HeaderCell && (hit.Column?.AllowReorder == true || CanGroupByDrag(hit.Column, style, dataSource)) ||
        hit.Region == HitRegion.BandHeader && hit.Band?.AllowReorder == true;
}
