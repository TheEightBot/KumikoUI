using BenchmarkDotNet.Attributes;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.Benchmarks;

/// <summary>
/// The PDF exporter (#340) on 100 000 rows × 6 columns: A4 pages with a repeated header row and footer, written to a
/// stream that discards the bytes. <see cref="Grouped"/> adds one grouping level with a group summary, so group headers
/// repeat with "(continued)". Not a gate: the numbers are recorded in bench/README.md.
/// </summary>
[MemoryDiagnoser]
public class PdfExportBenchmarks
{
    /// <summary>The number of rows; 100 000 in the benchmark, set by the memory runner.</summary>
    internal int Rows { get; set; } = 100_000;

    /// <summary>Whether the rows are grouped (one level, with a group summary).</summary>
    [Params(false, true)]
    public bool Grouped { get; set; }

    private List<Item> _items = null!;

    [GlobalSetup]
    public void Setup()
    {
        _items = Enumerable.Range(0, Rows).Select(i => new Item
        {
            Id = i,
            Name = "Customer " + i.ToString("D6", System.Globalization.CultureInfo.InvariantCulture),
            Region = (i % 7) switch { 0 => "North", 1 => "South", 2 => "East", 3 => "West", 4 => "Central", 5 => "Coast", _ => "Inland" },
            Amount = i * 1.25m,
            Date = new DateTime(2020, 1, 1).AddDays(i % 2000),
            Active = i % 3 == 0,
        }).ToList();
    }

    /// <summary>One export of every row; the source is built per call because a source is bound to the thread that first uses it.</summary>
    [Benchmark]
    public Task ExportPdf() => ExportPdfAsync(Stream.Null);

    /// <summary>Exports every row to <paramref name="destination"/>.</summary>
    internal async Task ExportPdfAsync(Stream destination)
    {
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", ColumnType = KumikoColumnType.Numeric, Width = 70, ValueAccessor = o => ((Item)o).Id },
            new KumikoColumn { Header = "Name", Width = 160, ValueAccessor = o => ((Item)o).Name },
            new KumikoColumn { Header = "Region", PropertyName = "Region", Width = 100, ValueAccessor = o => ((Item)o).Region },
            new KumikoColumn { Header = "Amount", PropertyName = "Amount", ColumnType = KumikoColumnType.Numeric, Format = "N2", Width = 110, ValueAccessor = o => ((Item)o).Amount },
            new KumikoColumn { Header = "Date", ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd", Width = 100, ValueAccessor = o => ((Item)o).Date },
            new KumikoColumn { Header = "Active", ColumnType = KumikoColumnType.Boolean, Width = 70, ValueAccessor = o => ((Item)o).Active },
        });
        source.SetItems(_items);
        if (Grouped)
        {
            source.AddGroupDescription(new GroupDescription("Region"));
            source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Title = "Subtotal", Columns = { new SummaryColumnDescription("Amount", SummaryType.Sum) } });
        }

        await source.ExportToPdfAsync(destination, new KumikoExportOptions(), new KumikoPdfOptions());
    }

    /// <summary>The rows, built once.</summary>
    internal List<Item> Items => _items;

    /// <summary>A row of the benchmark.</summary>
    public sealed class Item
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Region { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime Date { get; set; }
        public bool Active { get; set; }
    }
}

/// <summary>One measured 100 000-row PDF export: time, managed allocation and peak working set (run with <c>pdf-memory</c>).</summary>
internal static class PdfExportMemory
{
    public static async Task RunAsync(bool grouped, int rows = 100_000)
    {
        var bench = new PdfExportBenchmarks { Grouped = grouped, Rows = rows };
        bench.Setup();
        // Warm up (JIT, fonts) and count the pages: Skia writes one "/Type /Page" dictionary per page.
        var counted = new MemoryStream();
        await bench.ExportPdfAsync(counted);
        string text = System.Text.Encoding.Latin1.GetString(counted.GetBuffer(), 0, (int)counted.Length);
        int pages = System.Text.RegularExpressions.Regex.Count(text, @"/Type /Page(?!s)");
        counted = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var process = System.Diagnostics.Process.GetCurrentProcess();
        process.Refresh();
        long before = process.WorkingSet64;
        long allocated = GC.GetTotalAllocatedBytes(precise: true);
        // macOS reports no peak working set: sample it while the export runs.
        long peak = before;
        using var sampling = new CancellationTokenSource();
        var sampler = Task.Run(async () =>
        {
            while (!sampling.IsCancellationRequested)
            {
                process.Refresh();
                peak = Math.Max(peak, process.WorkingSet64);
                await Task.Delay(10);
            }
        });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await bench.ExportPdf();
        clock.Stop();
        sampling.Cancel();
        await sampler;
        allocated = GC.GetTotalAllocatedBytes(precise: true) - allocated;
        process.Refresh();
        Console.WriteLine($"PDF export, {rows:N0} rows x 6 columns{(grouped ? ", grouped" : "")}, {pages:N0} pages: {clock.ElapsedMilliseconds} ms, " +
            $"{allocated / (1024 * 1024)} MB allocated, working set {before / (1024 * 1024)} MB before, peak {peak / (1024 * 1024)} MB");
    }
}
