using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Draws the series of numbers in a cell as a small chart (#401): a line, columns or win/loss bars. The grid registers
/// one instance, configured by the column's <c>Sparkline*</c> members, for <see cref="KumikoColumnType.Sparkline"/>
/// columns; create your own and assign it to <see cref="KumikoColumn.CustomCellRenderer"/> to set the options on the
/// renderer instead.
/// </summary>
/// <remarks>
/// <para>
/// The cell value is a <c>double[]</c> (or <c>float[]</c>, <c>int[]</c>, <c>long[]</c>, <c>decimal[]</c>), a list of
/// numbers (<c>List&lt;double&gt;</c> or any <see cref="IReadOnlyList{T}"/>) or any other
/// <see cref="System.Collections.IEnumerable"/> of numbers. Null draws nothing and <see cref="double.NaN"/> is a gap
/// in a line and a missing bar. Arrays and lists are read without allocating; any other enumerable allocates its
/// enumerator for each cell drawn, so give the column an array or a list for a long or fast-changing series.
/// </para>
/// <para>
/// A series with more values than twice the cell's width in pixels is thinned: every n-th value is drawn, so
/// its peaks can be missed. The scale is each cell's own, unless the minimum and maximum are set.
/// </para>
/// </remarks>
public class SparklineCellRenderer : ICellRenderer
{
    private const float VerticalInset = 3f;
    private const float MarkerSize = 4f;
    private const float LineWidth = 1.5f;

    /// <summary>How the series is drawn. Default: <see cref="KumikoSparklineKind.Line"/>.</summary>
    public KumikoSparklineKind Kind { get; set; }

    /// <summary>The line, and the bars at or above zero. Null (the default) uses <see cref="KumikoStyle.SparklineColor"/>.</summary>
    public KumikoColor? Color { get; set; }

    /// <summary>The bars below zero and the lowest point's marker. Null (the default) uses <see cref="KumikoStyle.SparklineNegativeColor"/>.</summary>
    public KumikoColor? NegativeColor { get; set; }

    /// <summary>The value at the bottom. Null (the default) takes each cell's lowest value.</summary>
    public double? Minimum { get; set; }

    /// <summary>The value at the top. Null (the default) takes each cell's highest value.</summary>
    public double? Maximum { get; set; }

    /// <summary>Whether a line marks its first, last, highest and lowest points. Default: false.</summary>
    public bool ShowMarkers { get; set; }

    /// <summary>When true the options come from the column the cell belongs to, as the grid's own instance does.</summary>
    internal bool UsesColumnOptions { get; init; }

    private readonly KumikoPaint _linePaint = new() { StrokeWidth = LineWidth };
    private readonly KumikoPaint _fillPaint = new();
    private double[] _values = new double[32];
    private KumikoPoint[] _points = new KumikoPoint[32];

    /// <inheritdoc />
    public void Render(IDrawingContext ctx, in CellRenderContext cell)
    {
        int count = SparklineValues.Read(cell.Value, ref _values);
        var bounds = cell.Bounds;
        if (count == 0 || bounds.Width < 2f || bounds.Height < 2f) return;

        var column = cell.Column;
        var style = cell.Style;
        var kind = UsesColumnOptions ? column.SparklineKind : Kind;
        var positive = (UsesColumnOptions ? column.SparklineColor : Color) ?? style.SparklineColor;
        var negative = (UsesColumnOptions ? column.SparklineNegativeColor : NegativeColor) ?? style.SparklineNegativeColor;
        double? explicitMin = UsesColumnOptions ? column.SparklineMinimum : Minimum;
        double? explicitMax = UsesColumnOptions ? column.SparklineMaximum : Maximum;
        bool markers = UsesColumnOptions ? column.SparklineShowMarkers : ShowMarkers;

        // Thin a very long series to what the cell can show
        int stride = Math.Max(1, (count + (int)(bounds.Width * 2) - 1) / Math.Max(1, (int)(bounds.Width * 2)));
        int shown = (count + stride - 1) / stride;

        // The scale: the explicit bounds, else the range of the finite values (a column chart includes zero)
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < count; i += stride)
        {
            double v = _values[i];
            if (double.IsNaN(v) || double.IsInfinity(v)) continue;
            if (v < low) low = v;
            if (v > high) high = v;
        }
        if (double.IsPositiveInfinity(low)) return; // nothing but gaps

        if (kind == KumikoSparklineKind.Column)
        {
            low = Math.Min(low, 0);
            high = Math.Max(high, 0);
        }
        double min = explicitMin ?? low;
        double max = explicitMax ?? high;
        if (max < min) (min, max) = (max, min);

        var area = new KumikoRect(bounds.X, bounds.Y + VerticalInset, bounds.Width, Math.Max(1f, bounds.Height - VerticalInset * 2));
        switch (kind)
        {
            case KumikoSparklineKind.Line:
                DrawLine(ctx, area, shown, stride, min, max, markers, positive, negative);
                break;
            case KumikoSparklineKind.Column:
                DrawColumns(ctx, area, shown, stride, min, max, positive, negative);
                break;
            default:
                DrawWinLoss(ctx, area, shown, stride, positive, negative);
                break;
        }
    }

    private float YOf(KumikoRect area, double value, double min, double max)
    {
        if (max <= min) return area.Y + area.Height / 2f; // a flat series sits in the middle
        double t = (value - min) / (max - min);
        return area.Bottom - (float)(Math.Clamp(t, 0, 1) * area.Height);
    }

    private void DrawLine(IDrawingContext ctx, KumikoRect area, int shown, int stride, double min, double max,
        bool markers, KumikoColor positive, KumikoColor negative)
    {
        if (_points.Length < shown) Array.Resize(ref _points, Math.Max(shown, _points.Length * 2));
        _linePaint.Color = positive;
        _fillPaint.Color = positive;

        float step = shown > 1 ? area.Width / (shown - 1) : 0f;
        int runStart = -1;
        int filled = 0;
        int highAt = -1, lowAt = -1, firstAt = -1, lastAt = -1;
        double highValue = double.NegativeInfinity, lowValue = double.PositiveInfinity;
        for (int i = 0; i <= shown; i++)
        {
            double v = i < shown ? _values[i * stride] : double.NaN;
            bool gap = double.IsNaN(v) || double.IsInfinity(v);
            if (!gap)
            {
                float x = shown > 1 ? area.X + i * step : area.X + area.Width / 2f;
                _points[filled++] = new KumikoPoint(x, YOf(area, v, min, max));
                if (runStart < 0) runStart = filled - 1;
                if (firstAt < 0) firstAt = filled - 1;
                lastAt = filled - 1;
                if (v > highValue) { highValue = v; highAt = filled - 1; }
                if (v < lowValue) { lowValue = v; lowAt = filled - 1; }
                continue;
            }

            if (runStart >= 0)
            {
                int length = filled - runStart;
                if (length >= 2)
                    ctx.DrawPolyline(new ReadOnlySpan<KumikoPoint>(_points, runStart, length), _linePaint);
                else
                    DrawDot(ctx, _points[runStart], 3f, _fillPaint); // a single value between gaps
                runStart = -1;
            }
        }

        if (!markers || filled == 0) return;
        DrawDot(ctx, _points[firstAt], MarkerSize, _fillPaint);
        DrawDot(ctx, _points[lastAt], MarkerSize, _fillPaint);
        DrawDot(ctx, _points[highAt], MarkerSize, _fillPaint);
        _fillPaint.Color = negative;
        DrawDot(ctx, _points[lowAt], MarkerSize, _fillPaint);
    }

    private static void DrawDot(IDrawingContext ctx, KumikoPoint at, float size, KumikoPaint paint) =>
        ctx.FillRect(new KumikoRect(at.X - size / 2f, at.Y - size / 2f, size, size), paint);

    private void DrawColumns(IDrawingContext ctx, KumikoRect area, int shown, int stride, double min, double max,
        KumikoColor positive, KumikoColor negative)
    {
        float slot = area.Width / shown;
        float bar = Math.Max(1f, slot * 0.8f);
        float baseline = YOf(area, Math.Clamp(0, min, max), min, max);
        for (int i = 0; i < shown; i++)
        {
            double v = _values[i * stride];
            if (double.IsNaN(v) || double.IsInfinity(v)) continue;
            float y = YOf(area, v, min, max);
            float height = Math.Abs(y - baseline);
            if (height < 0.5f) continue;
            _fillPaint.Color = v < 0 ? negative : positive;
            ctx.FillRect(new KumikoRect(area.X + i * slot + (slot - bar) / 2f, Math.Min(y, baseline), bar, height), _fillPaint);
        }
    }

    private void DrawWinLoss(IDrawingContext ctx, KumikoRect area, int shown, int stride,
        KumikoColor positive, KumikoColor negative)
    {
        float slot = area.Width / shown;
        float bar = Math.Max(1f, slot * 0.8f);
        float middle = area.Y + area.Height / 2f;
        float half = Math.Max(1f, area.Height / 2f - 1f);
        for (int i = 0; i < shown; i++)
        {
            double v = _values[i * stride];
            if (double.IsNaN(v) || v == 0) continue;
            _fillPaint.Color = v < 0 ? negative : positive;
            float x = area.X + i * slot + (slot - bar) / 2f;
            ctx.FillRect(v < 0 ? new KumikoRect(x, middle + 1f, bar, half) : new KumikoRect(x, middle - 1f - half, bar, half), _fillPaint);
        }
    }
}
