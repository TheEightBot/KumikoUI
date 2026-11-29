using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Fitting several columns at once (#380). The measuring lives in KumikoLayoutEngine; this only drives it.
public sealed partial class KumikoRenderer
{
    /// <summary>The number of cells <see cref="AutoFitColumnsAsync"/> measures before it yields to the host.</summary>
    internal const int AutoFitChunkCells = 2000;

    /// <summary>
    /// Fits every visible column of <paramref name="columns"/> to its header and its content in one call, as
    /// <see cref="AutoFitColumn"/> does for one: each width becomes explicit and a <see cref="ColumnSizeMode.Star"/>
    /// or <see cref="ColumnSizeMode.Auto"/> column switches to <see cref="ColumnSizeMode.Fixed"/>, so the widths
    /// stay and are saved by <see cref="KumikoLayoutState"/>. <see cref="KumikoAutoFitScope.Sampled"/> measures the
    /// same cells as a double-click on a resize grip; <see cref="KumikoAutoFitScope.AllRows"/> measures every data
    /// row of the view, one text measurement per cell (rows times columns). A column whose cells are not text
    /// (Boolean, image, progress bar and selection columns, and columns with a custom cell renderer) fits its header
    /// only. A column with wrapped text fits its longest line. The host redraws afterwards.
    /// </summary>
    /// <param name="columns">The columns to fit; hidden ones are skipped.</param>
    /// <param name="dataSource">The rows to measure.</param>
    /// <param name="measuringContext">Measures header and cell text; the caller owns and disposes it.</param>
    /// <param name="style">The grid style (fonts and padding).</param>
    /// <param name="scope">Which rows to measure.</param>
    /// <returns>The number of columns fitted.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public int AutoFitColumns(IReadOnlyList<KumikoColumn> columns, KumikoSource dataSource,
        IDrawingContext measuringContext, KumikoStyle style, KumikoAutoFitScope scope)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(measuringContext);
        ArgumentNullException.ThrowIfNull(style);

        int fitted = 0;
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (!column.IsVisible) continue;
            column.ApplyUserWidth(_layout.CalculateAutoFitWidth(column, dataSource, measuringContext, style,
                _lastFirstRow, _lastLastRow, scope));
            fitted++;
        }
        return fitted;
    }

    /// <summary>
    /// <see cref="AutoFitColumns"/> that measures in chunks of about 2,000 cells and yields to the host between
    /// them (<see cref="Task.Yield()"/>, so a UI thread keeps handling input), then applies all the widths at once:
    /// a canceled or abandoned fit leaves every column as it was. The source is read on the calling thread only.
    /// If the view is rebuilt or its rows change while measuring, the measuring restarts once; a second change
    /// abandons the fit.
    /// </summary>
    /// <param name="columns">The columns to fit; hidden ones are skipped.</param>
    /// <param name="dataSource">The rows to measure.</param>
    /// <param name="measuringContext">Measures header and cell text; the caller owns it and keeps it until the task completes.</param>
    /// <param name="style">The grid style (fonts and padding).</param>
    /// <param name="scope">Which rows to measure.</param>
    /// <param name="cancellationToken">Cancels the fit; no width has changed when it does.</param>
    /// <returns>True when the widths were applied; false when the view changed twice while measuring.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public async Task<bool> AutoFitColumnsAsync(IReadOnlyList<KumikoColumn> columns, KumikoSource dataSource,
        IDrawingContext measuringContext, KumikoStyle style, KumikoAutoFitScope scope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(measuringContext);
        ArgumentNullException.ThrowIfNull(style);

        var targets = new List<KumikoColumn>(columns.Count);
        for (int i = 0; i < columns.Count; i++)
            if (columns[i].IsVisible) targets.Add(columns[i]);

        int changes = 0;
        void OnViewChanged(object? sender, KumikoViewChangedEventArgs e)
        {
            if (e.Kind != KumikoViewChangeKind.Redraw) changes++;
        }

        dataSource.ViewChanged += OnViewChanged;
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int seen = changes;
                var widths = new float[targets.Count];
                bool complete = true;
                for (int c = 0; c < targets.Count && complete; c++)
                    complete = await MeasureColumnAsync(targets, c, widths, dataSource, measuringContext, style, scope,
                        () => changes != seen, cancellationToken).ConfigureAwait(true);
                if (!complete) continue;

                for (int c = 0; c < targets.Count; c++)
                    targets[c].ApplyUserWidth(widths[c]);
                return true;
            }
            return false;
        }
        finally
        {
            dataSource.ViewChanged -= OnViewChanged;
        }
    }

    // Measures one column into widths[index]; false when the view changed meanwhile (the caller restarts).
    private async Task<bool> MeasureColumnAsync(List<KumikoColumn> targets, int index, float[] widths,
        KumikoSource dataSource, IDrawingContext ctx, KumikoStyle style, KumikoAutoFitScope scope,
        Func<bool> viewChanged, CancellationToken cancellationToken)
    {
        var column = targets[index];
        if (scope == KumikoAutoFitScope.Sampled || !KumikoLayoutEngine.HasMeasurableText(column))
        {
            // Bounded work, measured in one go
            widths[index] = _layout.CalculateAutoFitWidth(column, dataSource, ctx, style, _lastFirstRow, _lastLastRow, scope);
            await YieldAsync(cancellationToken).ConfigureAwait(true);
            return !viewChanged();
        }

        int count = dataSource.RowCount;
        float widest = 0f;
        for (int start = 0; start < count; start += AutoFitChunkCells)
        {
            widest = _layout.MeasureAllRowsText(column, dataSource, ctx, style, start,
                start + AutoFitChunkCells - 1, widest);
            await YieldAsync(cancellationToken).ConfigureAwait(true);
            if (viewChanged()) return false;
            count = dataSource.RowCount;
        }
        widths[index] = _layout.FinishAutoFitWidth(column, widest, ctx, style);
        return true;
    }

    private static async Task YieldAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
    }
}
