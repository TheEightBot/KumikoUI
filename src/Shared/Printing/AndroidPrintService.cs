#if ANDROID
using Android.Content;
using Android.OS;
using Android.Print;
using KumikoUI.Core.Export;

namespace KumikoUI.Printing;

/// <summary>
/// Prints a PDF with Android's <c>PrintManager</c> (#386): a <c>PrintDocumentAdapter</c> copies the document to the
/// descriptor the print framework hands it. Shared by the MAUI and Uno hosts (linked from <c>src/Shared/Printing</c>).
/// Needs an activity context, no permission and no manifest entry.
/// </summary>
internal sealed class AndroidPrintService : IKumikoPrintService
{
    private readonly Func<Context?> _context;

    /// <param name="context">The current activity (the print dialog is an activity started from it), or null when there is none.</param>
    public AndroidPrintService(Func<Context?> context)
    {
        _context = context;
    }

    public bool IsSupported => GetPrintManager() is not null;

    private PrintManager? GetPrintManager()
    {
        try
        {
            return _context()?.GetSystemService(Context.PrintService) as PrintManager;
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    public Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (GetPrintManager() is not { } manager) return Task.FromResult(KumikoPrintResult.NotSupported);

        var adapter = new PdfAdapter(pdf, jobName);
        try
        {
            adapter.Job = manager.Print(jobName, adapter, null);
        }
        catch (Java.Lang.Exception)
        {
            return Task.FromResult(KumikoPrintResult.Failed);
        }

        return adapter.Finished;
    }

    /// <summary>Hands the PDF to the print framework as it is: the framework lays out and previews the pages itself.</summary>
    private sealed class PdfAdapter : PrintDocumentAdapter
    {
        private readonly Stream _pdf;
        private readonly string _name;
        private readonly TaskCompletionSource<KumikoPrintResult> _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _writeFailed;

        public PdfAdapter(Stream pdf, string jobName)
        {
            _pdf = pdf;
            _name = jobName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? jobName : jobName + ".pdf";
        }

        /// <summary>The job the print manager created; read when the framework is done with the document.</summary>
        public PrintJob? Job { get; set; }

        /// <summary>Completes when the framework calls <see cref="OnFinish"/> (the dialog closed).</summary>
        public Task<KumikoPrintResult> Finished => _finished.Task;

        public override void OnLayout(PrintAttributes? oldAttributes, PrintAttributes? newAttributes,
            CancellationSignal? cancellationSignal, LayoutResultCallback? callback, Bundle? extras)
        {
            if (callback is null) return;
            if (cancellationSignal?.IsCanceled == true)
            {
                callback.OnLayoutCancelled();
                return;
            }

            var info = new PrintDocumentInfo.Builder(_name)
                .SetContentType(PrintContentType.Document)
                .SetPageCount(PrintDocumentInfo.PageCountUnknown)
                .Build();
            // The document does not change with the attributes: report a change only for the first layout
            callback.OnLayoutFinished(info, oldAttributes is null);
        }

        public override void OnWrite(PageRange[]? pages, ParcelFileDescriptor? destination,
            CancellationSignal? cancellationSignal, WriteResultCallback? callback)
        {
            if (callback is null || destination is null) return;
            try
            {
                using var output = new Java.IO.FileOutputStream(destination.FileDescriptor);
                _pdf.Position = 0;
                var buffer = new byte[81920];
                int read;
                while ((read = _pdf.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (cancellationSignal?.IsCanceled == true)
                    {
                        callback.OnWriteCancelled();
                        return;
                    }
                    output.Write(buffer, 0, read);
                }
                output.Flush();
                callback.OnWriteFinished(new[] { PageRange.AllPages! });
            }
            catch (Exception ex) when (ex is Java.Lang.Exception or IOException or ObjectDisposedException)
            {
                _writeFailed = true;
                callback.OnWriteFailed(ex.Message);
            }
        }

        public override void OnFinish()
        {
            base.OnFinish();
            _finished.TrySetResult(Outcome());
        }

        private KumikoPrintResult Outcome()
        {
            if (_writeFailed) return KumikoPrintResult.Failed;
            var job = Job;
            if (job is null) return KumikoPrintResult.Canceled;
            if (job.IsFailed) return KumikoPrintResult.Failed;
            if (job.IsCancelled) return KumikoPrintResult.Canceled;
            // Queued, started, blocked or already completed: the job reached the print spooler. Still "created" means
            // the user backed out of the dialog.
            return job.IsQueued || job.IsStarted || job.IsBlocked || job.IsCompleted
                ? KumikoPrintResult.Printed
                : KumikoPrintResult.Canceled;
        }
    }
}
#endif
