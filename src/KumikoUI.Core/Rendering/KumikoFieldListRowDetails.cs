using System.Text;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// A details panel that lists columns as labels and values: without any setting, the columns you hid. The values are
/// formatted as in cells and wrap, so a panel with <see cref="KumikoRowDetailsHeightMode.Auto"/> height fits them.
/// </summary>
/// <remarks>
/// It uses the grid's cell font and colors. One instance can serve several grids. Selection, row details and image columns
/// have no text and are never listed.
/// </remarks>
public sealed class KumikoFieldListRowDetails : IKumikoRowDetailsRenderer
{
    private const float ColumnGap = 24f;
    private const float LabelGap = 8f;

    private readonly KumikoPaint _label = new();
    private readonly KumikoPaint _value = new();

    /// <summary>
    /// The columns to list, in order. They do not have to be among the grid's columns. Null (the default): the grid's
    /// columns that are not visible.
    /// </summary>
    public IReadOnlyList<KumikoColumn>? Columns { get; set; }

    /// <summary>How many fields are side by side, filled row by row. Default: 1. Fewer are used where a field would be narrower than 120 pixels.</summary>
    public int FieldColumns { get; set; } = 1;

    /// <summary>The width of the labels. Default: 140. A label never takes more than half of its field.</summary>
    public float LabelWidth { get; set; } = 140f;

    /// <summary>The space between the panel's edges and the fields. Default: 12.</summary>
    public float Padding { get; set; } = 12f;

    /// <summary>The space between lines of fields. Default: 4.</summary>
    public float LineSpacing { get; set; } = 4f;

    /// <summary>The color of the labels. Null (the default): <see cref="KumikoStyle.SummaryRowLabelColor"/>.</summary>
    public KumikoColor? LabelColor { get; set; }

    /// <inheritdoc />
    public float Measure(IDrawingContext ctx, in KumikoRowDetailsContext context) => Layout(ctx, in context, draw: false);

    /// <inheritdoc />
    public void Render(IDrawingContext ctx, in KumikoRowDetailsContext context) => Layout(ctx, in context, draw: true);

    /// <inheritdoc />
    public string? GetAccessibleText(in KumikoRowDetailsContext context)
    {
        ArgumentNullException.ThrowIfNull(context.Source);
        var columns = Columns ?? context.Source.Columns;
        var text = new StringBuilder();
        for (int i = 0; i < columns.Count; i++)
        {
            if (!IsListed(columns[i])) continue;
            if (text.Length > 0) text.Append(", ");
            text.Append(columns[i].Header).Append(": ").Append(GetText(in context, columns[i]));
        }
        return text.Length == 0 ? null : text.ToString();
    }

    private bool IsListed(KumikoColumn column) =>
        (Columns != null || !column.IsShown) && !column.IsChrome && column.ColumnType != KumikoColumnType.Image;

    private static string GetText(in KumikoRowDetailsContext context, KumikoColumn column)
    {
        // The cached text follows changes of the source's own columns only
        var own = context.Source.Columns;
        for (int i = 0; i < own.Count; i++)
            if (ReferenceEquals(own[i], column)) return context.Source.GetCachedCellText(context.RowIndex, context.DataItem, column, out _);
        return context.Source.GetCellDisplayText(context.RowIndex, column);
    }

    /// <summary>Places the fields line by line, drawing them when asked to; returns the height of the panel.</summary>
    private float Layout(IDrawingContext ctx, in KumikoRowDetailsContext context, bool draw)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(context.Source);
        var style = context.Style;
        _value.Color = style.CellTextColor;
        _value.Font = style.CellFont;
        _label.Color = LabelColor ?? style.SummaryRowLabelColor;
        _label.Font = style.CellFont;

        var bounds = context.Bounds;
        float padding = Math.Max(0, Padding);
        float width = Math.Max(0, bounds.Width - 2 * padding);
        int perLine = Math.Clamp(FieldColumns, 1, Math.Max(1, (int)((width + ColumnGap) / (120f + ColumnGap))));
        float fieldWidth = (width - ColumnGap * (perLine - 1)) / perLine;
        float labelWidth = Math.Clamp(LabelWidth, 0, fieldWidth / 2);
        float valueLeft = labelWidth > 0 ? labelWidth + LabelGap : 0;
        float valueWidth = Math.Max(1, fieldWidth - valueLeft);
        float textHeight = ctx.GetFontMetrics(_value).LineHeight;

        var columns = Columns ?? context.Source.Columns;
        float y = bounds.Y + padding;
        int inLine = 0;
        float lineHeight = 0;
        bool any = false;
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (!IsListed(column)) continue;
            if (inLine == perLine)
            {
                y += lineHeight + LineSpacing;
                inLine = 0;
                lineHeight = 0;
            }

            string text = GetText(in context, column);
            float height = Math.Max(textHeight, ctx.MeasureText(text, _value, valueWidth, KumikoTextWrap.Word).Height);
            if (draw)
            {
                float x = bounds.X + padding + inLine * (fieldWidth + ColumnGap);
                if (labelWidth > 0)
                    ctx.DrawTextInRect(column.Header, new KumikoRect(x, y, labelWidth, textHeight), _label,
                        KumikoTextAlignment.Left, KumikoVerticalAlignment.Top, clip: true);
                ctx.DrawTextInRect(text, new KumikoRect(x + valueLeft, y, valueWidth, height), _value,
                    KumikoTextAlignment.Left, KumikoVerticalAlignment.Top, clip: true, KumikoTextWrap.Word);
            }
            lineHeight = Math.Max(lineHeight, height);
            inLine++;
            any = true;
        }
        return (any ? y + lineHeight : y) + padding - bounds.Y;
    }
}
