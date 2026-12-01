using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using SkiaSharp;

namespace KumikoUI.Maui;

/// <summary>Fitting the columns to their content in one call (#380).</summary>
public partial class KumikoDataGrid
{
    /// <summary>
    /// Fits every visible column (or the given ones) to its header and its content, as a double-click on a resize
    /// grip does for one: the widths become explicit and a Star or Auto column switches to
    /// <see cref="ColumnSizeMode.Fixed"/>, so they stay put and <see cref="GetLayoutState()"/> saves them. The grid
    /// redraws once. <see cref="KumikoAutoFitScope.Sampled"/>, the default, gives the same widths as the double-click
    /// and costs the same on any number of rows; <see cref="KumikoAutoFitScope.AllRows"/> measures every data row,
    /// one text measurement per cell (rows times columns: 100,000 rows in 20 columns is two million), so prefer
    /// <see cref="AutoFitColumnsAsync"/> for a large view. A column with wrapped text fits its longest line, and a
    /// column that shows no text (Boolean, image, progress bar, a custom cell renderer) fits its header.
    /// </summary>
    /// <param name="scope">Which rows to measure.</param>
    /// <param name="columns">The columns to fit; <c>null</c> for every visible column. Columns the grid does not
    /// show are ignored.</param>
    /// <returns>True when the columns were fitted; false when the grid has not been laid out yet (it has no size), in
    /// which case nothing changed.</returns>
    public bool AutoFitColumns(KumikoAutoFitScope scope = KumikoAutoFitScope.Sampled,
        IEnumerable<KumikoColumn>? columns = null)
    {
        if (!HasAutoFitViewport()) return false;

        var targets = ResolveAutoFitColumns(columns);
        using var measurer = new AutoFitMeasurer(ResourceCache);
        _renderer.AutoFitColumns(targets, _dataSource, measurer.Context, _style, scope);
        InvalidateSurface();
        return true;
    }

    /// <summary>
    /// <see cref="AutoFitColumns"/> that measures in chunks of about 2,000 cells and yields to the UI thread between
    /// them, so the grid stays responsive on a large view, then applies all the widths at once: a canceled fit leaves
    /// every width as it was. Call it on the UI thread. If the view is rebuilt while measuring, the measuring
    /// restarts once; a second change abandons the fit.
    /// </summary>
    /// <param name="scope">Which rows to measure; <see cref="KumikoAutoFitScope.AllRows"/> by default.</param>
    /// <param name="columns">The columns to fit; <c>null</c> for every visible column.</param>
    /// <param name="cancellationToken">Cancels the fit.</param>
    /// <returns>True when the columns were fitted; false when the grid has not been laid out yet or the view kept
    /// changing while measuring.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<bool> AutoFitColumnsAsync(KumikoAutoFitScope scope = KumikoAutoFitScope.AllRows,
        IEnumerable<KumikoColumn>? columns = null, CancellationToken cancellationToken = default)
    {
        if (!HasAutoFitViewport()) return false;

        var targets = ResolveAutoFitColumns(columns);
        using var measurer = new AutoFitMeasurer(ResourceCache);
        bool applied = await _renderer.AutoFitColumnsAsync(targets, _dataSource, measurer.Context, _style, scope,
            cancellationToken);
        if (applied) InvalidateSurface();
        return applied;
    }

    private bool HasAutoFitViewport() => _scroll.ViewportWidth > 0 && _scroll.ViewportHeight > 0;

    // The visible columns, or the visible ones among the requested columns, in display order
    private List<KumikoColumn> ResolveAutoFitColumns(IEnumerable<KumikoColumn>? requested)
    {
        var shown = _dataSource.Columns;
        var targets = new List<KumikoColumn>(shown.Count);
        HashSet<KumikoColumn>? wanted = requested is null ? null : new HashSet<KumikoColumn>(requested);
        foreach (var column in shown)
            if (column.IsVisible && (wanted is null || wanted.Contains(column))) targets.Add(column);
        return targets;
    }

    /// <summary>A throwaway 1x1 Skia surface that measures text for an auto-fit; the grid's own surface is not used.</summary>
    private sealed class AutoFitMeasurer : IDisposable
    {
        private readonly SKBitmap _bitmap = new(1, 1);
        private readonly SKCanvas _canvas;

        public AutoFitMeasurer(SkiaResourceCache cache)
        {
            _canvas = new SKCanvas(_bitmap);
            Context = cache.CreateContext(_canvas);
        }

        public IDrawingContext Context { get; }

        public void Dispose()
        {
            (Context as IDisposable)?.Dispose();
            _canvas.Dispose();
            _bitmap.Dispose();
        }
    }
}
