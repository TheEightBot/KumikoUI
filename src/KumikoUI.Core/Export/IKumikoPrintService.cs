namespace KumikoUI.Core.Export;

/// <summary>
/// The platform's print service as the grid sees it: it takes a finished PDF document and shows the system print
/// dialog for it. KumikoUI.Core is platform-free, so each host (MAUI, Uno) supplies the implementation for its platforms
/// and assigns it to the grid's <c>PrintService</c> property; <see cref="KumikoPrintExtensions"/> writes the PDF and
/// hands it over. Assign your own to print another way (a kiosk printer, a server-side print queue, the OS viewer).
/// </summary>
public interface IKumikoPrintService
{
    /// <summary>
    /// Whether this service can print on the current device right now (the platform has a print system and, where it
    /// needs one, a window to show the dialog from). When <c>false</c>, printing returns
    /// <see cref="KumikoPrintResult.NotSupported"/> without writing anything.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// Shows the platform print dialog for <paramref name="pdf"/>. Called on the UI thread. The task completes when the
    /// platform no longer needs the document: when the job was handed to the print system, or the user closed the dialog.
    /// </summary>
    /// <param name="pdf">
    /// A readable, seekable stream positioned at the start of the PDF document. It stays open until the returned task
    /// completes and is closed and deleted afterwards, so the implementation must not keep it.
    /// </param>
    /// <param name="jobName">The name of the print job, shown in the dialog and the print queue.</param>
    /// <param name="cancellationToken">
    /// Cancels the wait before the dialog opens. Most platforms cannot close their dialog from code, so once it is open
    /// the task completes with the user's choice.
    /// </param>
    /// <returns>
    /// The outcome: <see cref="KumikoPrintResult.Printed"/>, <see cref="KumikoPrintResult.Canceled"/> by the user,
    /// <see cref="KumikoPrintResult.NotSupported"/> or <see cref="KumikoPrintResult.Failed"/>. Platform errors are
    /// returned as <see cref="KumikoPrintResult.Failed"/> rather than thrown.
    /// </returns>
    Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken);
}
