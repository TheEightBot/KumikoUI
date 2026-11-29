using System.Globalization;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>An item the PDF tests export.</summary>
public sealed class Order
{
    public int Id { get; set; }
    public string Customer { get; set; } = "";
    public string Region { get; set; } = "";
    public decimal Amount { get; set; }
    public string Notes { get; set; } = "";
}

/// <summary>A write-only stream that is not seekable and records whether it was closed.</summary>
internal sealed class ForwardOnlyStream : Stream
{
    private readonly MemoryStream _inner = new();
    public bool Disposed { get; private set; }
    public byte[] ToArray() => _inner.ToArray();
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !Disposed;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);
    protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
}

/// <summary>Records every progress report synchronously (no synchronization context hop).</summary>
internal sealed class RecordingProgress : IProgress<KumikoExportProgress>
{
    public List<KumikoExportProgress> Reports { get; } = [];
    public void Report(KumikoExportProgress value)
    {
        lock (Reports) Reports.Add(value);
    }
}

internal static class Pdf
{
    /// <summary>The print style with the registered test font, so text and metrics are the same on every machine.</summary>
    public static KumikoPdfStyle Style { get; } = KumikoPdfStyle.Print with
    {
        CellFont = new KumikoFont(TestFonts.Latin, 9f),
        HeaderFont = new KumikoFont(TestFonts.Latin, 9f, bold: true),
        GroupHeaderFont = new KumikoFont(TestFonts.Latin, 9f, bold: true),
        SummaryFont = new KumikoFont(TestFonts.Latin, 9f, bold: true),
        PageTextFont = new KumikoFont(TestFonts.Latin, 8f),
    };

    public static KumikoPdfOptions Options { get; } = new() { Style = Style };

    public static List<Order> Orders(int count, Func<int, string>? notes = null) =>
        Enumerable.Range(1, count).Select(i => new Order
        {
            Id = i,
            Customer = "Customer " + i.ToString("D4", CultureInfo.InvariantCulture),
            Region = (i % 3) switch { 0 => "North", 1 => "South", _ => "West" },
            Amount = i * 10.5m,
            Notes = notes?.Invoke(i) ?? "",
        }).ToList();

    public static KumikoSource Source(IEnumerable<Order> items, bool withNotes = false, float width = 120f)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        var columns = new List<KumikoColumn>
        {
            new() { PropertyName = nameof(Order.Id), Header = "Id", ColumnType = KumikoColumnType.Numeric, Width = 60 },
            new() { PropertyName = nameof(Order.Customer), Header = "Customer", Width = width },
            new() { PropertyName = nameof(Order.Region), Header = "Region", Width = width },
            new() { PropertyName = nameof(Order.Amount), Header = "Amount", ColumnType = KumikoColumnType.Numeric, Format = "N2", Width = width },
        };
        if (withNotes) columns.Add(new KumikoColumn { PropertyName = nameof(Order.Notes), Header = "Notes", Width = 200 });
        source.SetColumns(columns);
        source.SetItems(items.ToList());
        return source;
    }

    public static async Task<PdfTextExtractor> ExportAsync(KumikoSource source, KumikoPdfOptions? pdf = null,
        KumikoExportOptions? options = null)
    {
        using var stream = new MemoryStream();
        await source.ExportToPdfAsync(stream, options, pdf ?? Options);
        return PdfTextExtractor.Read(stream.ToArray());
    }
}
