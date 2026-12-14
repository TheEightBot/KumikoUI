using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Export.Excel;
using KumikoUI.SkiaSharp.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;
using Windows.Storage.Pickers;

namespace SampleApp.Uno;

/// <summary>
/// Export to CSV (#323), Excel (#324) and PDF (#340, ← SampleApp.Maui ExportPage): the grid's rows as the user sees
/// them, written through <c>ExportToCsvAsync</c>, <c>ExportToExcelAsync</c> (the KumikoUI.Export.Excel package) or
/// <c>ExportToPdfAsync</c> (KumikoUI.SkiaSharp) to the file the user picks in the platform's save dialog. Print (#386)
/// sends the same PDF to the platform's print dialog. Select rows or group the grid and export or print again. "Mask
/// names, keep colors" shows the per-cell callback (#385): the Name column is masked and the grid's conditional colors
/// are written into the Excel and PDF files (and the printed pages).
/// </summary>
public sealed partial class ExportPage : Page
{
    private enum Format { Csv, Excel, Pdf, Image }

    public ExportPage()
    {
        this.InitializeComponent();
        kumiko.ItemsSource = ShowcaseData.CreateRows(250, _ => "");
        // The grid's own conditional colors (high salaries, top scores, inactive rows): the export can carry them.
        var style = kumiko.GridStyle;
        ShowcaseData.Apply(style);
        kumiko.GridStyle = style;
    }

    private void OnGroupChanged(object sender, RoutedEventArgs e)
    {
        if (groupCheck.IsChecked == true)
            kumiko.GroupDescriptions.Add(new GroupDescription("Department"));
        else
            kumiko.GroupDescriptions.Clear();
    }

    private void OnExportClicked(object sender, RoutedEventArgs e) => _ = ExportAsync(Format.Csv);

    private void OnExportExcelClicked(object sender, RoutedEventArgs e) => _ = ExportAsync(Format.Excel);

    private void OnExportPdfClicked(object sender, RoutedEventArgs e) => _ = ExportAsync(Format.Pdf);

    private void OnExportImageClicked(object sender, RoutedEventArgs e) => _ = ExportAsync(Format.Image);

    /// <summary>
    /// Print (#386): the same PDF, handed to the platform's print dialog through <c>KumikoDataGrid.PrintAsync</c> (iOS,
    /// Android, Windows and the browser). The desktop head has no print service, so the button reports that.
    /// </summary>
    private async void OnPrintClicked(object sender, RoutedEventArgs e)
    {
        if (!kumiko.CanPrint)
        {
            statusLabel.Text = "Printing is not available on this platform.";
            return;
        }

        try
        {
            var progress = new Progress<KumikoExportProgress>(p => statusLabel.Text = $"{p.RowsWritten} of {p.TotalRows} rows");
            var result = await kumiko.PrintAsync(Options(), PdfOptions(), progress: progress);
            statusLabel.Text = result switch
            {
                KumikoPrintResult.Printed => "Sent to the printer.",
                KumikoPrintResult.Canceled => "Printing canceled.",
                KumikoPrintResult.NotSupported => "Printing is not available on this platform.",
                _ => "Printing failed.",
            };
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            statusLabel.Text = "Printing failed: " + ex.Message;
        }
    }

    private KumikoExportOptions Options()
    {
        var options = new KumikoExportOptions();
        if (selectedCheck.IsChecked == true)
        {
            options = options with
            {
                Rows = KumikoExportRows.Selected,
                Selection = KumikoExportSelection.FromSelection(kumiko.Selection),
            };
        }

        if (maskCheck.IsChecked == true)
        {
            // Per-cell control: the Name column is masked, and the grid's cell and row colors reach the Excel and PDF files.
            // The resolvers and the callback run on the thread that reads the values (a pool thread), so they keep no state.
            options = options with
            {
                ApplyCellStyles = true,
                CellStyleResolver = kumiko.GridStyle.CellStyleResolver,
                RowStyleResolver = kumiko.GridStyle.RowStyleResolver,
                ExportingCell = ShowcaseData.MaskName,
            };
        }
        return options;
    }

    // Image export (#402): the first 25 rows (a row range) at twice their size, with the selection drawn, as a PNG.
    private static KumikoImageExportOptions ImageOptions() => new()
    {
        Scope = KumikoImageExportScope.RowRange,
        FirstRow = 0,
        RowCount = 25,
        Scale = 2,
        IncludeSelection = true,
    };

    // Paginated A4 pages in the grid's fonts and colors: the header row and open groups repeat on every page.
    private KumikoPdfOptions PdfOptions() => new()
    {
        Header = "{title} - {date}",
        Metadata = new KumikoPdfMetadata { Title = "Employees" },
        Style = KumikoPdfStyle.FromGridStyle(kumiko.GridStyle),
    };

    private async Task ExportAsync(Format format)
    {
        var options = Options();

        try
        {
            var picker = new FileSavePicker { SuggestedFileName = "employees" };
            switch (format)
            {
                case Format.Excel:
                    picker.FileTypeChoices.Add("Excel workbook", new List<string> { ".xlsx" });
                    break;
                case Format.Pdf:
                    picker.FileTypeChoices.Add("PDF document", new List<string> { ".pdf" });
                    break;
                case Format.Image:
                    picker.FileTypeChoices.Add("PNG image", new List<string> { ".png" });
                    break;
                default:
                    picker.FileTypeChoices.Add("CSV", new List<string> { ".csv" });
                    break;
            }
#if WINDOWS
            // WinAppSDK pickers need the window they belong to.
            WinRT.Interop.InitializeWithWindow.Initialize(picker,
                WinRT.Interop.WindowNative.GetWindowHandle(App.CurrentWindow));
#endif
            var file = await picker.PickSaveFileAsync();
            if (file is null) return; // canceled

            var progress = new Progress<KumikoExportProgress>(p => statusLabel.Text = $"{p.RowsWritten} of {p.TotalRows} rows");
            await using var stream = await file.OpenStreamForWriteAsync();
            stream.SetLength(0);
            // On the UI thread: the rows are copied here, then written on a pool thread.
            switch (format)
            {
                case Format.Excel:
                    // Typed cells, the grid's widths and colors, a frozen header with filters, groups as outlines.
                    var xlsx = new KumikoXlsxOptions { SheetName = "Employees", UseGridColors = true, Style = kumiko.GridStyle };
                    await kumiko.DataSource.ExportToExcelAsync(stream, options, xlsx, progress);
                    break;
                case Format.Pdf:
                    await kumiko.DataSource.ExportToPdfAsync(stream, options, PdfOptions(), progress);
                    break;
                case Format.Image:
                    await kumiko.ExportToImageAsync(stream, ImageOptions());
                    break;
                default:
                    await kumiko.DataSource.ExportToCsvAsync(stream, options, progress: progress);
                    break;
            }

            statusLabel.Text = "Exported.";
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            statusLabel.Text = "Export failed: " + ex.Message;
        }
    }
}
