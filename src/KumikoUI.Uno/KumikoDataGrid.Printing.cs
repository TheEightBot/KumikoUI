using System.Windows.Input;
using KumikoUI.Core.Export;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.Uno;

/// <summary>
/// Printing (#386): <see cref="PrintAsync"/> exports the grid as a PDF (the same document as
/// <see cref="KumikoPdfExportExtensions.ExportToPdfAsync"/>) to a temporary file and hands it to the platform's print
/// dialog through <see cref="PrintService"/>; the file is deleted afterwards.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>iOS</b>: <c>UIPrintInteractionController</c> prints the PDF; on iPad the panel opens from the grid's bounds.</item>
/// <item><b>Android</b>: <c>PrintManager</c> with a print adapter that copies the PDF to the print framework. No
/// permission or manifest entry is needed.</item>
/// <item><b>Windows (WinAppSDK)</b>: WinUI printing; each page of the PDF is rasterized (<c>Windows.Data.Pdf</c>,
/// 150 dpi) when the preview or the printer asks for it.</item>
/// <item><b>WebAssembly</b>: the PDF is loaded into a hidden frame and printed with the browser's print dialog. The
/// browser does not report whether the user printed, so the result is <see cref="KumikoPrintResult.Printed"/> once the
/// dialog opened.</item>
/// <item><b>Desktop (Skia on Windows, macOS and Linux)</b>: there is no print service common to the three systems, so
/// <see cref="PrintService"/> is null, <see cref="CanPrint"/> is false and <see cref="PrintAsync"/> returns
/// <see cref="KumikoPrintResult.NotSupported"/>. Assign your own <see cref="IKumikoPrintService"/> (for example one that
/// opens the PDF in the system viewer) to print there.</item>
/// </list>
/// The iOS, Android and Windows code is shared with the MAUI host (<c>src/Shared/Printing</c>).
/// </remarks>
public partial class KumikoDataGrid
{
    private IKumikoPrintService? _printService;
    private bool _printServiceAssigned;
    private PrintGridCommand? _printCommand;

    /// <summary>
    /// The print service <see cref="PrintAsync"/> uses. Defaults to the platform's (see the remarks of this type; null on
    /// the desktop head); assign another to print another way, or <c>null</c> to turn printing off. Plain property (not a
    /// dependency property).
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
            _printCommand?.RaiseCanExecuteChanged();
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
    public ICommand PrintCommand => _printCommand ??= new PrintGridCommand(() => CanPrint, () => _ = PrintAsync());

    private void InitializePlatformPrintService()
    {
        _printServiceAssigned = true;
        _printService = CreatePlatformPrintService(this);
    }

    /// <summary>
    /// The platform's print service for <paramref name="grid"/>, or null on a head without one (desktop, the reference
    /// build). Internal for the tests, which run on the desktop head.
    /// </summary>
    internal static IKumikoPrintService? CreatePlatformPrintService(KumikoDataGrid? grid)
    {
#if IOS
        return grid is null ? null : new KumikoUI.Printing.ApplePrintService(grid.GetPrintAnchor);
#elif ANDROID
        return new KumikoUI.Printing.AndroidPrintService(() => global::Uno.UI.ContextHelper.Current);
#elif WINDOWS
        return grid is null ? null : new KumikoUI.Printing.WindowsPrintService(grid.GetWindowHandle);
#elif BROWSERWASM
        return OperatingSystem.IsBrowser() ? new Printing.BrowserPrintService() : null;
#else
        return null;
#endif
    }

#if IOS
    /// <summary>The key window and the grid's bounds in it, which the print panel opens from on iPad.</summary>
    private (UIKit.UIView View, CoreGraphics.CGRect Rect)? GetPrintAnchor()
    {
        if (KumikoControlHost.GetHapticWindow() is not { } window || XamlRoot is null) return null;
        try
        {
            var origin = TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0, 0));
            return (window, new CoreGraphics.CGRect(origin.X, origin.Y, ActualWidth, ActualHeight));
        }
        catch (ArgumentException)
        {
            return (window, window.Bounds);
        }
    }
#endif

#if WINDOWS
    /// <summary>The handle of the window the grid is in, or zero when it is not in one.</summary>
    private nint GetWindowHandle()
    {
        if (XamlRoot?.ContentIslandEnvironment is not { } environment) return 0;
        return Microsoft.UI.Win32Interop.GetWindowFromWindowId(environment.AppWindowId);
    }
#endif

}

/// <summary><see cref="KumikoDataGrid.PrintCommand"/>: executable while the grid can print; the parameter is ignored.</summary>
internal sealed class PrintGridCommand(Func<bool> canExecute, Action execute) : ICommand
{
    /// <summary>Raised when the grid's print service is replaced.</summary>
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute();

    public void Execute(object? parameter)
    {
        if (canExecute()) execute();
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
