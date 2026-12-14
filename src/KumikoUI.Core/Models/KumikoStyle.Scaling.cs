using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

// A style drawn larger or smaller, for the system's text size (#367).
public sealed partial class KumikoStyle
{
    /// <summary>
    /// How much larger than the app's style this one is: 1, or the factor of <see cref="CreateScaled"/>. Fonts an app
    /// sets outside the style (a column's or a resolver's cell style) are multiplied by it where they are drawn.
    /// </summary>
    internal float TextScale { get; private set; } = 1f;

    /// <summary>
    /// Creates a copy of this style with every font size, and the heights that hold text, multiplied by
    /// <paramref name="scale"/>: <see cref="RowHeight"/>, <see cref="MinRowHeight"/>, <see cref="MaxRowHeight"/>,
    /// <see cref="HeaderHeight"/>, <see cref="BandHeaderHeight"/>, <see cref="FilterRowHeight"/>,
    /// <see cref="SummaryRowHeight"/>, <see cref="GroupPanelHeight"/>, <see cref="FilterPanelHeight"/>,
    /// <see cref="PagerHeight"/> and <see cref="LoadMoreRowHeight"/>; also <see cref="GroupChevronSize"/>,
    /// <see cref="GroupIndentWidth"/> and <see cref="TooltipMaxWidth"/>. Fonts of column, band, row and cell styles and of
    /// format rules are scaled when they are drawn with the copy. Paddings, line widths and column widths
    /// stay. A <see cref="RowHeightResolver"/> is asked with heights as they are before scaling, and its answer is
    /// multiplied. This style is not changed, and later changes to it do not reach the copy.
    /// </summary>
    /// <param name="scale">The factor; 1 makes a plain copy. A copy of a scaled style multiplies the factors.</param>
    /// <returns>The new style.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not a finite number above 0.</exception>
    public KumikoStyle CreateScaled(float scale)
    {
        if (!float.IsFinite(scale) || scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale), scale, "The scale must be a finite number above 0.");
        var copy = (KumikoStyle)MemberwiseClone();
        if (scale == 1f) return copy;

        copy.TextScale = TextScale * scale;

        copy.HeaderFont = Times(HeaderFont, scale);
        copy.CellFont = Times(CellFont, scale);
        copy.GroupHeaderFont = Times(GroupHeaderFont, scale);
        copy.GroupCountFont = Times(GroupCountFont, scale);
        copy.GroupPanelLabelFont = Times(GroupPanelLabelFont, scale);
        copy.GroupPanelFont = Times(GroupPanelFont, scale);
        copy.SummaryRowFont = Times(SummaryRowFont, scale);
        copy.SummaryRowLabelFont = Times(SummaryRowLabelFont, scale);
        copy.GroupSummaryRowFont = Times(GroupSummaryRowFont, scale);
        copy.CaptionSummaryFont = Times(CaptionSummaryFont, scale);
        copy.BandHeaderFont = Times(BandHeaderFont, scale);
        copy.FilterPanelFont = Times(FilterPanelFont, scale);
        copy.TooltipFont = Times(TooltipFont, scale);
        if (PagerFont is { } pager) copy.PagerFont = Times(pager, scale);
        if (LoadMoreFont is { } loadMore) copy.LoadMoreFont = Times(loadMore, scale);
        if (EmptyViewFont is { } emptyView) copy.EmptyViewFont = Times(emptyView, scale);

        copy.RowHeight = RowHeight * scale;
        copy.MinRowHeight = MinRowHeight * scale;
        copy.MaxRowHeight = MaxRowHeight * scale;
        copy.HeaderHeight = HeaderHeight * scale;
        copy.BandHeaderHeight = BandHeaderHeight * scale;
        copy.FilterRowHeight = FilterRowHeight * scale;
        copy.FilterPanelHeight = FilterPanelHeight * scale;
        copy.PagerHeight = PagerHeight * scale;
        copy.TooltipMaxWidth = TooltipMaxWidth * scale;
        copy.SummaryRowHeight = SummaryRowHeight * scale;
        copy.GroupPanelHeight = GroupPanelHeight * scale;
        copy.LoadMoreRowHeight = LoadMoreRowHeight * scale; // NaN (the row height) stays NaN
        copy.GroupChevronSize = GroupChevronSize * scale;
        copy.GroupIndentWidth = GroupIndentWidth * scale; // the chevron is drawn in it
        if (RowHeightResolver is { } resolver)
            copy.RowHeightResolver = (in KumikoRowHeightContext row) => resolver(row.Unscaled(scale)) * scale;
        return copy;
    }

    /// <summary>A font set outside this style, at the size this style draws text.</summary>
    internal KumikoFont ScaleFont(KumikoFont font) => TextScale == 1f ? font : Times(font, TextScale);

    private static KumikoFont Times(KumikoFont font, float scale) => font with { Size = font.Size * scale };
}
