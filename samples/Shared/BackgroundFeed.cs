using System.Collections.ObjectModel;

namespace SampleApp.Shared;

/// <summary>
/// A stand-in for a socket or message-bus feed (#410): on a thread-pool thread, every <c>period</c> it runs
/// <c>tick</c> on the bound collection while holding <see cref="SyncRoot"/>, the lock the grid's
/// <c>CollectionSyncRoot</c> is set to. The grid's <c>CrossThreadChanges</c> is <c>Marshal</c> while it runs, so the
/// changes are applied on the UI thread at most once per <c>CrossThreadUpdateInterval</c>.
/// </summary>
public sealed class BackgroundFeed<T>
{
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private long _ticks;

    /// <summary>The lock the feed holds while it changes the collection. Give it to the grid as CollectionSyncRoot.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>Whether the feed runs.</summary>
    public bool IsRunning => _cts != null;

    /// <summary>The number of ticks run since the feed started.</summary>
    public long Ticks => Interlocked.Read(ref _ticks);

    /// <summary>
    /// Start changing <paramref name="items"/> every <paramref name="period"/>. <paramref name="tick"/> runs on a
    /// thread-pool thread, under <see cref="SyncRoot"/>; it adds, removes or edits items as a feed would.
    /// </summary>
    public void Start(ObservableCollection<T> items, TimeSpan period, Action<ObservableCollection<T>, Random> tick)
    {
        if (_cts != null) return;
        var cts = _cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _ticks, 0);
        _loop = Task.Run(async () =>
        {
            var random = new Random(7);
            using var timer = new PeriodicTimer(period);
            try
            {
                while (await timer.WaitForNextTickAsync(cts.Token))
                {
                    lock (SyncRoot) tick(items, random);
                    Interlocked.Increment(ref _ticks);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped.
            }
            finally
            {
                cts.Dispose();
            }
        });
    }

    /// <summary>
    /// Stop the feed. The task completes when its last tick has finished, so the collection is no longer changed;
    /// a second call while it stops returns the same wait.
    /// </summary>
    public Task StopAsync()
    {
        var cts = _cts;
        _cts = null;
        cts?.Cancel();
        return _loop ?? Task.CompletedTask;
    }
}
