using System.Collections.ObjectModel;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's printing surface (#386): <c>PrintAsync</c> sends the grid's PDF to <c>PrintService</c> with the job
/// name it resolves, <c>CanPrint</c> and <c>PrintCommand</c> follow the service, and with no service (the net10.0 build
/// has no platform one) printing returns <see cref="KumikoPrintResult.NotSupported"/>.
/// </summary>
public class KumikoDataGridPrintingTests
{
    private sealed record Person(string Name, int Age, string City);

    private sealed class FakePrintService : IKumikoPrintService
    {
        public bool IsSupported { get; set; } = true;
        public List<(string JobName, byte[] Document, string? Path)> Jobs { get; } = new();

        public async Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
        {
            using var copy = new MemoryStream();
            await pdf.CopyToAsync(copy, cancellationToken);
            lock (Jobs) Jobs.Add((jobName, copy.ToArray(), (pdf as FileStream)?.Name));
            return KumikoPrintResult.Printed;
        }
    }

    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = new ObservableCollection<Person>(Enumerable.Range(0, 40).Select(i => new Person($"P{i}", 20 + i, i % 2 == 0 ? "Oslo" : "Rome"))),
            AnnounceChanges = false, // the announcement needs a real dispatcher
        };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 });
        grid.Columns.Add(new KumikoColumn { Header = "City", PropertyName = "City", Width = 100 });
        return grid;
    }

    private static string Text(byte[] document) => System.Text.Encoding.Latin1.GetString(document);

    [Fact]
    public async Task WithoutAPlatformService_PrintingIsNotSupported()
    {
        var grid = Grid();

        Assert.Null(grid.PrintService);
        Assert.False(grid.CanPrint);
        Assert.False(grid.PrintCommand.CanExecute(null));
        Assert.Equal(KumikoPrintResult.NotSupported, await grid.PrintAsync());
    }

    [Fact]
    public async Task PrintAsync_SendsTheGridsPdf_ToTheService_AndDeletesTheFile()
    {
        var grid = Grid();
        grid.GroupDescriptions.Add(new GroupDescription("City"));
        var service = new FakePrintService();
        grid.PrintService = service;

        var result = await grid.PrintAsync();

        Assert.Equal(KumikoPrintResult.Printed, result);
        var job = Assert.Single(service.Jobs);
        Assert.Equal("Data grid", job.JobName); // KumikoStrings.PrintJobName
        Assert.StartsWith("%PDF-", Text(job.Document));
        Assert.Contains("%%EOF", Text(job.Document));
        Assert.NotNull(job.Path);
        Assert.False(File.Exists(job.Path));
    }

    [Fact]
    public async Task TheJobName_IsTheArgument_ThenThePdfTitle_ThenTheLocalizedDefault()
    {
        // A grid per print: with no UI thread in the test, the code after an await runs on the pool, which the source
        // (bound to the thread that created it) refuses
        var service = new FakePrintService();
        KumikoDataGrid With(KumikoStrings? strings = null)
        {
            var grid = Grid();
            grid.PrintService = service;
            if (strings is not null) grid.DataSource.Strings = strings;
            return grid;
        }

        var named = With();
        var titled = With();
        var localized = With(KumikoStrings.Default with { PrintJobName = "Tabelle" });
        var printing = new[]
        {
            named.PrintAsync(jobName: "Pick list"),
            titled.PrintAsync(pdf: new KumikoPdfOptions { Metadata = new KumikoPdfMetadata { Title = "Orders" } }),
            localized.PrintAsync(),
        };
        await Task.WhenAll(printing);

        Assert.Equal(new[] { "Orders", "Pick list", "Tabelle" }, service.Jobs.Select(j => j.JobName).Order());
    }

    [Fact]
    public void CanPrint_And_PrintCommand_FollowTheService()
    {
        var grid = Grid();
        var command = grid.PrintCommand;
        int changes = 0;
        command.CanExecuteChanged += (_, _) => changes++;

        var service = new FakePrintService();
        grid.PrintService = service;
        Assert.True(grid.CanPrint);
        Assert.True(command.CanExecute(null));

        service.IsSupported = false;
        Assert.False(grid.CanPrint);
        Assert.False(command.CanExecute(null));

        grid.PrintService = null;
        Assert.False(grid.CanPrint);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task PrintCommand_Prints()
    {
        var grid = Grid();
        var service = new FakePrintService();
        grid.PrintService = service;

        grid.PrintCommand.Execute(null);

        // The export continues on the thread pool; wait for the job to arrive
        for (int i = 0; i < 200 && service.Jobs.Count == 0; i++) await Task.Delay(25);
        Assert.Single(service.Jobs);
    }
}
