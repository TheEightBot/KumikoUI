using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Value flashes (#399): the cells whose value just changed, each fading out over its own duration on this clock. A fixed
// array in start order, so nothing allocates after construction; a repeat change of the same cell restarts its entry.
internal sealed partial class InteractionAnimations
{
    /// <summary>Most flashes running at once; when more start, the oldest ones end early.</summary>
    internal const int FlashCapacity = 256;

    private struct Flash
    {
        public object Item;
        public KumikoColumn Column;
        public float Start;
        public float Duration;
        public int Direction;
    }

    private readonly Flash[] _flashes = new Flash[FlashCapacity];
    private int _flashCount;

    /// <summary>The number of flashes running.</summary>
    public int FlashCount => _flashCount;

    /// <summary>
    /// Starts (or restarts) the flash of the cell of <paramref name="item"/> in <paramref name="column"/>:
    /// <paramref name="direction"/> is 1 for a number that rose, -1 for one that fell and 0 for any other change.
    /// </summary>
    public void StartFlash(object item, KumikoColumn column, int direction, float durationMs)
    {
        if (!(durationMs > 0f)) return;
        for (int i = 0; i < _flashCount; i++)
        {
            if (!ReferenceEquals(_flashes[i].Item, item) || !ReferenceEquals(_flashes[i].Column, column)) continue;
            RemoveFlashAt(i); // restarts at the end, keeping the array in start order
            break;
        }

        if (_flashCount == FlashCapacity) RemoveFlashAt(0);
        _flashes[_flashCount++] = new Flash { Item = item, Column = column, Start = _now, Duration = durationMs, Direction = direction };
    }

    /// <summary>
    /// The flash of a cell: how much of it is left, from just under 1 (it started) to just over 0, and its direction.
    /// False when the cell is not flashing.
    /// </summary>
    public bool TryGetFlash(object item, KumikoColumn column, out float remaining, out int direction)
    {
        for (int i = 0; i < _flashCount; i++)
        {
            ref var f = ref _flashes[i];
            if (!ReferenceEquals(f.Item, item) || !ReferenceEquals(f.Column, column)) continue;
            remaining = 1f - (_now - f.Start) / f.Duration;
            direction = f.Direction;
            return remaining > 0f;
        }
        remaining = 0f;
        direction = 0;
        return false;
    }

    private void EndFinishedFlashes()
    {
        int kept = 0;
        for (int i = 0; i < _flashCount; i++)
        {
            if (_now - _flashes[i].Start >= _flashes[i].Duration) continue;
            if (kept != i) _flashes[kept] = _flashes[i];
            kept++;
        }
        for (int i = kept; i < _flashCount; i++) _flashes[i] = default; // let go of the items
        _flashCount = kept;
    }

    private void RemoveFlashAt(int index)
    {
        Array.Copy(_flashes, index + 1, _flashes, index, _flashCount - index - 1);
        _flashes[--_flashCount] = default;
    }

    private void ClearFlashes()
    {
        Array.Clear(_flashes, 0, _flashCount);
        _flashCount = 0;
    }
}
