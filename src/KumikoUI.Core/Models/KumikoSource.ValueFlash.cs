namespace KumikoUI.Core.Models;

// Value flashes (#399): when an item reports a changed value of a column that flashes, and that cell is on screen (the
// display text cache still holds its old value), the change is queued here. The renderer takes the queue once per frame
// and starts the flashes on the input controller's animation clock. Nothing is queued for off-screen cells, so scrolling
// never shows stale flashes, nor for values the grid's own editor wrote.
public sealed partial class KumikoSource
{
    /// <summary>A changed cell waiting for the renderer: its item and column, and 1 (rose), -1 (fell) or 0.</summary>
    internal readonly record struct PendingFlash(object Item, KumikoColumn Column, int Direction);

    private const int FlashQueueCapacity = 256;

    private readonly PendingFlash[] _flashQueue = new PendingFlash[FlashQueueCapacity];
    private int _flashHead, _flashCount;
    private int _flashSuppress;

    /// <summary>Whether a flash is waiting for the renderer.</summary>
    internal bool HasPendingFlashes => _flashCount > 0;

    /// <summary>Takes the oldest queued flash; false when none is waiting.</summary>
    internal bool TryDequeueFlash(out PendingFlash flash)
    {
        if (_flashCount == 0)
        {
            flash = default;
            return false;
        }
        flash = _flashQueue[_flashHead];
        _flashQueue[_flashHead] = default;
        _flashHead = (_flashHead + 1) % FlashQueueCapacity;
        _flashCount--;
        return true;
    }

    /// <summary>Drops every queued flash (the renderer is not showing flashes, so they would only pile up).</summary>
    internal void ClearPendingFlashes()
    {
        Array.Clear(_flashQueue);
        _flashHead = _flashCount = 0;
    }

    /// <summary>
    /// Queues a flash for each flashing column the change of <paramref name="propertyName"/> (null or empty: every
    /// property) affects, when the cell shows <paramref name="item"/> and its value differs now. Runs before the item's
    /// cached display text is invalidated: that cache holds the value the cell showed.
    /// </summary>
    private void RecordValueFlash(object item, string? propertyName)
    {
        if (_flashSuppress > 0) return;
        var columns = _columns;
        for (int c = 0; c < columns.Count; c++)
        {
            var column = columns[c];
            if (column.ValueFlash == KumikoValueFlashMode.None || !column.IsVisible) continue;
            if (!string.IsNullOrEmpty(propertyName) && !column.ValueDependsOn(propertyName)) continue;

            var cache = column.TextCache;
            if (cache == null || !ReferenceEquals(cache.Owner, this)) continue;
            if (!TryGetCachedValue(cache, item, out var before)) continue; // not on screen

            object? after;
            try { after = ReadColumnValue(item, column); }
            catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException)) { continue; }
            if (Equals(before, after)) continue;

            int direction = 0;
            if (column.ValueFlash == KumikoValueFlashMode.UpDown && before != null && after != null &&
                KumikoComparer.TryGetNumber(before, out var was) && KumikoComparer.TryGetNumber(after, out var now))
                direction = now.CompareTo(was);

            if (_flashCount == FlashQueueCapacity)
            {
                _flashQueue[_flashHead] = default; // the oldest goes
                _flashHead = (_flashHead + 1) % FlashQueueCapacity;
                _flashCount--;
            }
            _flashQueue[(_flashHead + _flashCount++) % FlashQueueCapacity] = new PendingFlash(item, column, Math.Sign(direction));
        }
    }

    private bool TryGetCachedValue(CellTextCache cache, object item, out object? value)
    {
        var entries = cache.Entries;
        for (int i = 0; i < entries.Length; i++)
        {
            ref var e = ref entries[i];
            // Drawn by the last frame. The stamp is not checked: an earlier change of the same item before the next frame
            // marked the entry stale, but its value is still the one the cell shows, so a second change flashes too.
            if (e.Seen != _textFrame || !ReferenceEquals(e.Item, item)) continue;
            value = e.Value;
            return true;
        }
        value = null;
        return false;
    }
}
