using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// The look of a PDF export: fonts, colors, padding and lines, in PDF points (1/72 inch). <see cref="Print"/> is a plain
/// black-on-white style for paper; <see cref="FromGridStyle"/> takes the fonts and colors of a grid's
/// <see cref="KumikoStyle"/>. Adjust either with <c>with</c>.
/// </summary>
/// <remarks>
/// Font families resolve as they do on screen: a family registered with <see cref="SkiaFontRegistrar"/> is used, then
/// the system's, with the registrar's fallback families for characters the font lacks. The fonts used are embedded in
/// the PDF as subsets (only the glyphs drawn), so the file looks the same everywhere; make sure the font's license
/// allows embedding.
/// </remarks>
public sealed record KumikoPdfStyle
{
    /// <summary>Black text on white, light gray header and group rows, thin gray lines; 9 point text.</summary>
    public static KumikoPdfStyle Print { get; } = new();

    /// <summary>The font of data cells. Default: the default family, 9 points.</summary>
    public KumikoFont CellFont { get; init; } = new("Default", 9f);

    /// <summary>The font of the column header row. Default: the default family, 9 points, bold.</summary>
    public KumikoFont HeaderFont { get; init; } = new("Default", 9f, bold: true);

    /// <summary>The font of group header rows. Default: the default family, 9 points, bold.</summary>
    public KumikoFont GroupHeaderFont { get; init; } = new("Default", 9f, bold: true);

    /// <summary>The font of group and table summary rows. Default: the default family, 9 points, bold.</summary>
    public KumikoFont SummaryFont { get; init; } = new("Default", 9f, bold: true);

    /// <summary>The font of the page header and footer texts. Default: the default family, 8 points.</summary>
    public KumikoFont PageTextFont { get; init; } = new("Default", 8f);

    /// <summary>The text color of data cells. Default: black.</summary>
    public KumikoColor TextColor { get; init; } = KumikoColor.Black;

    /// <summary>The text color of the column header row. Default: black.</summary>
    public KumikoColor HeaderTextColor { get; init; } = KumikoColor.Black;

    /// <summary>The background of the column header row. Default: light gray (230, 230, 230).</summary>
    public KumikoColor HeaderBackgroundColor { get; init; } = new(230, 230, 230);

    /// <summary>The text color of group header rows. Default: black.</summary>
    public KumikoColor GroupHeaderTextColor { get; init; } = KumikoColor.Black;

    /// <summary>The background of group header rows. Default: (242, 242, 242).</summary>
    public KumikoColor GroupHeaderBackgroundColor { get; init; } = new(242, 242, 242);

    /// <summary>The text color of group summary rows. Default: black.</summary>
    public KumikoColor GroupSummaryTextColor { get; init; } = KumikoColor.Black;

    /// <summary>The background of group summary rows. Default: (248, 248, 248).</summary>
    public KumikoColor GroupSummaryBackgroundColor { get; init; } = new(248, 248, 248);

    /// <summary>The text color of table summary rows. Default: black.</summary>
    public KumikoColor SummaryTextColor { get; init; } = KumikoColor.Black;

    /// <summary>The background of table summary rows. Default: (236, 236, 236).</summary>
    public KumikoColor SummaryBackgroundColor { get; init; } = new(236, 236, 236);

    /// <summary>The background of every other data row, or <see langword="null"/> (default) for none.</summary>
    public KumikoColor? AlternateRowColor { get; init; }

    /// <summary>The text color of the page header and footer. Default: dark gray (64, 64, 64).</summary>
    public KumikoColor PageTextColor { get; init; } = KumikoColor.DarkGray;

    /// <summary>The color of the grid lines. Default: (190, 190, 190).</summary>
    public KumikoColor GridLineColor { get; init; } = new(190, 190, 190);

    /// <summary>The width of the grid lines in points; 0 draws none. Default: 0.5.</summary>
    public float GridLineWidth { get; init; } = 0.5f;

    /// <summary>The space between a cell's text and its left and right edges, in points. Default: 4.</summary>
    public float CellPadding { get; init; } = 4f;

    /// <summary>The space between a cell's text and its top and bottom edges, in points. Default: 2.5.</summary>
    public float CellVerticalPadding { get; init; } = 2.5f;

    /// <summary>How far each grouping level indents the group header and the first cell of the rows in it, in points. Default: 10.</summary>
    public float GroupIndent { get; init; } = 10f;

    /// <summary>
    /// The size of one grid unit in points, applied to the columns' <c>Width</c> and <c>MinWidth</c> and to the font
    /// sizes of a column's <c>CellStyle</c>. Default: 0.75 (96 grid units per inch, 72 points per inch).
    /// </summary>
    public float GridUnitScale { get; init; } = 0.75f;

    /// <summary>
    /// A style with the fonts and colors of a grid's <see cref="KumikoStyle"/>: the cell, header, group header and
    /// summary fonts (their sizes scaled by <see cref="GridUnitScale"/>), the text and background colors of those rows,
    /// the alternate row color, the grid line color and the padding. Lines are drawn when the grid shows either kind;
    /// a PDF table draws both kinds or none.
    /// The style is read when this method is called.
    /// </summary>
    /// <param name="style">The grid's style, usually its <c>GridStyle</c>.</param>
    /// <returns>A new PDF style.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
    public static KumikoPdfStyle FromGridStyle(KumikoStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var print = Print;
        float scale = print.GridUnitScale;
        return print with
        {
            CellFont = Scale(style.CellFont, scale),
            HeaderFont = Scale(style.HeaderFont, scale),
            GroupHeaderFont = Scale(style.GroupHeaderFont, scale),
            SummaryFont = Scale(style.SummaryRowFont, scale),
            PageTextFont = Scale(style.CellFont, scale * 0.85f) with { IsBold = false, IsItalic = false },
            TextColor = style.CellTextColor,
            HeaderTextColor = style.HeaderTextColor,
            HeaderBackgroundColor = style.HeaderBackgroundColor,
            GroupHeaderTextColor = style.GroupHeaderTextColor,
            GroupHeaderBackgroundColor = style.GroupHeaderBackgroundColor,
            GroupSummaryTextColor = style.GroupSummaryRowTextColor,
            GroupSummaryBackgroundColor = style.GroupSummaryRowBackgroundColor,
            SummaryTextColor = style.SummaryRowTextColor,
            SummaryBackgroundColor = style.SummaryRowBackgroundColor,
            AlternateRowColor = style.AlternateRowColor,
            GridLineColor = style.GridLineColor,
            GridLineWidth = style.ShowHorizontalGridLines || style.ShowVerticalGridLines ? print.GridLineWidth : 0f,
            CellPadding = style.CellPadding * scale,
            CellVerticalPadding = Math.Min(style.CellVerticalPadding * scale, 4f),
        };
    }

    private static KumikoFont Scale(KumikoFont font, float scale) => font with { Size = font.Size * scale };
}
