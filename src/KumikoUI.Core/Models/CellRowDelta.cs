namespace KumikoUI.Core.Models;

/// <summary>
/// The rows that became fully selected between two states of the cell selection, and those that no longer are, as items.
/// Worked out when one of the lists is first read: both states are immutable, so the answer does not depend on when.
/// </summary>
internal sealed class CellRowDelta
{
    private readonly CellSelectionState _before;
    private readonly CellSelectionState _after;
    private readonly KumikoViewChangedEventArgs? _change;
    private (object[] Added, object[] Removed)? _lists;

    /// <param name="before">The state before.</param>
    /// <param name="after">The state after.</param>
    /// <param name="change">The view change between them, if there was one.</param>
    public CellRowDelta(CellSelectionState before, CellSelectionState after, KumikoViewChangedEventArgs? change)
    {
        _before = before;
        _after = after;
        _change = change;
        Added = new LazyList<object>(() => Lists.Added);
        Removed = new LazyList<object>(() => Lists.Removed);
    }

    public IReadOnlyList<object> Added { get; }
    public IReadOnlyList<object> Removed { get; }

    private (object[] Added, object[] Removed) Lists => _lists ??= Compute();

    private (object[], object[]) Compute()
    {
        var old = _before.FullRows;
        var now = _after.FullRows;
        if (old.Length == 0 || now.Length == 0)
            return (Items(now, _after.View), Items(old, _before.View));

        bool sameRows = ReferenceEquals(_before.View.RowKeys, _after.View.RowKeys);
        if (sameRows && _before.View.HasSameSelectableRows(_after.View))
            return (Items(Except(now, old), _after.View), Items(Except(old, now), _after.View));

        // Rows were added or removed in one place: the old rows can be moved to their new positions as intervals
        if (!sameRows && _change is { Kind: KumikoViewChangeKind.Insert or KumikoViewChangeKind.Remove } change &&
            change.OldRowCount == _before.View.RowCount && !_before.View.HasRule && !_after.View.HasRule)
        {
            var moved = Move(old, change);
            var gone = change.Kind == KumikoViewChangeKind.Remove
                ? Intersect(old, change.ViewIndex, change.ViewIndex + change.Count - 1) : Array.Empty<RowInterval>();
            return (Items(Except(now, moved), _after.View),
                Items(gone, _before.View).Concat(Items(Except(moved, now), _after.View)).ToArray());
        }

        var oldItems = Items(old, _before.View);
        var newItems = Items(now, _after.View);
        var oldSet = new HashSet<object>(oldItems, ReferenceEqualityComparer.Instance);
        var newSet = new HashSet<object>(newItems, ReferenceEqualityComparer.Instance);
        return (Array.FindAll(newItems, item => !oldSet.Contains(item)), Array.FindAll(oldItems, item => !newSet.Contains(item)));
    }

    private static object[] Items(RowInterval[] rows, CellSelectionView view)
    {
        if (rows.Length == 0) return Array.Empty<object>();
        var items = new object[rows.Sum(interval => view.CountSelectable(interval.Top, interval.Bottom))];
        int n = 0;
        foreach (var interval in rows)
        {
            for (int row = view.NextSelectable(interval.Top, interval.Bottom); row >= 0; row = view.NextSelectable(row + 1, interval.Bottom))
                {
                if (n == items.Length) return items;
                items[n++] = view.ItemAt(row);
            }
        }
        return n == items.Length ? items : items[..n];
    }

    /// <summary>The rows of <paramref name="rows"/> that are not in <paramref name="without"/>; both ascending and disjoint.</summary>
    private static RowInterval[] Except(RowInterval[] rows, RowInterval[] without)
    {
        var result = new List<RowInterval>();
        int w = 0;
        foreach (var interval in rows)
        {
            int top = interval.Top;
            while (w < without.Length && without[w].Bottom < top) w++;
            for (int i = w; i < without.Length && without[i].Top <= interval.Bottom; i++)
            {
                if (without[i].Top > top) result.Add(new RowInterval(top, without[i].Top - 1));
                top = without[i].Bottom + 1;
            }
            if (top <= interval.Bottom) result.Add(new RowInterval(top, interval.Bottom));
        }
        return result.ToArray();
    }

    private static RowInterval[] Intersect(RowInterval[] rows, int top, int bottom) =>
        rows.Where(interval => interval.Top <= bottom && interval.Bottom >= top)
            .Select(interval => new RowInterval(Math.Max(interval.Top, top), Math.Min(interval.Bottom, bottom))).ToArray();

    private static RowInterval[] Move(RowInterval[] rows, KumikoViewChangedEventArgs change)
    {
        var result = new List<RowInterval>(rows.Length + 1);
        int first = change.ViewIndex, count = change.Count;
        if (change.Kind == KumikoViewChangeKind.Insert)
        {
            foreach (var interval in rows)
            {
                if (interval.Top < first) result.Add(new RowInterval(interval.Top, Math.Min(interval.Bottom, first - 1)));
                if (interval.Bottom >= first) result.Add(new RowInterval(Math.Max(interval.Top, first) + count, interval.Bottom + count));
            }
        }
        else
        {
            foreach (var interval in rows)
            {
                if (interval.Top < first) result.Add(new RowInterval(interval.Top, Math.Min(interval.Bottom, first - 1)));
                if (interval.Bottom >= first + count) result.Add(new RowInterval(Math.Max(interval.Top, first + count) - count, interval.Bottom - count));
            }
        }
        return result.ToArray();
    }
}
