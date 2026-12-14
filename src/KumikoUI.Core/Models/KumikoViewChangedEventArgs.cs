namespace KumikoUI.Core.Models;

/// <summary>
/// Describes one change to the rows a <see cref="KumikoSource"/> shows, and maps visible rows from before
/// the change to after it.
/// </summary>
public sealed class KumikoViewChangedEventArgs : EventArgs
{
    private readonly object?[]? _oldRowKeys;
    private readonly object?[] _newRowKeys;
    private Dictionary<object, int>? _newRowByKey;
    private Func<object, int>? _rowOf;  // a virtual source (#360), which has no keys of the rows it did not load

    private KumikoViewChangedEventArgs(KumikoViewChangeKind kind, int viewIndex, int count,
        int oldRowCount, object?[]? oldRowKeys, object?[] newRowKeys)
    {
        Kind = kind;
        ViewIndex = viewIndex;
        Count = count;
        OldRowCount = oldRowCount;
        NewRowCount = newRowKeys.Length;
        _oldRowKeys = oldRowKeys;
        _newRowKeys = newRowKeys;
    }

    internal static KumikoViewChangedEventArgs Redraw(object?[] rowKeys) =>
        new(KumikoViewChangeKind.Redraw, -1, 0, rowKeys.Length, null, rowKeys);

    internal static KumikoViewChangedEventArgs Rebuild(object?[] oldRowKeys, object?[] newRowKeys) =>
        new(KumikoViewChangeKind.Rebuild, -1, 0, oldRowKeys.Length, oldRowKeys, newRowKeys);

    /// <summary>A rebuild whose row-key index was built already (by a background view build, #254).</summary>
    internal static KumikoViewChangedEventArgs Rebuild(object?[] oldRowKeys, object?[] newRowKeys,
        Dictionary<object, int>? newRowByKey) =>
        new(KumikoViewChangeKind.Rebuild, -1, 0, oldRowKeys.Length, oldRowKeys, newRowKeys) { _newRowByKey = newRowByKey };

    /// <summary>
    /// A rebuild before or after which the rows are a virtual source's (#360). <paramref name="oldVirtualRows"/> is the old
    /// row count when they were before (-1: <paramref name="args"/> has their keys); <paramref name="rowsKept"/> says whether
    /// a row is still the same row at the same position; <paramref name="rowOf"/> finds an item in the new rows.
    /// </summary>
    internal static KumikoViewChangedEventArgs VirtualRebuild(KumikoViewChangedEventArgs args, int oldVirtualRows,
        int newRows, bool rowsKept, Func<object, int> rowOf) =>
        new(KumikoViewChangeKind.Rebuild, -1, 0, 0, args._oldRowKeys ?? Array.Empty<object?>(), args._newRowKeys)
        {
            OldRowCount = oldVirtualRows >= 0 ? oldVirtualRows : args.OldRowCount,
            NewRowCount = newRows,
            KeepsPositions = oldVirtualRows >= 0 && rowsKept,
            _rowOf = rowOf,
        };

    /// <summary>A redraw of a virtual source's <paramref name="rows"/> rows.</summary>
    internal static KumikoViewChangedEventArgs VirtualRedraw(int rows, Func<object, int> rowOf) =>
        new(KumikoViewChangeKind.Redraw, -1, 0, 0, null, Array.Empty<object?>())
        {
            OldRowCount = rows,
            NewRowCount = rows,
            _rowOf = rowOf,
        };

    internal static KumikoViewChangedEventArgs Insert(int viewIndex, int count, object?[] newRowKeys) =>
        new(KumikoViewChangeKind.Insert, viewIndex, count, newRowKeys.Length - count, null, newRowKeys);

    internal static KumikoViewChangedEventArgs Remove(int viewIndex, int count, object?[] newRowKeys) =>
        new(KumikoViewChangeKind.Remove, viewIndex, count, newRowKeys.Length + count, null, newRowKeys);

    /// <summary>What changed.</summary>
    public KumikoViewChangeKind Kind { get; }

    /// <summary>The first visible row inserted or removed, for <see cref="KumikoViewChangeKind.Insert"/> and
    /// <see cref="KumikoViewChangeKind.Remove"/>; otherwise -1.</summary>
    public int ViewIndex { get; }

    /// <summary>The number of visible rows inserted or removed; otherwise 0.</summary>
    public int Count { get; }

    /// <summary>The number of visible rows before the change.</summary>
    public int OldRowCount { get; private init; }

    /// <summary>The number of visible rows after the change.</summary>
    public int NewRowCount { get; private init; }

    /// <summary>
    /// Whether every row kept its position although there are no keys to tell it by: the row count of a virtual source was
    /// read again (#360).
    /// </summary>
    internal bool KeepsPositions { get; private init; }

    /// <summary>Whether visible rows may have moved, appeared or disappeared (anything but a redraw).</summary>
    public bool IsStructural => Kind != KumikoViewChangeKind.Redraw;

    /// <summary>
    /// Maps a visible row index from before the change to the index of the same row after it, or -1 when the
    /// row is no longer visible (filtered out, collapsed, removed) or <paramref name="oldViewRow"/> was out of
    /// range. Data rows are matched by item; group header and group summary rows by group.
    /// </summary>
    public int MapRow(int oldViewRow)
    {
        if (oldViewRow < 0 || oldViewRow >= OldRowCount) return -1;

        switch (Kind)
        {
            case KumikoViewChangeKind.Redraw:
                return oldViewRow;
            case KumikoViewChangeKind.Insert:
                return oldViewRow < ViewIndex ? oldViewRow : oldViewRow + Count;
            case KumikoViewChangeKind.Remove:
                if (oldViewRow < ViewIndex) return oldViewRow;
                return oldViewRow < ViewIndex + Count ? -1 : oldViewRow - Count;
            default:
                if (KeepsPositions) return oldViewRow < NewRowCount ? oldViewRow : -1;
                return oldViewRow < _oldRowKeys!.Length && _oldRowKeys[oldViewRow] is { } key ? RowOfKey(key) : -1;
        }
    }

    /// <summary>The visible row that shows <paramref name="item"/> after the change, or -1 when it is not visible.</summary>
    public int GetViewRow(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return RowOfKey(item);
    }

    private int RowOfKey(object key) =>
        _rowOf != null ? _rowOf(key) : NewRowByKey().TryGetValue(key, out int row) ? row : -1;

    private Dictionary<object, int> NewRowByKey() => _newRowByKey ??= RowKeys.Index(_newRowKeys);
}
