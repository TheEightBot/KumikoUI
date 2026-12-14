using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Draws the cells of a <see cref="KumikoColumnType.Hyperlink"/> column (#375): the display text in
/// <see cref="KumikoStyle.HyperlinkColor"/> (<see cref="KumikoStyle.HyperlinkHoverColor"/> under the pointer, the
/// selection's text color in a selected row) with an underline of the text's width. The grid registers one instance for
/// the column type. Opening the link is the input controller's job (it needs the row's data item), which asks this
/// renderer where the text is: only the text, not the whole cell, is the link.
/// </summary>
public sealed class HyperlinkCellRenderer : ICellRenderer, IInteractiveCellRenderer
{
    private const int MaxRemembered = 2048;
    private const float UnderlineOffset = 1.5f;

    // Where each drawn cell's text is, remembered when the cell is drawn. A key is a column and a row index, a value
    // is a pair of floats, so a steady-state frame allocates nothing; the table is cleared (and refilled by the next
    // frame) when it outgrows what a screen can show.
    private readonly Dictionary<(KumikoColumn Column, int Row), (float Left, float Width)> _drawn = new();
    private readonly KumikoPaint _textPaint = new();
    private readonly KumikoPaint _linePaint = new();

    /// <summary>The instance the input controller consults for columns without a renderer of their own.</summary>
    internal static HyperlinkCellRenderer Shared { get; } = new();

    /// <inheritdoc />
    public event EventHandler? RedrawRequested
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public void Render(IDrawingContext ctx, in CellRenderContext cell)
    {
        string text = cell.DisplayText;
        var bounds = cell.Bounds;
        if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0) return;

        float textWidth = Math.Min(ctx.MeasureText(text, cell.TextPaint).Width, bounds.Width);
        float left = cell.TextAlignment switch
        {
            KumikoTextAlignment.Right => bounds.Right - textWidth,
            KumikoTextAlignment.Center => bounds.X + (bounds.Width - textWidth) / 2f,
            _ => bounds.X,
        };
        if (_drawn.Count >= MaxRemembered) _drawn.Clear();
        _drawn[(cell.Column, cell.Row)] = (left, textWidth);

        var style = cell.Style;
        bool hovered = cell.PointerPosition is { } p && IsOver(left, textWidth, bounds, p.X, p.Y);
        var color = cell.IsSelected ? cell.TextPaint.Color
            : hovered && style.HyperlinkHoverColor is { } hover ? hover
            : style.HyperlinkColor;

        _textPaint.Color = color;
        _textPaint.Font = cell.TextPaint.Font;
        ctx.DrawTextInRect(text, bounds, _textPaint, cell.TextAlignment, KumikoVerticalAlignment.Center);

        if (style.HyperlinkUnderline)
        {
            var metrics = ctx.GetFontMetrics(_textPaint);
            float baseline = bounds.Y + bounds.Height / 2f + (metrics.Ascent + metrics.Descent) / -2f;
            float y = baseline + UnderlineOffset;
            _linePaint.Color = color;
            _linePaint.StrokeWidth = 1f;
            ctx.DrawLine(left, y, left + textWidth, y, _linePaint);
        }
    }

    /// <summary>
    /// Whether the point is over the link text of the cell the renderer last drew at <paramref name="row"/> in
    /// <paramref name="column"/>. A cell that has not been drawn yet counts as linked over its whole width, so a tap
    /// is never lost to a missing measurement.
    /// </summary>
    internal bool IsOverLink(KumikoColumn column, int row, KumikoRect bounds, float x, float y)
    {
        if (!_drawn.TryGetValue((column, row), out var drawn))
            return x >= bounds.X && x <= bounds.Right && y >= bounds.Y && y <= bounds.Bottom;
        return IsOver(drawn.Left, drawn.Width, bounds, x, y);
    }

    private static bool IsOver(float left, float width, KumikoRect bounds, float x, float y) =>
        x >= left && x <= left + width && y >= bounds.Y && y <= bounds.Bottom;

    bool IInteractiveCellRenderer.OnCellTap(KumikoRect cellRect, float x, float y, object? value) => false;

    bool IInteractiveCellRenderer.OnCellActivate(object? value) => false;
}
