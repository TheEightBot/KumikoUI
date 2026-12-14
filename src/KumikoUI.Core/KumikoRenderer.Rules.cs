using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Conditional formatting (#369). The rules of a column are evaluated for each visible cell with the value and text the
// display text cache already holds; the lowest and highest value of a column come from KumikoSource (computed when the
// content changed, never per frame). Everything here reuses fields, so a frame allocates nothing.
public sealed partial class KumikoRenderer
{
    private const float IconGap = 4f;
    private const float MaxIconSize = 14f;

    private static readonly KumikoColor IconLow = new(214, 66, 60);
    private static readonly KumikoColor IconMiddle = new(236, 168, 32);
    private static readonly KumikoColor IconHigh = new(52, 160, 84);

    /// <summary>What the rules decided for the cell being drawn besides its style: a data bar and an icon.</summary>
    private struct RuleOutcome
    {
        public bool HasBar;
        public float BarFraction;
        public KumikoColor BarColor;
        public bool HasIcon;
        public int IconLevel;
        public KumikoIconSet IconSet;
        public bool ShowValue;
    }

    private readonly KumikoCellStyle _ruleStyle = new();
    private readonly KumikoRowStyle _ruleRowStyle = new();
    private readonly KumikoRowStyle _mergedRowStyle = new();
    private readonly List<KumikoColumn> _rowRuleColumns = new();
    private readonly KumikoPaint _barPaint = new() { IsAntiAlias = false };
    private readonly KumikoPaint _iconPaint = new() { IsAntiAlias = true };

    /// <summary>Once per frame: brings the column ranges up to date and lists the columns with row rules.</summary>
    private void PrepareRules(KumikoSource dataSource)
    {
        dataSource.EnsureColumnRanges();
        _rowRuleColumns.Clear();
        var columns = dataSource.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (column.HasRowRules && column.IsVisible) _rowRuleColumns.Add(column);
        }
    }

    /// <summary>
    /// Evaluates a column's rules for one cell. Returns the style the value rules and scales set (null when none did), and
    /// fills <paramref name="outcome"/> with a data bar and an icon.
    /// </summary>
    private KumikoCellStyle? EvaluateCellRules(KumikoColumn column, object? value, string text, KumikoSource dataSource,
        KumikoStyle style, ref RuleOutcome outcome)
    {
        var s = _ruleStyle;
        s.BackgroundColor = null;
        s.TextColor = null;
        s.Font = null;
        s.Padding = null;
        s.TextAlignment = null;
        s.BorderColor = null;
        s.BorderWidth = null;
        s.BorderSides = null;
        bool any = false;
        bool numberRead = false, isNumber = false;
        double number = 0d;

        int count = column.FormatRuleCount;
        for (int i = 0; i < count; i++)
        {
            var rule = column.FormatRuleAt(i);
            bool applied = false;
            if (rule is KumikoValueRule valueRule)
            {
                if (valueRule.Matches(value, text, dataSource.Comparer))
                {
                    applied = true;
                    if (!valueRule.ApplyToRow) any |= Overlay(s, valueRule.Style);
                }
            }
            else
            {
                if (!numberRead)
                {
                    numberRead = true;
                    isNumber = value != null && KumikoComparer.TryGetNumber(value, out var n) && IsFinite(number = n.AsDouble);
                }
                if (isNumber)
                {
                    switch (rule)
                    {
                        case KumikoColorScaleRule scale when !style.DisableConditionalColors:
                            if (KumikoFormatRule.TryGetFraction(number, scale.Minimum, scale.Maximum, column, out double st))
                            {
                                applied = true;
                                if (s.BackgroundColor == null) { s.BackgroundColor = scale.ColorAt(st); any = true; }
                            }
                            break;
                        case KumikoDataBarRule bar when !style.DisableConditionalColors:
                            if (KumikoFormatRule.TryGetFraction(number, bar.Minimum, bar.Maximum, column, out double bt))
                            {
                                applied = true;
                                if (!outcome.HasBar)
                                {
                                    outcome.HasBar = true;
                                    outcome.BarFraction = (float)bt;
                                    outcome.BarColor = bar.FillColor;
                                }
                            }
                            break;
                        case KumikoIconSetRule icons:
                            if (icons.TryGetLevel(number, column, out int level))
                            {
                                applied = true;
                                if (!outcome.HasIcon)
                                {
                                    outcome.HasIcon = true;
                                    outcome.IconLevel = level;
                                    outcome.IconSet = icons.IconSet;
                                    outcome.ShowValue = icons.ShowValue;
                                }
                            }
                            break;
                    }
                }
            }
            if (applied && rule.StopIfTrue) break;
        }
        return any ? s : null;
    }

    /// <summary>
    /// The style a column's value rules give a cell, for measuring it (a wrapping cell's row height, a tooltip's
    /// truncation test): the same style a frame draws the cell with, so the font and padding a rule sets are measured.
    /// Only cells that are measured are evaluated, never every visible cell. Rules that style the whole row
    /// (<see cref="KumikoValueRule.ApplyToRow"/>) are not part of a measurement.
    /// </summary>
    private KumikoCellStyle? MeasureRuleStyle(KumikoColumn column, object? value, string text, KumikoSource dataSource, KumikoStyle style)
    {
        if (column.FormatRuleCount == 0 || column.ColumnType == KumikoColumnType.Selection) return null;
        var scratch = default(RuleOutcome);
        return EvaluateCellRules(column, value, text, dataSource, style, ref scratch);
    }

    private static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

    /// <summary>Copies the members <paramref name="source"/> sets into the members of <paramref name="target"/> that are still null.</summary>
    private static bool Overlay(KumikoCellStyle target, KumikoCellStyle source)
    {
        if (!source.HasOverrides) return false;
        target.BackgroundColor ??= source.BackgroundColor;
        target.TextColor ??= source.TextColor;
        target.Font ??= source.Font;
        target.Padding ??= source.Padding;
        target.TextAlignment ??= source.TextAlignment;
        target.BorderColor ??= source.BorderColor;
        target.BorderWidth ??= source.BorderWidth;
        target.BorderSides ??= source.BorderSides;
        return true;
    }

    /// <summary>
    /// Adds the styles of the matching value rules that style the whole row (<see cref="KumikoValueRule.ApplyToRow"/>)
    /// under the row style the resolver returned, which wins member by member. Returns <paramref name="resolved"/>
    /// itself when no rule applies.
    /// </summary>
    private KumikoRowStyle? ApplyRowRules(KumikoRowStyle? resolved, int row, object dataItem, KumikoSource dataSource)
    {
        if (_rowRuleColumns.Count == 0) return resolved;

        var r = _ruleRowStyle;
        r.BackgroundColor = null;
        r.TextColor = null;
        r.Font = null;
        r.BorderColor = null;
        r.BorderWidth = null;
        r.BorderSides = null;
        bool any = false;

        for (int c = 0; c < _rowRuleColumns.Count; c++)
        {
            var column = _rowRuleColumns[c];
            string text = dataSource.GetCachedCellText(row, dataItem, column, out var value);
            int count = column.FormatRuleCount;
            for (int i = 0; i < count; i++)
            {
                if (column.FormatRuleAt(i) is not KumikoValueRule rule || !rule.Matches(value, text, dataSource.Comparer)) continue;
                if (rule.ApplyToRow && rule.Style.HasOverrides)
                {
                    var st = rule.Style;
                    r.BackgroundColor ??= st.BackgroundColor;
                    r.TextColor ??= st.TextColor;
                    r.Font ??= st.Font;
                    r.BorderColor ??= st.BorderColor;
                    r.BorderWidth ??= st.BorderWidth;
                    r.BorderSides ??= st.BorderSides;
                    any = true;
                }
                if (rule.StopIfTrue) break;
            }
        }

        if (!any) return resolved;
        if (resolved == null) return r;

        var m = _mergedRowStyle;
        m.BackgroundColor = resolved.BackgroundColor ?? r.BackgroundColor;
        m.TextColor = resolved.TextColor ?? r.TextColor;
        m.Font = resolved.Font ?? r.Font;
        m.BorderColor = resolved.BorderColor ?? r.BorderColor;
        m.BorderWidth = resolved.BorderWidth ?? r.BorderWidth;
        m.BorderSides = resolved.BorderSides ?? r.BorderSides;
        return m;
    }

    /// <summary>Draws a data bar behind a cell's text, from the cell's left edge.</summary>
    private void DrawDataBar(IDrawingContext ctx, float cellX, float rowY, float cellWidth, float rowHeight, in RuleOutcome outcome)
    {
        float width = (cellWidth - 2f) * outcome.BarFraction;
        if (width <= 0f) return;
        _barPaint.Color = outcome.BarColor;
        ctx.FillRect(new KumikoRect(cellX + 1f, rowY + 2f, width, Math.Max(0f, rowHeight - 4f)), _barPaint);
    }

    /// <summary>The width an icon takes in front of a cell's text, gap included.</summary>
    private static float IconSpace(float rowHeight, KumikoStyle style) => IconSize(rowHeight, style) + IconGap;

    private static float IconSize(float rowHeight, KumikoStyle style) => Math.Max(0f, Math.Min(MaxIconSize * style.TextScale, rowHeight - 8f));

    /// <summary>Draws the icon of a level, vertically centered in the row, with its left edge at <paramref name="x"/>.</summary>
    private void DrawRuleIcon(IDrawingContext ctx, KumikoIconSet set, int level, float x, float rowY, float rowHeight, KumikoStyle style)
    {
        float s = IconSize(rowHeight, style);
        if (s <= 0f) return;
        float y = rowY + (rowHeight - s) / 2f;
        _iconPaint.Color = level == 0 ? IconLow : level == 1 ? IconMiddle : IconHigh;

        switch (set)
        {
            case KumikoIconSet.Circles3:
                ctx.FillRoundRect(new KumikoRect(x, y, s, s), s / 2f, _iconPaint);
                break;
            case KumikoIconSet.Flags3:
            {
                ctx.FillRect(new KumikoRect(x, y, 2f, s), _iconPaint);
                Span<KumikoPoint> flag = stackalloc KumikoPoint[3];
                flag[0] = new KumikoPoint(x + 2f, y);
                flag[1] = new KumikoPoint(x + s, y + s * 0.3f);
                flag[2] = new KumikoPoint(x + 2f, y + s * 0.6f);
                ctx.FillPolygon(flag, _iconPaint);
                break;
            }
            default: // Arrows3: down, sideways, up
            {
                Span<KumikoPoint> arrow = stackalloc KumikoPoint[3];
                if (level == 2)
                {
                    arrow[0] = new KumikoPoint(x + s / 2f, y);
                    arrow[1] = new KumikoPoint(x + s, y + s);
                    arrow[2] = new KumikoPoint(x, y + s);
                }
                else if (level == 0)
                {
                    arrow[0] = new KumikoPoint(x, y);
                    arrow[1] = new KumikoPoint(x + s, y);
                    arrow[2] = new KumikoPoint(x + s / 2f, y + s);
                }
                else
                {
                    arrow[0] = new KumikoPoint(x, y);
                    arrow[1] = new KumikoPoint(x + s, y + s / 2f);
                    arrow[2] = new KumikoPoint(x, y + s);
                }
                ctx.FillPolygon(arrow, _iconPaint);
                break;
            }
        }
    }
}
