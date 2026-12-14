using System.Runtime.CompilerServices;
using KumikoUI.Core;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// Renders a grid, or a range of its rows, to a PNG image (#402): the same drawing the control does, through the same
/// renderer, with no hover, pressed or animation state, no scroll bars and no popups.
/// </summary>
/// <remarks>
/// <para>
/// Call it on the thread that owns the source (the UI thread): the image is drawn there, before the first
/// <see langword="await"/>, because the source and its items may only be read on that thread. The PNG is encoded on a
/// thread-pool thread and written to the stream afterwards. A request that is too big (<see cref="KumikoImageExportOptions.MaxPixelSize"/>,
/// <see cref="KumikoImageExportOptions.MaxPixels"/>) or invalid throws before anything is drawn or written.
/// </para>
/// <para>
/// The exporter keeps its own renderer and Skia resource cache for the call and disposes them, so it never touches a
/// control's frame loop. Images in <c>Image</c> columns come from the resolver passed in; one that has not finished
/// loading draws its placeholder (the export does not wait for it). Selection is left out unless
/// <see cref="KumikoImageExportOptions.IncludeSelection"/> is set. Exporting changes nothing in the grid: no selection,
/// focus, scroll position or data, and nothing a screen reader would announce. It starts no load either: rows of a
/// remote or virtual source that are not there yet are drawn as their placeholders.
/// </para>
/// <para>
/// While the rows are paged the image has those of the current page. The bands around the rows are in the image when the grid shows them: header bands, filter row, new-item row, filter
/// panel, pinned rows and open row details. The pager, scroll bars, popups, tooltips, value flashes and an open editor are
/// left out, and the image has the grid's natural size whatever its <c>ZoomFactor</c>; use
/// <see cref="KumikoImageExportOptions.Scale"/> for a larger one.
/// </para>
/// </remarks>
public static class KumikoImageExporter
{
    private const float MaxScale = 16f;

    // A model with nothing selected, one per source: a selection model subscribes to its source and cannot unsubscribe.
    private static readonly ConditionalWeakTable<KumikoSource, KumikoSelectionModel> EmptySelections = new();

    /// <summary>
    /// Draws the grid to a PNG image and writes it to <paramref name="destination"/>. Call it on the thread that owns
    /// the source (the UI thread).
    /// </summary>
    /// <param name="source">The grid's data source: its columns, rows, grouping and summaries.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="destination">A writable stream, written from its current position; it need not be seekable and is not closed.</param>
    /// <param name="options">What to draw and at which size; <see langword="null"/> draws the viewport (800 by 600) at scale 1.</param>
    /// <param name="images">Resolves the images of <c>Image</c> columns, usually the grid's image cache; <see langword="null"/> draws their placeholders.</param>
    /// <param name="cancellationToken">Cancels the export before it draws and before it writes.</param>
    /// <returns>A task that completes when the image has been written and the destination flushed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/>, <paramref name="style"/> or <paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The destination is not writable, an option is out of range (the row range, the scale, the viewport), or the image
    /// would be larger than <see cref="KumikoImageExportOptions.MaxPixelSize"/> or <see cref="KumikoImageExportOptions.MaxPixels"/>.
    /// Nothing has been drawn or written.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public static async Task ExportToImageAsync(KumikoSource source, KumikoStyle style, Stream destination,
        KumikoImageExportOptions? options = null, IKumikoImageResolver? images = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("The destination stream is not writable.", nameof(destination));
        options ??= new KumikoImageExportOptions();
        Validate(options);
        cancellationToken.ThrowIfCancellationRequested();

        // Everything that reads the source happens here, on the caller's thread, before the first await.
        using var bitmap = Render(source, style, options, images, cancellationToken);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = await Task.Run(() => image.Encode(SKEncodedImageFormat.Png, 100), cancellationToken).ConfigureAwait(true);
        if (data == null) throw new InvalidOperationException("The image could not be encoded as PNG.");
        cancellationToken.ThrowIfCancellationRequested();
        using var encoded = data.AsStream();
        await encoded.CopyToAsync(destination, 81920, cancellationToken).ConfigureAwait(true);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(true);
    }

    private static void Validate(KumikoImageExportOptions o)
    {
        if (!Enum.IsDefined(o.Scope)) throw new ArgumentException("The scope is not a known value.", nameof(o));
        if (!(o.Scale > 0f) || o.Scale > MaxScale || !float.IsFinite(o.Scale))
            throw new ArgumentException($"The scale must be greater than 0 and at most {MaxScale}.", nameof(o));
        if (o.MaxPixelSize < 1) throw new ArgumentException("MaxPixelSize must be at least 1.", nameof(o));
        if (o.MaxPixels < 1) throw new ArgumentException("MaxPixels must be at least 1.", nameof(o));
        if (!(o.ViewportWidth > 0f) || !float.IsFinite(o.ViewportWidth))
            throw new ArgumentException("ViewportWidth must be greater than 0.", nameof(o));
        if (o.Scope == KumikoImageExportScope.Viewport && (!(o.ViewportHeight > 0f) || !float.IsFinite(o.ViewportHeight)))
            throw new ArgumentException("ViewportHeight must be greater than 0.", nameof(o));
        if (!float.IsFinite(o.OffsetX) || !float.IsFinite(o.OffsetY))
            throw new ArgumentException("The scroll offsets must be finite numbers.", nameof(o));
        if (o.Scope == KumikoImageExportScope.RowRange && (o.FirstRow < 0 || o.RowCount < 1))
            throw new ArgumentException("A row range needs a FirstRow of at least 0 and a RowCount of at least 1.", nameof(o));
    }

    private static KumikoSelectionModel EmptySelection(KumikoSource source) =>
        EmptySelections.GetValue(source, static s => new KumikoSelectionModel(s));

    // What the image is: its size, and where its scroll state starts.
    private readonly record struct ImagePlan(float Width, float Height, float OffsetX, float OffsetY, int PixelWidth, int PixelHeight);

    private static SKBitmap Render(KumikoSource source, KumikoStyle style, KumikoImageExportOptions options,
        IKumikoImageResolver? images, CancellationToken cancellationToken)
    {
        var selection = options.IncludeSelection && options.SelectionModel != null
            ? options.SelectionModel
            : EmptySelection(source);

        // Only for its rule: the cells it locks have the style for them (KumikoStyle.ReadOnlyCellStyle, #358)
        var edit = options.CellReadOnlyResolver is { } locked ? new EditSession { CellReadOnlyResolver = locked } : null;
        using var cache = new SkiaResourceCache();
        using var renderer = new KumikoRenderer { ImageResolver = images, IsExport = true };
        if (options.Renderer is { } settings) renderer.CopySettingsFrom(settings);
        var plan = Plan(source, style, options, cache, renderer, selection, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var bitmap = new SKBitmap(new SKImageInfo(plan.PixelWidth, plan.PixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        try
        {
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(options.Scale);
            using var ctx = cache.CreateContext(canvas);
            var scroll = NewScroll(source, style, plan.Width, plan.Height, plan.OffsetX, plan.OffsetY);
            renderer.Render(ctx, source, scroll, selection, style, editSession: edit);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static ScrollState NewScroll(KumikoSource source, KumikoStyle style, float width, float height, float offsetX, float offsetY)
    {
        var scroll = new ScrollState { ViewportWidth = width, ViewportHeight = height, HidesPager = true };
        KumikoScroller.RefreshContentExtents(scroll, source, style); // so the offsets below clamp against real extents
        scroll.ScrollTo(offsetX, offsetY);
        return scroll;
    }

    /// <summary>Works out the image's size and offsets, drawing into a one pixel bitmap for what only a frame can tell (column widths, measured row heights).</summary>
    private static ImagePlan Plan(KumikoSource source, KumikoStyle style, KumikoImageExportOptions o, SkiaResourceCache cache,
        KumikoRenderer renderer, KumikoSelectionModel selection, CancellationToken cancellationToken)
    {
        int rowCount = source.RowCount;
        if (o.Scope == KumikoImageExportScope.RowRange && (o.FirstRow >= rowCount || o.RowCount > rowCount - o.FirstRow))
            throw new ArgumentException($"The row range {o.FirstRow} to {(long)o.FirstRow + o.RowCount - 1} is outside the {rowCount} rows.", nameof(o));

        if (o.Scope == KumikoImageExportScope.Viewport)
        {
            Check(o.ViewportWidth, o.ViewportHeight, o);
            return Pixels(o.ViewportWidth, o.ViewportHeight, o.OffsetX, o.OffsetY, o);
        }

        // A first look from the cheap extents: a request that is surely too big fails before any layout work
        var probe = new ScrollState { HidesPager = true };
        KumikoScroller.RefreshContentExtents(probe, source, style);
        if (o.Scope == KumikoImageExportScope.AllRows) Check(Math.Max(1f, probe.ContentWidth), probe.ContentHeight, o);

        using var bitmap = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(bitmap);
        using var ctx = cache.CreateContext(canvas);

        // Pass 1: the columns at the control's width (star and auto columns), which gives the content width
        float probeHeight = style.HeaderHeight + 2 * style.RowHeight;
        var scroll = NewScroll(source, style, o.ViewportWidth, probeHeight, 0, 0);
        renderer.Render(ctx, source, scroll, selection, style);
        float width = Math.Max(1f, scroll.ContentWidth);
        float contentHeight = scroll.ContentHeight;

        float height, offsetY = 0f;
        var rows = source.RowLayout;
        bool uniform = rows.IsUniform(style);
        int first = o.FirstRow, last = o.FirstRow + o.RowCount - 1;
        if (o.Scope == KumikoImageExportScope.RowRange && first < rows.FrozenRowCount) first = 0; // frozen rows cannot be left out

        // Pass 2..: rows of varying height are measured when they are in the viewport, so a viewport that holds the
        // rows asked for is drawn until the heights stop moving
        for (int pass = 0; ; pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (o.Scope == KumikoImageExportScope.AllRows)
            {
                height = contentHeight;
                offsetY = 0f;
            }
            else
            {
                float frozen = first >= rows.FrozenRowCount ? rows.GetFrozenHeight(style) : 0f;
                // The bands that stay in place, and the rows fixed at the bottom (#356), are in every image. What follows the
                // last scrolling row (load-more row, new-item row, unpinned summaries) is only in one that ends with that row
                int scrollEnd = rowCount - source.FixedBottomRowCount;
                float above = KumikoGridGeometry.Compute(style, source).ViewportDataAreaTop, below = KumikoGridGeometry.PinnedBottomHeight(style, source);
                float total = (float)rows.GetTotalHeight(style), fixedRows = rows.GetFixedBottomHeight(style);
                float rangeTop = first >= scrollEnd ? total - fixedRows : (float)rows.GetRowTop(first, style);
                float rangeBottom = last + 1 >= scrollEnd ? total - fixedRows : (float)rows.GetRowTop(last + 1, style);
                float trailing = last + 1 >= scrollEnd ? contentHeight - above - total - below : 0f;
                height = above + frozen + (rangeBottom - rangeTop) + fixedRows + trailing + below;
                offsetY = first >= rows.FrozenRowCount ? rows.GetScrollTop(first, style) : 0f;
            }
            Check(width, height, o);
            if (uniform || pass >= 3) break;

            scroll = NewScroll(source, style, width, height, 0, offsetY);
            renderer.Render(ctx, source, scroll, selection, style);
            float measured = scroll.ContentHeight;
            if (Math.Abs(measured - contentHeight) < 0.5f) break;
            contentHeight = measured;
        }

        return Pixels(width, height, 0f, offsetY, o);
    }

    private static ImagePlan Pixels(float width, float height, float offsetX, float offsetY, KumikoImageExportOptions o)
    {
        Check(width, height, o);
        return new ImagePlan(width, height, offsetX, offsetY,
            Math.Max(1, (int)Math.Ceiling(width * o.Scale)), Math.Max(1, (int)Math.Ceiling(height * o.Scale)));
    }

    private static void Check(float width, float height, KumikoImageExportOptions o)
    {
        double w = Math.Ceiling((double)width * o.Scale), h = Math.Ceiling((double)height * o.Scale);
        if (!double.IsFinite(w) || !double.IsFinite(h) || w > o.MaxPixelSize || h > o.MaxPixelSize)
            throw new ArgumentException(
                $"The image would be {w:0} by {h:0} pixels, more than MaxPixelSize ({o.MaxPixelSize}) on a side.", nameof(o));
        if (w * h > o.MaxPixels)
            throw new ArgumentException(
                $"The image would have {w * h:0} pixels, more than MaxPixels ({o.MaxPixels}).", nameof(o));
    }
}
