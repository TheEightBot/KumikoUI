#if WINDOWS
using System.Runtime.InteropServices;
using KumikoUI.Core.Export;
using Windows.Data.Pdf;
using Windows.Graphics.Printing;
using Windows.Storage.Streams;
using BitmapImage = Microsoft.UI.Xaml.Media.Imaging.BitmapImage;
using GetPreviewPageEventArgs = Microsoft.UI.Xaml.Printing.GetPreviewPageEventArgs;
using AddPagesEventArgs = Microsoft.UI.Xaml.Printing.AddPagesEventArgs;
using PaginateEventArgs = Microsoft.UI.Xaml.Printing.PaginateEventArgs;
using PreviewPageCountType = Microsoft.UI.Xaml.Printing.PreviewPageCountType;
using PrintDocument = Microsoft.UI.Xaml.Printing.PrintDocument;
using Stretch = Microsoft.UI.Xaml.Media.Stretch;
using UIElement = Microsoft.UI.Xaml.UIElement;
using WinSize = Windows.Foundation.Size;
using XamlImage = Microsoft.UI.Xaml.Controls.Image;

namespace KumikoUI.Printing;

/// <summary>
/// Prints a PDF through WinUI printing on Windows (#386): the MAUI Windows head and the Uno WinAppSDK head. Shared by both
/// hosts (linked from <c>src/Shared/Printing</c>).
/// </summary>
/// <remarks>
/// WinUI printing takes XAML elements, not a document, so each page of the PDF is rasterized with
/// <c>Windows.Data.Pdf</c> at <see cref="RenderDpi"/> into an image the size of the printer's page, when the print
/// preview or the printer asks for it. The system dialog shows the preview; it needs the window handle the grid is in.
/// </remarks>
internal sealed class WindowsPrintService : IKumikoPrintService
{
    /// <summary>The resolution pages are rasterized at: sharp text on paper at a bounded memory cost per page.</summary>
    internal const double RenderDpi = 150;

    private readonly Func<nint> _window;

    /// <param name="window">The handle of the window the grid is in, or zero when it is not in one.</param>
    public WindowsPrintService(Func<nint> window)
    {
        _window = window;
    }

    public bool IsSupported => _window() != 0 && IsPrintingSupported();

    private static bool IsPrintingSupported()
    {
        try
        {
            return PrintManager.IsSupported();
        }
        catch (COMException)
        {
            return false;
        }
    }

    public async Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        nint window = _window();
        if (window == 0 || !IsPrintingSupported()) return KumikoPrintResult.NotSupported;

        PdfDocument document;
        try
        {
            document = await PdfDocument.LoadFromStreamAsync(pdf.AsRandomAccessStream());
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException)
        {
            return KumikoPrintResult.Failed;
        }
        cancellationToken.ThrowIfCancellationRequested();

        using var job = new PrintSession(document, jobName);
        return await job.RunAsync(window);
    }

    /// <summary>One print dialog: the WinUI print document over the PDF's pages, and the outcome of its print task.</summary>
    private sealed class PrintSession : IDisposable
    {
        private readonly PdfDocument _document;
        private readonly string _jobName;
        private readonly PrintDocument _printDocument;
        private readonly IPrintDocumentSource _source;
        private readonly Dictionary<int, UIElement> _pages = new();
        private readonly TaskCompletionSource<KumikoPrintResult> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private WinSize _pageSize;

        public PrintSession(PdfDocument document, string jobName)
        {
            _document = document;
            _jobName = jobName;
            // Created on the UI thread, as WinUI printing requires
            _printDocument = new PrintDocument();
            _source = _printDocument.DocumentSource;
            _printDocument.Paginate += OnPaginate;
            _printDocument.GetPreviewPage += OnGetPreviewPage;
            _printDocument.AddPages += OnAddPages;
        }

        public async Task<KumikoPrintResult> RunAsync(nint window)
        {
            PrintManager manager;
            try
            {
                manager = PrintManagerInterop.GetForWindow(window);
            }
            catch (COMException)
            {
                return KumikoPrintResult.Failed;
            }

            manager.PrintTaskRequested += OnPrintTaskRequested;
            try
            {
                if (!await PrintManagerInterop.ShowPrintUIForWindowAsync(window)) return KumikoPrintResult.Failed;
                return await _completion.Task;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                return KumikoPrintResult.Failed;
            }
            finally
            {
                manager.PrintTaskRequested -= OnPrintTaskRequested;
            }
        }

        private void OnPrintTaskRequested(PrintManager sender, PrintTaskRequestedEventArgs args)
        {
            var task = args.Request.CreatePrintTask(_jobName, request => request.SetSource(_source));
            task.Completed += (_, e) => _completion.TrySetResult(e.Completion switch
            {
                PrintTaskCompletion.Submitted => KumikoPrintResult.Printed,
                PrintTaskCompletion.Failed => KumikoPrintResult.Failed,
                _ => KumikoPrintResult.Canceled, // Canceled, Abandoned
            });
        }

        private void OnPaginate(object sender, PaginateEventArgs e)
        {
            var size = e.PrintTaskOptions.GetPageDescription(0).PageSize;
            if (size != _pageSize)
            {
                _pageSize = size; // the paper changed: render again at the new size
                _pages.Clear();
            }
            _printDocument.SetPreviewPageCount((int)_document.PageCount, PreviewPageCountType.Final);
        }

        private async void OnGetPreviewPage(object sender, GetPreviewPageEventArgs e)
        {
            try
            {
                _printDocument.SetPreviewPage(e.PageNumber, await PageAsync(e.PageNumber));
            }
            catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException)
            {
                // The preview shows the page blank; printing renders it again
            }
        }

        private async void OnAddPages(object sender, AddPagesEventArgs e)
        {
            try
            {
                for (int number = 1; number <= _document.PageCount; number++)
                    _printDocument.AddPage(await PageAsync(number));
                _printDocument.AddPagesComplete();
            }
            catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException)
            {
                _completion.TrySetResult(KumikoPrintResult.Failed);
            }
        }

        /// <summary>Page <paramref name="number"/> (1-based) as an image the size of the printer's page.</summary>
        private async Task<UIElement> PageAsync(int number)
        {
            if (_pages.TryGetValue(number, out var cached)) return cached;

            var bitmap = new BitmapImage();
            using (var page = _document.GetPage((uint)(number - 1)))
            {
                double scale = RenderDpi / 96.0; // PdfPage.Size is in device-independent pixels
                var stream = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(stream, new PdfPageRenderOptions
                {
                    DestinationWidth = (uint)Math.Ceiling(page.Size.Width * scale),
                    DestinationHeight = (uint)Math.Ceiling(page.Size.Height * scale),
                });
                stream.Seek(0);
                await bitmap.SetSourceAsync(stream);
            }

            var image = new XamlImage { Source = bitmap, Stretch = Stretch.Uniform };
            if (_pageSize.Width > 0 && _pageSize.Height > 0)
            {
                image.Width = _pageSize.Width;
                image.Height = _pageSize.Height;
            }
            _pages[number] = image;
            return image;
        }

        public void Dispose()
        {
            _printDocument.Paginate -= OnPaginate;
            _printDocument.GetPreviewPage -= OnGetPreviewPage;
            _printDocument.AddPages -= OnAddPages;
            _pages.Clear();
        }
    }
}
#endif
