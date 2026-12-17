using KumikoUI.SkiaSharp.Export;
using Microsoft.Maui.Devices;

namespace KumikoUI.Maui;

/// <summary>
/// Image export (#402): <see cref="ExportToImageAsync"/> renders the grid, or a range of its rows, to a PNG image
/// through <see cref="KumikoImageExporter"/>. Same name and behavior as the Uno control.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>
    /// Renders the grid to a PNG image and writes it to <paramref name="destination"/>: what the control shows
    /// (<see cref="KumikoImageExportScope.Viewport"/>), all of its rows, or a range of them
    /// (<see cref="KumikoImageExportOptions.FirstRow"/>, <see cref="KumikoImageExportOptions.RowCount"/>). Call it on the UI
    /// thread. The image is drawn from the grid's data, columns, style and images, without hover, pressed or animation state,
    /// scroll bars or popups, and nothing is selected unless <see cref="KumikoImageExportOptions.IncludeSelection"/> is set;
    /// the grid's selection, focus, scroll position and what a screen reader announces do not change. Saving or sharing the
    /// file is up to the app.
    /// </summary>
    /// <param name="destination">A writable stream, written from its current position; it need not be seekable and is not closed.</param>
    /// <param name="options">
    /// What to draw. The control's size, scroll offsets, selection and renderer settings replace the corresponding members of the options
    /// (<see cref="KumikoImageExportOptions.ViewportWidth"/>, <see cref="KumikoImageExportOptions.ViewportHeight"/>,
    /// <see cref="KumikoImageExportOptions.OffsetX"/>, <see cref="KumikoImageExportOptions.OffsetY"/>,
    /// <see cref="KumikoImageExportOptions.SelectionModel"/>, <see cref="KumikoImageExportOptions.Renderer"/>). With <see langword="null"/> the image is the viewport at the
    /// display's density, so it is as sharp as the screen.
    /// </param>
    /// <param name="cancellationToken">Cancels the export before it draws and before it writes.</param>
    /// <returns>A task that completes when the image has been written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An option is out of range, or the image would be larger than the size limits of the options; nothing has been written.</exception>
    public Task ExportToImageAsync(Stream destination, KumikoImageExportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        options ??= new KumikoImageExportOptions { Scale = ExportDensity() };
        if (_scroll.ViewportWidth > 0 && _scroll.ViewportHeight > 0)
            options = options with { ViewportWidth = _scroll.ViewportWidth, ViewportHeight = _scroll.ViewportHeight };
        options = options with
        {
            OffsetX = _scroll.OffsetX,
            OffsetY = _scroll.OffsetY,
            SelectionModel = _selection,
            CellReadOnlyResolver = _editSession.CellReadOnlyResolver,
            Renderer = _renderer,
        };
        return KumikoImageExporter.ExportToImageAsync(_dataSource, _style, destination, options, _imageCache, cancellationToken);
    }

    private static float ExportDensity()
    {
        double density;
        try { density = DeviceDisplay.Current.MainDisplayInfo.Density; }
        catch (Exception) { density = 1; } // no display (a unit test host)
        return density > 0 && density <= 16 ? (float)density : 1f;
    }
}
