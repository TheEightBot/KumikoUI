using KumikoUI.Core.Input;

namespace KumikoUI.Core.Models;

// Stacked column headers (#346): the bands, and where they sit over the columns on screen.
public partial class KumikoSource
{
    /// <summary>The most levels bands may nest.</summary>
    internal const int MaxBandLevels = 8;

    private KumikoColumnBand[] _columnBands = [];
    private IReadOnlyList<KumikoColumnBand> _columnBandsView = Array.Empty<KumikoColumnBand>();

    // Null without bands. A new map for every SetColumnBands, so a column notices that its cached node is stale.
    private Dictionary<string, KumikoBandNode>? _bandNodes;

    /// <summary>The header bands, as last passed to <see cref="SetColumnBands"/>; empty without bands.</summary>
    public IReadOnlyList<KumikoColumnBand> ColumnBands => _columnBandsView;

    /// <summary>
    /// The number of band rows above the column headers: the deepest nesting among the bands of the columns, hidden
    /// columns included (so hiding one does not change the height of the header). 0 without bands, and when no column
    /// belongs to one.
    /// </summary>
    public int BandDepth
    {
        get
        {
            if (_bandNodes == null) return 0;
            int depth = 0;
            for (int i = 0; i < _columns.Count; i++)
                depth = Math.Max(depth, BandLevelOf(_columns[i]));
            return depth;
        }
    }

    /// <summary>
    /// Replaces the header bands and repaints. Columns join a band through <see cref="KumikoColumn.BandKey"/>, before or
    /// after this call. When the bands are refused, the previous ones stay.
    /// </summary>
    /// <param name="bands">The bands, in any order; null or empty for none.</param>
    /// <exception cref="ArgumentException">
    /// A band is null or has an empty <see cref="KumikoColumnBand.Key"/>, two bands share a key, a
    /// <see cref="KumikoColumnBand.ParentKey"/> names no band of the set, the parents form a cycle, or the bands nest
    /// more than 8 levels deep.
    /// </exception>
    public void SetColumnBands(IEnumerable<KumikoColumnBand>? bands)
    {
        VerifyAccess();
        var list = bands?.ToArray() ?? [];
        if (list.Length == 0 && _columnBands.Length == 0) return;

        var nodes = BuildBandNodes(list);
        _columnBands = list;
        _columnBandsView = Array.AsReadOnly(list);
        _bandNodes = nodes;
        ColumnsVersion++;
        NotifyRedraw();
    }

    private static Dictionary<string, KumikoBandNode>? BuildBandNodes(KumikoColumnBand[] bands)
    {
        if (bands.Length == 0) return null;

        var byKey = new Dictionary<string, KumikoColumnBand>(bands.Length, StringComparer.Ordinal);
        foreach (var band in bands)
        {
            if (band == null || string.IsNullOrEmpty(band.Key))
                throw new ArgumentException("Every column band needs a Key.", nameof(bands));
            if (!byKey.TryAdd(band.Key, band))
                throw new ArgumentException($"Two column bands have the Key '{band.Key}'.", nameof(bands));
        }

        var nodes = new Dictionary<string, KumikoBandNode>(bands.Length, StringComparer.Ordinal);
        foreach (var band in bands)
        {
            // The band and its ancestors, innermost first. A chain longer than the set has come around to itself.
            var chain = new List<KumikoColumnBand> { band };
            while (chain[^1].ParentKey is { } parentKey)
            {
                if (!byKey.TryGetValue(parentKey, out var parent))
                    throw new ArgumentException(
                        $"The ParentKey '{parentKey}' of column band '{chain[^1].Key}' names no band.", nameof(bands));
                if (chain.Contains(parent))
                    throw new ArgumentException($"Column band '{parent.Key}' is its own ancestor.", nameof(bands));
                chain.Add(parent);
            }
            if (chain.Count > MaxBandLevels)
                throw new ArgumentException(
                    $"Column band '{band.Key}' is nested {chain.Count} levels deep; at most {MaxBandLevels} are supported.",
                    nameof(bands));

            KumikoBandNode? node = null;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                if (!nodes.TryGetValue(chain[i].Key, out var existing))
                    nodes.Add(chain[i].Key, existing = new KumikoBandNode(chain[i], node));
                node = existing;
            }
        }
        return nodes;
    }

    // ── Lookups by the header (allocation-free) ──────────────────

    /// <summary>The columns on screen, in on-screen order, without copying; do not change or keep it.</summary>
    internal KumikoColumn[] DisplayColumnArray
    {
        get
        {
            EnsureDisplayColumns();
            return _displayColumns;
        }
    }

    /// <summary>The bands above <paramref name="column"/>, or null when it belongs to none.</summary>
    internal KumikoBandNode? BandNodeOf(KumikoColumn column)
    {
        if (_bandNodes == null || column.BandKey is not { } key) return null;
        if (!ReferenceEquals(column.BandOwner, _bandNodes))
        {
            column.BandNode = _bandNodes.GetValueOrDefault(key);
            column.BandOwner = _bandNodes;
        }
        return column.BandNode;
    }

    /// <summary>The number of bands above <paramref name="column"/>: the band row its header cell starts at.</summary>
    internal int BandLevelOf(KumikoColumn column) => BandNodeOf(column)?.Path.Length ?? 0;

    /// <summary>The band above <paramref name="column"/> in band row <paramref name="level"/> (0 outermost), or null.</summary>
    internal KumikoColumnBand? BandAt(KumikoColumn column, int level) =>
        BandNodeOf(column) is { } node && level < node.Path.Length ? node.Path[level] : null;

    /// <summary>
    /// The band cell over <see cref="DisplayColumns"/>[<paramref name="display"/>] in band row <paramref name="level"/>:
    /// the first and last position of the columns next to each other, in the same pane, that share its band there. Just
    /// the column itself when it has no band in that row.
    /// </summary>
    internal (int First, int Last) BandCell(int display, int level)
    {
        var columns = DisplayColumnArray;
        var band = BandAt(columns[display], level);
        if (band == null) return (display, display);

        var pane = columns[display].Pane;
        int first = display, last = display;
        while (first > 0 && columns[first - 1].Pane == pane && BandAt(columns[first - 1], level) == band) first--;
        while (last < columns.Length - 1 && columns[last + 1].Pane == pane && BandAt(columns[last + 1], level) == band) last++;
        return (first, last);
    }

    // ── Moving a block of columns ────────────────────────────────

    /// <summary>
    /// Moves <paramref name="count"/> neighboring columns of <see cref="Columns"/> as a block, so that the first one ends
    /// up at <paramref name="toIndex"/> (remove all, then insert), then raises <see cref="ColumnOrderChanged"/> once,
    /// <see cref="ColumnsChanged"/> once and repaints. Out-of-range arguments and a move to the same index do nothing.
    /// Used for a header band dragged with its columns (<see cref="KumikoColumnReorderedEventArgs.Band"/>).
    /// </summary>
    /// <param name="fromIndex">The index of the first column to move.</param>
    /// <param name="count">The number of columns to move.</param>
    /// <param name="toIndex">The index of the first of them after the move.</param>
    public void MoveColumns(int fromIndex, int count, int toIndex)
    {
        VerifyAccess();
        if (count <= 0 || fromIndex < 0 || fromIndex > _columns.Count - count) return;
        if (toIndex < 0 || toIndex > _columns.Count - count || toIndex == fromIndex) return;
        if (count == 1)
            ReorderColumn(fromIndex, toIndex);
        else
            MoveBlock(_columns.GetRange(fromIndex, count), toIndex);
    }

    /// <summary>Applies a header drag: one column, or the columns of a band (next to each other or not).</summary>
    internal void ApplyColumnReorder(KumikoColumnReorderedEventArgs move)
    {
        VerifyAccess();
        if (move.Block is { Length: > 1 } block)
            MoveBlock(block, move.NewIndex);
        else
            ReorderColumn(move.OldIndex, move.NewIndex);
    }

    private void MoveBlock(IReadOnlyList<KumikoColumn> block, int toIndex)
    {
        _columns.RemoveAll(c => block.Contains(c));
        _columns.InsertRange(Math.Clamp(toIndex, 0, _columns.Count), block);
        ColumnOrderChanged?.Invoke(this, EventArgs.Empty);
        RaiseColumnsChanged(ResetColumnsArgs); // several columns moved
        NotifyRedraw();
    }
}
