namespace KumikoUI.SkiaSharp.Export.Internal;

/// <summary>
/// The bytes Skia's PDF writer produces, buffered so they reach the destination in large writes: synchronously after a
/// page slice when the export runs on a pool thread, asynchronously between chunks when it reads on the caller's thread
/// (so the UI thread never blocks on the destination).
/// </summary>
internal sealed class PdfOutputBuffer
{
    private const int FlushThreshold = 64 * 1024;

    private readonly Stream _destination;
    private readonly bool _canBlock;

    public PdfOutputBuffer(Stream destination, bool canBlock)
    {
        _destination = destination;
        _canBlock = canBlock;
    }

    /// <summary>The stream Skia writes into.</summary>
    public MemoryStream Buffer { get; } = new(FlushThreshold * 2);

    /// <summary>After a page slice: sends the buffer when it is large and writing may block.</summary>
    public void AfterSlice()
    {
        if (!_canBlock || Buffer.Length < FlushThreshold) return;
        _destination.Write(Buffer.GetBuffer(), 0, (int)Buffer.Length);
        Buffer.SetLength(0);
    }

    /// <summary>Between chunks of a caller-thread export: sends the buffer without blocking.</summary>
    public async ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        if (Buffer.Length < FlushThreshold) return;
        await SendAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Sends everything left.</summary>
    public async ValueTask SendAsync(CancellationToken cancellationToken)
    {
        if (Buffer.Length == 0) return;
        await _destination.WriteAsync(Buffer.GetBuffer().AsMemory(0, (int)Buffer.Length), cancellationToken).ConfigureAwait(!_canBlock);
        Buffer.SetLength(0);
    }
}
