using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Drawn tooltips (#344). The input controller arms a target when the pointer rests on a cell or header and its delay runs
// out; this decides, once, in the next frame (it needs a drawing context to measure text), whether to show, and draws the
// tooltip over the cells and under the popups. Showing lays the text out once; every later frame only draws.
public sealed partial class KumikoRenderer
{
    /// <summary>The space between a tooltip's text and its edge, and between the pointer and the tooltip, in pixels.</summary>
    private const float TooltipPaddingX = 8f, TooltipPaddingY = 5f, TooltipCornerRadius = 4f, TooltipPointerGap = 2f,
        TooltipPointerHeight = 18f, TooltipMargin = 4f;

    private readonly KumikoPaint _tooltipBackground = new() { IsAntiAlias = true };
    private readonly KumikoPaint _tooltipText = new() { IsAntiAlias = true };

    /// <summary>Decides whether an armed tooltip shows (once, when its delay ran out), then draws a visible one.</summary>
    private void PaintTooltip(IDrawingContext ctx, KumikoSource dataSource, ScrollState scroll, KumikoStyle style)
    {
        var controller = _inputController;
        if (controller == null) return;
        var t = controller.Tooltip;
        if (!t.HasTarget) return;

        if (t.ResolvePending)
        {
            t.ResolvePending = false;
            if (!ResolveTooltip(ctx, controller, t, dataSource, scroll, style))
            {
                controller.HideTooltip();
                return;
            }
        }

        if (!t.IsVisible) return;

        // The view moved under it, or something took the pointer's place: it goes
        if (t.ShownScrollX != scroll.OffsetX || t.ShownScrollY != scroll.OffsetY ||
            controller.PopupManager.HasActivePopups || !TooltipTargetStillShown(t, dataSource))
        {
            controller.HideTooltip();
            return;
        }

        var bounds = t.Bounds;
        ctx.FillRoundRect(bounds, TooltipCornerRadius, _tooltipBackground);
        ctx.DrawTextInRect(t.Text!, new KumikoRect(bounds.X + TooltipPaddingX, bounds.Y + TooltipPaddingY,
                bounds.Width - TooltipPaddingX * 2, bounds.Height - TooltipPaddingY * 2),
            _tooltipText, KumikoTextAlignment.Left, KumikoVerticalAlignment.Top, clip: false, KumikoTextWrap.Word);
    }

    /// <summary>Whether the row of a cell tooltip still shows the item it was shown for.</summary>
    private static bool TooltipTargetStillShown(KumikoTooltip t, KumikoSource dataSource)
    {
        if (t.Region != HitRegion.Cell) return true;
        return t.Row >= 0 && t.Row < dataSource.RowCount && ReferenceEquals(dataSource.GetItem(t.Row), t.ShownItem);
    }

    /// <summary>
    /// Works out the tooltip of the armed target: its text, whether that text is cut (in
    /// <see cref="KumikoTooltipMode.WhenTruncated"/> mode), <see cref="KumikoInputController.TooltipOpening"/>, then its
    /// size and place. Returns false when there is nothing to show.
    /// </summary>
    private bool ResolveTooltip(IDrawingContext ctx, KumikoInputController controller, KumikoTooltip t,
        KumikoSource dataSource, ScrollState scroll, KumikoStyle style)
    {
        var columns = dataSource.Columns;
        if ((uint)t.Column >= (uint)columns.Count) return false;
        var column = columns[t.Column];
        if (!column.IsShown || controller.PopupManager.HasActivePopups) return false;

        string? text;
        object? item = null;
        KumikoTooltipMode mode;
        if (t.Region == HitRegion.HeaderCell)
        {
            mode = controller.HeaderTooltipMode;
            if (mode == KumikoTooltipMode.Never) return false;
            text = column.HeaderTooltip ?? column.Header;
            if (mode == KumikoTooltipMode.WhenTruncated && !IsHeaderTextTruncated(ctx, column, dataSource, style)) return false;
        }
        else
        {
            int row = t.Row;
            if (row < 0 || row >= dataSource.RowCount || dataSource.IsNonDataRow(row)) return false;
            if (controller.IsEditingCell(row, t.Column)) return false; // the editor is on that cell
            mode = column.TooltipMode ?? controller.CellTooltipMode;
            if (mode == KumikoTooltipMode.Never) return false;
            item = dataSource.GetItem(row);
            string display = column.IsChrome
                ? string.Empty
                : dataSource.FormatCellValue(dataSource.GetCellValue(row, column), column);
            text = column.TooltipSelector != null ? column.TooltipSelector(item) : display;
            if (mode == KumikoTooltipMode.WhenTruncated && !IsCellTextTruncated(ctx, column, item, display, row, dataSource, style))
                return false;
        }

        if (string.IsNullOrEmpty(text)) return false;
        var args = new KumikoTooltipOpeningEventArgs(t.Region, t.Region == HitRegion.HeaderCell ? -1 : t.Row, column, item, text);
        if (controller.RaiseTooltipOpening(args) || string.IsNullOrEmpty(args.Text)) return false;
        text = args.Text;

        _tooltipBackground.Color = style.TooltipBackgroundColor;
        _tooltipText.Color = style.TooltipTextColor;
        _tooltipText.Font = style.TooltipFont;

        float viewportWidth = scroll.ViewportWidth, viewportHeight = scroll.ViewportHeight;
        float maxWidth = Math.Max(16f, Math.Min(style.TooltipMaxWidth, viewportWidth - TooltipMargin * 2) - TooltipPaddingX * 2);
        var size = ctx.MeasureText(text, _tooltipText, maxWidth, KumikoTextWrap.Word);
        if (size.Width <= 0 || size.Height <= 0) return false;

        float width = MathF.Ceiling(size.Width) + 1f + TooltipPaddingX * 2;
        float height = MathF.Ceiling(size.Height) + TooltipPaddingY * 2;
        var anchor = new KumikoRect(t.PointerX, t.PointerY, 1f, TooltipPointerHeight);
        var viewport = new KumikoRect(0, 0, viewportWidth, viewportHeight);
        t.Bounds = PopupLayout.Place(anchor, width, height, viewport, TooltipPointerGap);
        t.Text = text;
        t.ShownItem = item;
        t.ShownScrollX = scroll.OffsetX;
        t.ShownScrollY = scroll.OffsetY;
        t.IsVisible = true;
        return true;
    }

    /// <summary>
    /// Whether the cell's text does not fit its cell: one line wider than the cell, or a wrapping column whose lines need
    /// more height than the row. A cell that is not text (a check box, an image, a progress bar, a custom renderer) never
    /// is.
    /// </summary>
    private bool IsCellTextTruncated(IDrawingContext ctx, KumikoColumn column, object item, string display, int row,
        KumikoSource dataSource, KumikoStyle style)
    {
        if (string.IsNullOrEmpty(display) || column.CustomCellRenderer != null) return false;
        if (column.ColumnType is not (KumikoColumnType.Text or KumikoColumnType.Numeric or KumikoColumnType.Date or
            KumikoColumnType.Time or KumikoColumnType.DateTime or KumikoColumnType.ComboBox or KumikoColumnType.Picker or
            KumikoColumnType.Hyperlink))
            return false;

        var rowStyle = style.RowStyleResolver?.Invoke(item);
        dataSource.GetCachedCellText(row, item, column, out var cellValue);
        var outcome = default(RuleOutcome); // #369: a rule's font, padding and icon
        var ruleStyle = column.FormatRuleCount > 0 ? EvaluateCellRules(column, cellValue, display, dataSource, style, ref outcome) : null;
        if (outcome.HasIcon && !outcome.ShowValue) return false; // the icon stands for the text
        float rowHeight = dataSource.RowLayout.GetCellHeight(row, style);
        var cellStyle = ResolveCellStyle(style, column, item, rowStyle, ruleStyle);
        float padding = cellStyle?.Padding ?? style.CellPadding;
        float width = column.Width - padding * 2 - Layout.TreeExpander.Inset(dataSource, row, column, style);
        if (outcome.HasIcon) width -= IconSpace(rowHeight, style);
        var paint = _paintCache.CellTextPaint(cellStyle, style);
        if (column.TextWrap == KumikoTextWrap.None)
            return ctx.MeasureText(display, paint, float.PositiveInfinity, KumikoTextWrap.None).Width > width + 0.5f;

        return ctx.MeasureText(display, paint, Math.Max(1f, width), column.TextWrap).Height > rowHeight + 0.5f;
    }

    /// <summary>Whether the header text is wider than the room the header leaves it (its padding and glyphs taken off).</summary>
    private bool IsHeaderTextTruncated(IDrawingContext ctx, KumikoColumn column, KumikoSource dataSource, KumikoStyle style)
    {
        if (string.IsNullOrEmpty(column.Header) || column.CustomHeaderRenderer != null || _headerCellRenderer != null)
            return false;

        var hStyle = column.HeaderCellStyle;
        var paint = _paintCache.HeaderText;
        if (hStyle != null && (hStyle.TextColor.HasValue || hStyle.Font != null))
        {
            paint = _headerText;
            paint.Color = hStyle.TextColor ?? style.HeaderTextColor;
            paint.Font = hStyle.Font is { } own ? style.ScaleFont(own) : style.HeaderFont;
        }

        float padding = hStyle?.Padding ?? style.HeaderPadding;
        float room = column.Width - padding * 2 - SortGlyphSpace(column) - FilterGlyphSpace(column) - MenuButtonGlyphSpace(column);
        var wrap = style.HeaderWrapOf(column);
        if (wrap == KumikoTextWrap.None)
            return ctx.MeasureText(column.Header, paint, float.PositiveInfinity, KumikoTextWrap.None).Width > room + 0.5f;

        // A wrapped header (#379) is cut after the lines its cell has room for
        var bands = Layout.KumikoGridGeometry.Compute(style, dataSource);
        float top = dataSource.BandLevelOf(column) * Math.Max(0f, style.BandHeaderHeight);
        var metrics = ctx.GetFontMetrics(paint);
        int lines = Math.Min(Math.Max(1, style.HeaderMaxLines), KumikoTextLayout.GetMaxLines(bands.ColumnHeaderBottom - top, metrics));
        return ctx.MeasureText(column.Header, paint, Math.Max(1f, room), wrap).Height > Layout.KumikoLayoutEngine.LinesHeight(metrics, lines) + 0.5f;
    }
}
