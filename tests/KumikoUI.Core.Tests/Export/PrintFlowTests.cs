using System.Text;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Export.ExportTests;

namespace KumikoUI.Core.Tests.Export;

/// <summary>
/// Printing (#386): <see cref="KumikoPrintExtensions.PrintAsync"/> exports to a temporary file, hands it to the print
/// service with the job name, returns the service's outcome, and deletes the file on success, cancellation and failure.
/// The exporter here is CSV, which stands in for the PDF exporter: the flow only needs an <see cref="IKumikoExporter"/>.
/// </summary>
public sealed class PrintFlowTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("kumiko-print-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string[] TemporaryFiles() => Directory.GetFiles(_directory);

    /// <summary>A print service that records what it was given and answers with a fixed result.</summary>
    private sealed class FakePrintService : IKumikoPrintService
    {
        public bool IsSupported { get; set; } = true;
        public KumikoPrintResult Result { get; set; } = KumikoPrintResult.Printed;
        public Func<Stream, CancellationToken, Task>? OnPrint { get; set; }
        public int Calls { get; private set; }
        public string? JobName { get; private set; }
        public string? Content { get; private set; }
        public string? Path { get; private set; }
        public bool StreamWasAtStart { get; private set; }
        public bool PathExistedDuringPrint { get; private set; }

        public async Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
        {
            Calls++;
            JobName = jobName;
            StreamWasAtStart = pdf.CanSeek && pdf.Position == 0;
            Path = (pdf as FileStream)?.Name;
            PathExistedDuringPrint = Path is not null && File.Exists(Path);
            using (var reader = new StreamReader(pdf, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true))
                Content = await reader.ReadToEndAsync(cancellationToken);
            if (OnPrint is not null) await OnPrint(pdf, cancellationToken);
            return Result;
        }
    }

    /// <summary>An exporter that fails after writing some bytes.</summary>
    private sealed class FailingExporter : IKumikoExporter
    {
        public string FormatName => "Broken";
        public string FileExtension => ".pdf";
        public string MediaType => "application/pdf";

        public async Task ExportAsync(KumikoSource source, Stream destination, KumikoExportOptions? options = null,
            IProgress<KumikoExportProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            await destination.WriteAsync(new byte[] { 1, 2, 3 }, cancellationToken);
            throw new InvalidOperationException("broken");
        }
    }

    private Task<KumikoPrintResult> Print(IKumikoPrintService? service, IKumikoExporter? exporter = null,
        KumikoSource? source = null, IProgress<KumikoExportProgress>? progress = null, CancellationToken token = default) =>
        KumikoPrintExtensions.PrintAsync(source ?? Source(), service, exporter ?? new KumikoCsvExporter(), "Orders",
            options: null, progress, _directory, token);

    [Fact]
    public async Task Prints_TheExportedDocument_FromTheStart_WithTheJobName()
    {
        var service = new FakePrintService();

        var result = await Print(service);

        Assert.Equal(KumikoPrintResult.Printed, result);
        Assert.Equal(1, service.Calls);
        Assert.Equal("Orders", service.JobName);
        Assert.True(service.StreamWasAtStart);
        Assert.Equal(Source().ExportToCsvString(), service.Content);
    }

    [Fact]
    public async Task TheDocument_IsATemporaryFile_DeletedAfterPrinting()
    {
        var service = new FakePrintService();

        await Print(service);

        Assert.True(service.PathExistedDuringPrint);
        Assert.StartsWith(_directory, service.Path);
        Assert.EndsWith(".csv", service.Path); // the exporter's extension
        Assert.Contains("kumiko-print-", service.Path);
        Assert.Empty(TemporaryFiles());
    }

    [Theory]
    [InlineData(KumikoPrintResult.Canceled)]
    [InlineData(KumikoPrintResult.Failed)]
    public async Task ReturnsTheServicesOutcome_AndDeletesTheFile(KumikoPrintResult outcome)
    {
        var service = new FakePrintService { Result = outcome };

        Assert.Equal(outcome, await Print(service));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task NoService_ReturnsNotSupported_WithoutExporting()
    {
        Assert.Equal(KumikoPrintResult.NotSupported, await Print(null));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task UnsupportedService_ReturnsNotSupported_WithoutCallingIt()
    {
        var service = new FakePrintService { IsSupported = false };
        var progress = new List<KumikoExportProgress>();

        var result = await Print(service, progress: new SyncProgress(progress));

        Assert.Equal(KumikoPrintResult.NotSupported, result);
        Assert.Equal(0, service.Calls);
        Assert.Empty(progress); // nothing was exported
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task CanceledBeforeStart_Throws_AndLeavesNoFile()
    {
        var service = new FakePrintService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Print(service, token: cts.Token));
        Assert.Equal(0, service.Calls);
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task CanceledDuringTheExport_Throws_DoesNotPrint_AndDeletesTheFile()
    {
        var service = new FakePrintService();
        using var cts = new CancellationTokenSource();
        var source = Source(Enumerable.Range(0, 20_000).Select(i => new Person { Name = "P" + i }));
        int reads = 0;
        source.SetColumns(new[]
        {
            new KumikoColumn
            {
                Header = "N",
                ValueAccessor = i =>
                {
                    if (Interlocked.Increment(ref reads) == 500) cts.Cancel();
                    return ((Person)i).Name;
                },
            },
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Print(service, source: source, token: cts.Token));
        Assert.Equal(0, service.Calls);
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task CanceledWhileTheDialogIsOpen_DeletesTheFile()
    {
        using var cts = new CancellationTokenSource();
        var service = new FakePrintService
        {
            OnPrint = (_, token) =>
            {
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Print(service, token: cts.Token));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task ExportFailure_Propagates_AndDeletesTheFile()
    {
        var service = new FakePrintService();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Print(service, new FailingExporter()));

        Assert.Equal("broken", error.Message);
        Assert.Equal(0, service.Calls);
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task ServiceFailure_Propagates_AndDeletesTheFile()
    {
        var service = new FakePrintService { OnPrint = (_, _) => throw new IOException("printer on fire") };

        await Assert.ThrowsAsync<IOException>(() => Print(service));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public async Task Progress_CoversTheExport()
    {
        var service = new FakePrintService();
        var reports = new List<KumikoExportProgress>();

        await Print(service, progress: new SyncProgress(reports));

        Assert.NotEmpty(reports);
        Assert.Equal(People().Count, reports[^1].RowsWritten);
    }

    [Fact]
    public async Task ThePublicOverload_UsesTheSystemTempDirectory_AndCleansUp()
    {
        var service = new FakePrintService();

        var result = await Source().PrintAsync(service, new KumikoCsvExporter(), "Orders");

        Assert.Equal(KumikoPrintResult.Printed, result);
        Assert.NotNull(service.Path);
        Assert.Equal(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetDirectoryName(Path.GetFullPath(service.Path!)));
        Assert.False(File.Exists(service.Path));
    }

    [Fact]
    public async Task NullArguments_Throw()
    {
        var service = new FakePrintService();
        await Assert.ThrowsAsync<ArgumentNullException>(() => KumikoPrintExtensions.PrintAsync(null!, service, new KumikoCsvExporter(), "x"));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Source().PrintAsync(service, null!, "x"));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Source().PrintAsync(service, new KumikoCsvExporter(), null!));
    }

    [Fact]
    public void PrintJobName_HasAnEnglishDefault() => Assert.Equal("Data grid", KumikoStrings.Default.PrintJobName);

    [Theory]
    [InlineData("Pick list", "Orders", "Pick list")]
    [InlineData(null, "Orders", "Orders")]
    [InlineData(" ", "Orders", "Orders")]
    [InlineData(null, null, "Tabelle")]
    [InlineData("", "", "Tabelle")]
    public void ResolveJobName_PrefersTheArgument_ThenTheTitle_ThenTheStrings(string? jobName, string? title, string expected) =>
        Assert.Equal(expected, KumikoPrintExtensions.ResolveJobName(jobName, title, KumikoStrings.Default with { PrintJobName = "Tabelle" }));

    /// <summary>Records reports on the reporting thread (no synchronization context hop).</summary>
    private sealed class SyncProgress(List<KumikoExportProgress> reports) : IProgress<KumikoExportProgress>
    {
        public void Report(KumikoExportProgress value) { lock (reports) reports.Add(value); }
    }
}
