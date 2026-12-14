using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Export.Excel;
using KumikoUI.SkiaSharp.Export;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Export to CSV (#323), Excel (#324) and PDF (#340): the grid's rows as the user sees them, written through
/// <c>ExportToCsvAsync</c>, <c>ExportToExcelAsync</c> (the KumikoUI.Export.Excel package) or <c>ExportToPdfAsync</c>
/// (KumikoUI.SkiaSharp) to a file in the cache directory and handed to the platform's share sheet, which offers saving
/// it (Files on iOS, the document picker on Mac Catalyst, "Save as" on Windows). Print (#386) sends the same PDF to the
/// platform's print dialog. Select rows or group the grid and export or print again. "Mask names, keep colors" shows
/// the per-cell callback (#385): the Name column is masked and the grid's conditional colors are written into the Excel
/// and PDF files (and the printed pages).
/// </summary>
public partial class ExportPage : ContentPage
{
    private enum Format { Csv, Excel, Pdf, Image }

    public ExportPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = ShowcaseData.CreateRows(250, _ => "");
        // The grid's own conditional colors (high salaries, top scores, inactive rows): the export can carry them.
        var style = kumiko.GridStyle;
        ShowcaseData.Apply(style);
        kumiko.GridStyle = style;
    }

    private void OnGroupChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (e.Value)
            kumiko.GroupDescriptions.Add(new GroupDescription("Department"));
        else
            kumiko.GroupDescriptions.Clear();
    }

    private void OnExportClicked(object? sender, EventArgs e) => _ = ExportAsync(Format.Csv);

    private void OnExportExcelClicked(object? sender, EventArgs e) => _ = ExportAsync(Format.Excel);

    private void OnExportPdfClicked(object? sender, EventArgs e) => _ = ExportAsync(Format.Pdf);

    private void OnExportImageClicked(object? sender, EventArgs e) => _ = ExportAsync(Format.Image);

    /// <summary>
    /// Print (#386): the same PDF, handed to the platform's print dialog (AirPrint on iOS and Mac Catalyst, the print
    /// framework on Android, the Windows print dialog) through <c>KumikoDataGrid.PrintAsync</c>.
    /// </summary>
    private async void OnPrintClicked(object? sender, EventArgs e)
    {
        if (!kumiko.CanPrint)
        {
            statusLabel.Text = "Printing is not available here.";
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
                KumikoPrintResult.NotSupported => "Printing is not available here.",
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
        if (selectedCheck.IsChecked)
        {
            options = options with
            {
                Rows = KumikoExportRows.Selected,
                Selection = KumikoExportSelection.FromSelection(kumiko.Selection),
            };
        }

        if (maskCheck.IsChecked)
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

    // Paginated A4 pages in the grid's fonts and colors: the header row and open groups repeat on every page.
    // Image export (#402): the first 25 rows (a row range) at twice their size, with the selection drawn, as a PNG.
    private static KumikoImageExportOptions ImageOptions() => new()
    {
        Scope = KumikoImageExportScope.RowRange,
        FirstRow = 0,
        RowCount = 25,
        Scale = 2,
        IncludeSelection = true,
    };

    private KumikoPdfOptions PdfOptions() => new()
    {
        Header = "{title} - {date}",
        Metadata = new KumikoPdfMetadata { Title = "Employees" },
        Style = KumikoPdfStyle.FromGridStyle(kumiko.GridStyle),
    };

    private async Task ExportAsync(Format format)
    {
        var options = Options();

        var (fileName, mediaType, name) = format switch
        {
            Format.Excel => ("employees.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Excel"),
            Format.Pdf => ("employees.pdf", "application/pdf", "PDF"),
            Format.Image => ("employees.png", "image/png", "image"),
            _ => ("employees.csv", "text/csv", "CSV"),
        };

        try
        {
            string path = Path.Join(FileSystem.CacheDirectory, fileName);
            var progress = new Progress<KumikoExportProgress>(p => statusLabel.Text = $"{p.RowsWritten} of {p.TotalRows} rows");
            await using (var file = File.Create(path))
            {
                // On the UI thread: the rows are copied here, then written on a pool thread.
                switch (format)
                {
                    case Format.Excel:
                        // Typed cells, the grid's widths and colors, a frozen header with filters, groups as outlines.
                        var xlsx = new KumikoXlsxOptions { SheetName = "Employees", UseGridColors = true, Style = kumiko.GridStyle };
                        await kumiko.DataSource.ExportToExcelAsync(file, options, xlsx, progress);
                        break;
                    case Format.Pdf:
                        await kumiko.DataSource.ExportToPdfAsync(file, options, PdfOptions(), progress);
                        break;
                    case Format.Image:
                        await kumiko.ExportToImageAsync(file, ImageOptions());
                        break;
                    default:
                        await kumiko.DataSource.ExportToCsvAsync(file, options, progress: progress);
                        break;
                }
            }

            statusLabel.Text = "Exported.";
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Export " + name,
                File = new ShareFile(path, mediaType),
            });
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            statusLabel.Text = "Export failed: " + ex.Message;
        }
    }
}
