namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// How <see cref="KumikoPdfExporter"/> lays out the pages. What is exported (rows, columns, groups, culture) is set by
/// <see cref="KumikoUI.Core.Export.KumikoExportOptions"/>; this record only covers what is specific to a paged document.
/// </summary>
/// <remarks>
/// The defaults print A4 pages, portrait unless the columns need landscape, with half-inch margins, the column header
/// and the open groups' headers repeated on every page, every column shrunk onto the page when needed, and
/// "Page n of m" at the bottom.
/// </remarks>
public sealed record KumikoPdfOptions
{
    /// <summary>The paper size. Default <see cref="KumikoPageSize.A4"/>.</summary>
    public KumikoPageSize PageSize { get; init; } = KumikoPageSize.A4;

    /// <summary>Which way round the paper is used. Default <see cref="KumikoPageOrientation.Auto"/>.</summary>
    public KumikoPageOrientation Orientation { get; init; } = KumikoPageOrientation.Auto;

    /// <summary>The margins of the page, in points: one number for every side, or a value per side. Default 36 (half an inch).</summary>
    public KumikoPageMargins Margins { get; init; } = 36f;

    /// <summary>How the columns are fitted to the page width. Default <see cref="KumikoPdfColumnFitting.ShrinkToFit"/>.</summary>
    public KumikoPdfColumnFitting ColumnFitting { get; init; } = KumikoPdfColumnFitting.ShrinkToFit;

    /// <summary>
    /// The smallest text scale <see cref="KumikoPdfColumnFitting.ShrinkToFit"/> uses; when the columns would need smaller
    /// text, they are split across pages instead. More than 0 and at most 1. Default 0.7.
    /// </summary>
    public float MinFontScale { get; init; } = 0.7f;

    /// <summary>
    /// How many leading columns are repeated on every band of <see cref="KumikoPdfColumnFitting.SplitColumns"/> (the key
    /// columns that identify a row). Default 1; 0 repeats none. Fewer are repeated when they would leave no room.
    /// </summary>
    public int RepeatColumns { get; init; } = 1;

    /// <summary>
    /// Whether cell text wraps onto more lines and rows grow to fit it. Default <see langword="false"/>: every row has
    /// the same height and text that does not fit ends with an ellipsis. With wrapping the page count is not known before
    /// the pages are written, so <c>{pages}</c> is empty unless <see cref="MeasurePageCount"/> is set.
    /// </summary>
    public bool WrapText { get; init; }

    /// <summary>
    /// With <see cref="WrapText"/>, whether the rows are measured in a first pass so that <c>{pages}</c> and
    /// <see cref="MaxPages"/> are known before the first page is written. It reads every value twice. Default
    /// <see langword="false"/>. Without wrapping the page count is always known and this has no effect.
    /// </summary>
    public bool MeasurePageCount { get; init; }

    /// <summary>Whether the column header row is repeated at the top of every page. Default <see langword="true"/>.</summary>
    public bool RepeatHeader { get; init; } = true;

    /// <summary>
    /// Whether a page that starts inside a group begins with that group's header (and its enclosing groups' headers)
    /// followed by "(continued)" (<c>KumikoStrings.ExportGroupContinued</c>). Default <see langword="true"/>.
    /// </summary>
    public bool RepeatGroupHeader { get; init; } = true;

    /// <summary>
    /// The text at the top of every page, or <see langword="null"/> (default) for none. <c>{page}</c>, <c>{pages}</c>,
    /// <c>{date}</c> (today as a short date in the export culture) and <c>{title}</c> (<see cref="KumikoPdfMetadata.Title"/>)
    /// are replaced.
    /// </summary>
    public string? Header { get; init; }

    /// <summary>
    /// The text at the bottom of every page, with the placeholders of <see cref="Header"/>. <see langword="null"/>
    /// (default) uses the source's <c>KumikoStrings.ExportPageFooter</c>, "Page {page} of {pages}" (or
    /// <c>ExportPageFooterWithoutCount</c> when the page count is not known); an empty string prints no footer.
    /// </summary>
    public string? Footer { get; init; }

    /// <summary>Fonts, colors and lines. Default <see cref="KumikoPdfStyle.Print"/>.</summary>
    public KumikoPdfStyle Style { get; init; } = KumikoPdfStyle.Print;

    /// <summary>The document properties, or <see langword="null"/> (default) for none.</summary>
    public KumikoPdfMetadata? Metadata { get; init; }

    /// <summary>
    /// The most pages the export writes. When the page count is known up front, a larger export throws
    /// <see cref="ArgumentException"/> before any byte is written; otherwise it throws
    /// <see cref="InvalidOperationException"/> when the page after the last allowed one would start. At least 1.
    /// Default 10,000.
    /// </summary>
    public int MaxPages { get; init; } = 10_000;
}
