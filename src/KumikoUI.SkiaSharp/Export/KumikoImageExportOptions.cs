using KumikoUI.Core;
using KumikoUI.Core.Models;

namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// What <see cref="KumikoImageExporter"/> draws and how big the image is. Everything is in the grid's logical units
/// unless it says pixels; <see cref="Scale"/> turns them into pixels. The hosts' <c>ExportToImageAsync</c> fills in the
/// control's size, scroll offsets and selection.
/// </summary>
public sealed record KumikoImageExportOptions
{
    /// <summary>Which part of the grid is drawn. Default: <see cref="KumikoImageExportScope.Viewport"/>.</summary>
    public KumikoImageExportScope Scope { get; init; } = KumikoImageExportScope.Viewport;

    /// <summary>The first row (an index into the rows as the grid shows them, group rows included) of a <see cref="KumikoImageExportScope.RowRange"/>.</summary>
    public int FirstRow { get; init; }

    /// <summary>How many rows a <see cref="KumikoImageExportScope.RowRange"/> shows, at least 1.</summary>
    public int RowCount { get; init; }

    /// <summary>
    /// Pixels per logical unit: 1 draws the grid at its logical size, 2 makes a sharp image for a high-density screen.
    /// Greater than 0 and at most 16. Default: 1.
    /// </summary>
    public float Scale { get; init; } = 1f;

    /// <summary>
    /// Whether selected rows and cells, the current cell and the selection column's check marks are drawn, taken from
    /// <see cref="SelectionModel"/>. Default: <see langword="false"/>, the grid as it looks with nothing selected.
    /// </summary>
    public bool IncludeSelection { get; init; }

    /// <summary>The selection drawn when <see cref="IncludeSelection"/> is <see langword="true"/>; the hosts pass the grid's own. With none, nothing is drawn as selected.</summary>
    public KumikoSelectionModel? SelectionModel { get; init; }

    /// <summary>
    /// The grid's rule for cells that cannot be edited (<c>CellReadOnlyResolver</c>), so that
    /// <see cref="KumikoStyle.ReadOnlyCellStyle"/> is drawn on them; the hosts pass the grid's own. Default:
    /// <see langword="null"/>, no cell has that style.
    /// </summary>
    public Func<object, KumikoColumn, bool>? CellReadOnlyResolver { get; init; }

    /// <summary>
    /// The renderer whose settings the image is drawn with: the cell renderers set for a column type, the header, group
    /// header, summary and empty view renderers, the empty view's text, and the filter icons and menu buttons of the
    /// headers. The hosts pass the grid's own. It is only read, and its <see cref="KumikoRenderer.ImageResolver"/> is not
    /// used. Default: <see langword="null"/>, the built-in drawing.
    /// </summary>
    public KumikoRenderer? Renderer { get; init; }

    /// <summary>
    /// The longest side of the image in pixels. A request for a larger image throws before anything is drawn.
    /// Default: 16384.
    /// </summary>
    public int MaxPixelSize { get; init; } = 16384;

    /// <summary>
    /// The most pixels (width times height) the image may have, so that a tall grid fails fast instead of allocating
    /// gigabytes (four bytes per pixel are held while it is drawn). A larger request throws before anything is drawn.
    /// Default: 40 million, 160 MB.
    /// </summary>
    public long MaxPixels { get; init; } = 40_000_000;

    /// <summary>
    /// The width of the area the grid lays its columns out in, in logical units: the control's width. It is the image
    /// width for <see cref="KumikoImageExportScope.Viewport"/> and what star and auto sized columns are fitted to for
    /// every scope. Greater than 0. Default: 800.
    /// </summary>
    public float ViewportWidth { get; init; } = 800f;

    /// <summary>The height of a <see cref="KumikoImageExportScope.Viewport"/> image in logical units: the control's height. Greater than 0. Default: 600.</summary>
    public float ViewportHeight { get; init; } = 600f;

    /// <summary>The horizontal scroll offset of a <see cref="KumikoImageExportScope.Viewport"/> image, clamped to the content. Default: 0.</summary>
    public float OffsetX { get; init; }

    /// <summary>The vertical scroll offset of a <see cref="KumikoImageExportScope.Viewport"/> image, clamped to the content. Default: 0.</summary>
    public float OffsetY { get; init; }
}
