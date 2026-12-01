using System.Windows.Input;
using KumikoUI.Core.Export;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.Maui;

/// <summary>
/// Printing (#386): <see cref="PrintAsync"/> exports the grid as a PDF (the same document as
/// <see cref="KumikoPdfExportExtensions.ExportToPdfAsync"/>) to a temporary file and hands it to the platform's print
/// dialog through <see cref="PrintService"/>; the file is deleted afterwards.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>iOS and Mac Catalyst</b>: <c>UIPrintInteractionController</c> prints the PDF; on iPad and the Mac the panel
/// opens from the grid's bounds.</item>
/// <item><b>Android</b>: <c>PrintManager</c> with a print adapter that copies the PDF to the print framework. No
/// permission or manifest entry is needed.</item>
/// <item><b>Windows</b>: WinUI printing; each page of the PDF is rasterized (<c>Windows.Data.Pdf</c>, 150 dpi) when the
/// preview or the printer asks for it.</item>
/// </list>
/// The platform code is shared with the Uno host (<c>src/Shared/Printing</c>).
/// </remarks>
public partial class KumikoDataGrid
{
    private IKumikoPrintService? _printService;
    private bool _printServiceAssigned;
    private Command? _printCommand;

    /// <summary>
    /// The print service <see cref="PrintAsync"/> uses. Defaults to the platform's (see the remarks of this type); assign
    /// another to print another way, or <c>null</c> to turn printing off. Plain property (not bindable).
    /// </summary>
    public IKumikoPrintService? PrintService
    {
        get
        {
            if (!_printServiceAssigned) InitializePlatformPrintService();
            return _printService;
        }
        set
        {
            _printService = value;
            _printServiceAssigned = true;
            _printCommand?.ChangeCanExecute();
        }
    }

    /// <summary>
    /// Whether <see cref="PrintAsync"/> can show a print dialog: a <see cref="PrintService"/> is set and reports
    /// <see cref="IKumikoPrintService.IsSupported"/>. Read it when showing a Print button; the answer can change when the
    /// grid moves to another window.
    /// </summary>
    public bool CanPrint => PrintService?.IsSupported == true;

    /// <summary>
    /// Prints the grid: exports it as a paginated PDF document to a temporary file, shows the platform's print dialog for
    /// it, and deletes the file. Call it on the UI thread; the rows are copied there, then written off it.
    /// </summary>
    /// <param name="options">What to export; <c>null</c> prints what the grid shows (its sort, filter and grouping).</param>
    /// <param name="pdf">How the pages are laid out; <c>null</c> uses the defaults of <see cref="KumikoPdfOptions"/> (A4, print style).</param>
    /// <param name="jobName">
    /// The name of the print job in the dialog and the print queue; <c>null</c> uses the PDF's title
    /// (<see cref="KumikoPdfOptions.Metadata"/>) or <see cref="KumikoUI.Core.Models.KumikoStrings.PrintJobName"/>.
    /// </param>
    /// <param name="progress">Receives the export's progress; the dialog itself reports only its outcome.</param>
    /// <param name="cancellationToken">Cancels the export; once the print dialog is open it cannot be closed from code.</param>
    /// <returns>
    /// The outcome: <see cref="KumikoPrintResult.NotSupported"/> (returned, not thrown) when there is no print service
    /// for this platform; otherwise what the dialog reported.
    /// </returns>
    /// <exception cref="ArgumentException">The PDF options are invalid, or the document would exceed <see cref="KumikoPdfOptions.MaxPages"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before the dialog opened.</exception>
    public Task<KumikoPrintResult> PrintAsync(KumikoExportOptions? options = null, KumikoPdfOptions? pdf = null,
        string? jobName = null, IProgress<KumikoExportProgress>? progress = null, CancellationToken cancellationToken = default) =>
        _dataSource.PrintAsync(PrintService, new KumikoPdfExporter(pdf),
            KumikoPrintExtensions.ResolveJobName(jobName, pdf?.Metadata?.Title, _dataSource.Strings), options, progress,
            cancellationToken);

    /// <summary>
    /// A command that prints the grid with the default options (<see cref="PrintAsync"/>), for a toolbar button bound in
    /// XAML. Its parameter is ignored; it can execute when <see cref="CanPrint"/> is true.
    /// </summary>
    public ICommand PrintCommand => _printCommand ??= new Command(() => _ = PrintAsync(), () => CanPrint);

    /// <summary>Sets the platform's print service, or null on a platform without one (the net10.0 build the tests use).</summary>
    private void InitializePlatformPrintService()
    {
        _printServiceAssigned = true;
#if IOS || MACCATALYST
        _printService = new KumikoUI.Printing.ApplePrintService(() =>
            _canvasView.Handler?.PlatformView is UIKit.UIView view ? (view, view.Bounds) : null);
#elif ANDROID
        _printService = new KumikoUI.Printing.AndroidPrintService(() =>
            Microsoft.Maui.ApplicationModel.Platform.CurrentActivity ?? (_canvasView.Handler?.PlatformView as Android.Views.View)?.Context);
#elif WINDOWS
        _printService = new KumikoUI.Printing.WindowsPrintService(() =>
            Window?.Handler?.PlatformView is Microsoft.UI.Xaml.Window window ? WinRT.Interop.WindowNative.GetWindowHandle(window) : 0);
#else
        _printService = null;
#endif
    }
}
