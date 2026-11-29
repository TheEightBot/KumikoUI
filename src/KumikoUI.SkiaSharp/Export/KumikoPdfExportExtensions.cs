using KumikoUI.Core.Export;
using KumikoUI.Core.Models;

namespace KumikoUI.SkiaSharp.Export;

/// <summary>PDF export of a <see cref="KumikoSource"/>.</summary>
public static class KumikoPdfExportExtensions
{
    /// <summary>
    /// Writes the source as a paginated PDF document to <paramref name="destination"/>; shorthand for
    /// <c>new KumikoPdfExporter(pdf).ExportAsync(...)</c>. Call it on the thread that owns the source (the UI thread).
    /// </summary>
    /// <param name="source">The grid's data source.</param>
    /// <param name="destination">A writable stream; it need not be seekable and is not closed.</param>
    /// <param name="options">What to export; <see langword="null"/> exports what the grid shows.</param>
    /// <param name="pdf">How the pages are laid out; <see langword="null"/> uses the defaults of <see cref="KumikoPdfOptions"/>.</param>
    /// <param name="progress">Receives the number of rows written; may be <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the export; the stream then holds an incomplete document.</param>
    /// <returns>A task that completes when the document has been written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The options are invalid, or the export needs more than <see cref="KumikoPdfOptions.MaxPages"/> pages; nothing has been written.</exception>
    public static Task ExportToPdfAsync(this KumikoSource source, Stream destination, KumikoExportOptions? options = null,
        KumikoPdfOptions? pdf = null, IProgress<KumikoExportProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        new KumikoPdfExporter(pdf).ExportAsync(source, destination, options, progress, cancellationToken);
}
