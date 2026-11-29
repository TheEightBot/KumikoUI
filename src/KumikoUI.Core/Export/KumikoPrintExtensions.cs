using KumikoUI.Core.Models;

namespace KumikoUI.Core.Export;

/// <summary>
/// Printing a <see cref="KumikoSource"/> (#386): the rows are exported as a PDF document to a temporary file, the file is
/// handed to an <see cref="IKumikoPrintService"/>, and the file is deleted when the service is done with it. The hosts'
/// <c>KumikoDataGrid.PrintAsync</c> calls this with the PDF exporter of KumikoUI.SkiaSharp and the platform's service.
/// </summary>
public static class KumikoPrintExtensions
{
    /// <summary>
    /// Exports <paramref name="source"/> with <paramref name="exporter"/> to a temporary file and prints it through
    /// <paramref name="printService"/>. Call it on the UI thread: the rows are copied there before the first
    /// <see langword="await"/> (as for any export), and the service is called back on the same context, because print
    /// dialogs belong to the UI thread. The temporary file is deleted on success, cancellation and failure.
    /// </summary>
    /// <param name="source">The grid's data source.</param>
    /// <param name="printService">
    /// The print service; <see langword="null"/>, or one whose <see cref="IKumikoPrintService.IsSupported"/> is
    /// <c>false</c>, returns <see cref="KumikoPrintResult.NotSupported"/> without exporting.
    /// </param>
    /// <param name="exporter">The exporter that writes the document the service prints, normally the PDF exporter.</param>
    /// <param name="jobName">The name of the print job, shown in the print dialog and the print queue.</param>
    /// <param name="options">What to export; <see langword="null"/> exports what the grid shows.</param>
    /// <param name="progress">Receives the export's progress; the print dialog itself reports only its outcome.</param>
    /// <param name="cancellationToken">
    /// Cancels the export with an <see cref="OperationCanceledException"/>. Once the print dialog is open, most platforms
    /// cannot close it from code; the task then completes with the user's choice.
    /// </param>
    /// <returns>The outcome reported by the print service.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/>, <paramref name="exporter"/> or <paramref name="jobName"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before the print dialog opened.</exception>
    /// <remarks>
    /// Exceptions of the export (invalid options, too many pages) and of the service propagate after the temporary file
    /// has been deleted. The file is written to <see cref="Path.GetTempPath"/>, so a large report does not sit in memory.
    /// </remarks>
    public static Task<KumikoPrintResult> PrintAsync(this KumikoSource source, IKumikoPrintService? printService,
        IKumikoExporter exporter, string jobName, KumikoExportOptions? options = null,
        IProgress<KumikoExportProgress>? progress = null, CancellationToken cancellationToken = default) =>
        PrintAsync(source, printService, exporter, jobName, options, progress, Path.GetTempPath(), cancellationToken);

    /// <summary>The same flow, with the directory of the temporary file given (tests).</summary>
    internal static async Task<KumikoPrintResult> PrintAsync(KumikoSource source, IKumikoPrintService? printService,
        IKumikoExporter exporter, string jobName, KumikoExportOptions? options,
        IProgress<KumikoExportProgress>? progress, string temporaryDirectory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(jobName);
        cancellationToken.ThrowIfCancellationRequested();
        if (printService is not { IsSupported: true }) return KumikoPrintResult.NotSupported;

        string path = TemporaryPath(temporaryDirectory, exporter.FileExtension);
        try
        {
            // FileShare.Read: services that print from a file (UIKit) open the same path while this stream is open.
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read,
                bufferSize: 81920, FileOptions.None);

            // The export takes its snapshot before its first await, on this (the UI) thread. No ConfigureAwait(false):
            // the print service shows a dialog and must be called back on the UI thread.
            await exporter.ExportAsync(source, file, options, progress, cancellationToken);
            await file.FlushAsync(cancellationToken);
            file.Position = 0;
            cancellationToken.ThrowIfCancellationRequested();

            return await printService.PrintPdfAsync(file, jobName, cancellationToken);
        }
        finally
        {
            DeleteQuietly(path);
        }
    }

    /// <summary>
    /// The job name the hosts' <c>PrintAsync</c> uses: the one given, else the document's title, else
    /// <see cref="KumikoStrings.PrintJobName"/>. Blank names count as not given.
    /// </summary>
    internal static string ResolveJobName(string? jobName, string? documentTitle, KumikoStrings strings) =>
        !string.IsNullOrWhiteSpace(jobName) ? jobName
        : !string.IsNullOrWhiteSpace(documentTitle) ? documentTitle
        : strings.PrintJobName;

    /// <summary>A file name no other print job uses: <c>kumiko-print-{guid}{extension}</c> in <paramref name="directory"/>.</summary>
    internal static string TemporaryPath(string directory, string extension) =>
        Path.Combine(directory, "kumiko-print-" + Guid.NewGuid().ToString("N") + extension);

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path); // no exception when the file is missing (it was never created)
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still open elsewhere (a platform reader that outlived the job): the system cleans its temp directory
        }
    }
}
