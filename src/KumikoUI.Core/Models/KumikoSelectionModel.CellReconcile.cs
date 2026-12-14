namespace KumikoUI.Core.Models;

// How the cell selection follows the view and the columns (#336), and how its changes are raised. A bounded axis of a
// range follows the items (or columns) it was made of; a whole axis covers whatever rows (or columns) there are.
public sealed partial class KumikoSelectionModel
{
    /// <summary>The selection resolved against the view and the columns as they are now.</summary>
    private CellSelectionState CellState
    {
        get
        {
            FollowColumns();
            return _cellState ??= ResolveState(_ranges);
        }
    }

    private CellSelectionState ResolveState(KumikoCellRange[] ranges)
    {
        var view = CurrentCellView(needsRows: ranges.Length > 0);
        int rows = view.RowCount, columns = view.Columns.Count;

        // Mostly nothing has to be resolved, and the array can be shared
        if (Array.TrueForAll(ranges, r => !r.SpansAllRows && !r.SpansAllColumns && r.BottomRow < rows && r.LastDisplayColumn < columns))
            return new CellSelectionState(ranges, view);
        return new CellSelectionState(
            ranges.Select(range => Resolve(range, rows, columns)).Where(r => r != null).Select(r => r!.Value).ToArray(), view);
    }

    /// <summary>
    /// The rows and columns ranges refer to. Which rows can be selected is only worked out when
    /// <paramref name="needsRows"/>, and once per view.
    /// </summary>
    private CellSelectionView CurrentCellView(bool needsRows)
    {
        var keys = Source.NotifiedRowKeys ?? Array.Empty<object?>();
        var columns = Source.DisplayColumns;
        if (_cellView is { } view && ReferenceEquals(view.RowKeys, keys) && ReferenceEquals(view.Columns, columns) &&
            (view.KnowsRows || !needsRows))
            return view;

        // The columns changed but the rows did not: what is known about them still holds
        var known = _cellView is { KnowsRows: true } last && ReferenceEquals(last.RowKeys, keys) ? last : null;
        if (known == null && Source.IsVirtualActive) return _cellView = new CellSelectionView(keys, this, columns); // #360
        return _cellView = known != null ? new CellSelectionView(known, columns)
            : new CellSelectionView(keys, needsRows ? CountSelectableRows(keys) : null, columns, needsRows, _canSelectItem != null);
    }

    /// <summary>The selectable rows before each row, or null when every row is selectable.</summary>
    private int[]? CountSelectableRows(object?[] keys)
    {
        if (_canSelectItem == null && Source.RowCount == keys.Length && Source.DataRowCount == keys.Length) return null;
        var before = new int[keys.Length + 1];
        for (int row = 0; row < keys.Length; row++)
            before[row + 1] = before[row] + (keys[row] is { } key and not GroupRowKey && IsSelectable(key) ? 1 : 0);
        return before;
    }

    // ── Following ──

    private void FollowCells(KumikoViewChangedEventArgs e)
    {
        FollowColumns();
        if (Source.IsVirtualActive) _cellState = null; // counted again: other rows may be loaded now (#360)
        if (!e.IsStructural) return;
        _cellState = null;
        if (_ranges.Length > 0) _ranges = FollowRows(_ranges, e);
        if (_proposedRanges is { Length: > 0 } proposed) _proposedRanges = FollowRows(proposed, e);
    }

    private KumikoCellRange[] FollowRows(KumikoCellRange[] ranges, KumikoViewChangedEventArgs e)
    {
        if (Array.TrueForAll(ranges, range => range.SpansAllRows)) return ranges;
        if (Source.IsVirtualActive) // the rows have no keys: the ranges stay where they are, or go with the old rows
        {
            return e.KeepsPositions ? Clip(ranges) : Array.FindAll(ranges, range => range.SpansAllRows);
        }
        return e.Kind == KumikoViewChangeKind.Rebuild ? FollowRebuild(ranges, e) : FollowInsertOrRemove(ranges, e);
    }

    private KumikoCellRange[] FollowInsertOrRemove(KumikoCellRange[] ranges, KumikoViewChangedEventArgs e)
    {
        var next = new List<KumikoCellRange>(ranges.Length + 1);
        foreach (var range in ranges)
        {
            if (range.SpansAllRows || range.BottomRow < e.ViewIndex)
            {
                next.Add(range);
                continue;
            }

            if (e.Kind == KumikoViewChangeKind.Insert)
            {
                if (range.TopRow >= e.ViewIndex)
                {
                    next.Add(WithRows(range, range.TopRow + e.Count, range.BottomRow + e.Count));
                    continue;
                }

                // New rows inside a range are not selected: it splits. The part with the anchor stays the active one.
                var above = WithRows(range, range.TopRow, e.ViewIndex - 1);
                var below = WithRows(range, e.ViewIndex + e.Count, range.BottomRow + e.Count);
                bool anchorAbove = _anchorRow >= 0 && _anchorRow < e.ViewIndex;
                next.Add(anchorAbove ? below : above);
                next.Add(anchorAbove ? above : below);
                continue;
            }

            int end = e.ViewIndex + e.Count;
            int top = range.TopRow < e.ViewIndex ? range.TopRow : Math.Max(range.TopRow, end) - e.Count;
            int bottom = range.BottomRow < end ? e.ViewIndex - 1 : range.BottomRow - e.Count;
            if (top <= bottom) next.Add(WithRows(range, top, bottom));
        }
        return next.ToArray();
    }

    /// <summary>
    /// The rows were sorted, filtered or grouped: each range becomes the runs its items now form. Ranges over the same
    /// columns are put together, so sorting back and forth does not leave ever more pieces.
    /// </summary>
    private KumikoCellRange[] FollowRebuild(KumikoCellRange[] ranges, KumikoViewChangedEventArgs e)
    {
        var keys = Source.NotifiedRowKeys!;
        var gathered = new Dictionary<(bool, int, int), (List<int> Rows, int Last)>();
        for (int i = 0; i < ranges.Length; i++)
        {
            var range = ranges[i];
            if (range.SpansAllRows) continue;
            var rows = gathered.TryGetValue(ColumnsKey(range), out var alike) ? alike.Rows : new List<int>(Math.Min(range.RowCount, e.OldRowCount));
            for (int old = range.TopRow; old <= Math.Min(range.BottomRow, e.OldRowCount - 1); old++)
            {
                int row = e.MapRow(old);
                if (row >= 0 && keys[row] is not GroupRowKey) rows.Add(row);
            }
            gathered[ColumnsKey(range)] = (rows, i);
        }

        // The last range of the same columns decides the place in the order, so the active one stays last
        var next = new List<KumikoCellRange>();
        for (int i = 0; i < ranges.Length; i++)
        {
            if (ranges[i].SpansAllRows) next.Add(ranges[i]);
            else if (gathered[ColumnsKey(ranges[i])] is var (rows, last) && last == i) AddRuns(next, ranges[i], rows, keys);
        }
        return next.ToArray();
    }

    private static (bool, int, int) ColumnsKey(KumikoCellRange range) =>
        (range.SpansAllColumns, range.FirstDisplayColumn, range.LastDisplayColumn);

    /// <summary>
    /// Adds <paramref name="rows"/> as runs of neighbors; group rows between two rows do not break a run. The run with
    /// the anchor comes last, so it stays the active range when these are the active range's rows.
    /// </summary>
    private void AddRuns(List<KumikoCellRange> target, KumikoCellRange like, List<int> rows, object?[] keys)
    {
        if (rows.Count == 0) return;
        rows.Sort();
        int runs = 1;
        for (int i = 1; i < rows.Count; i++)
        {
            if (!IsNeighbor(rows[i - 1], rows[i], keys)) runs++;
        }
        target.Capacity = Math.Max(target.Capacity, target.Count + runs);

        int anchorRun = -1, top = rows[0];
        for (int i = 1; i <= rows.Count; i++)
        {
            if (i < rows.Count && IsNeighbor(rows[i - 1], rows[i], keys)) continue;
            if (_anchorRow >= top && _anchorRow <= rows[i - 1]) anchorRun = target.Count;
            target.Add(WithRows(like, top, rows[i - 1]));
            if (i < rows.Count) top = rows[i];
        }
        if (anchorRun >= 0) (target[anchorRun], target[^1]) = (target[^1], target[anchorRun]);
    }

    private static bool IsNeighbor(int row, int next, object?[] keys)
    {
        for (int between = row + 1; between < next; between++)
        {
            if (keys[between] is not GroupRowKey) return false;
        }
        return true;
    }

    private static KumikoCellRange WithRows(KumikoCellRange range, int top, int bottom) =>
        new(top, bottom, range.FirstDisplayColumn, range.LastDisplayColumn, false, range.SpansAllColumns);

    /// <summary>
    /// Puts the ranges on the display columns as they are now. A column property can change without any notification, so
    /// every read and every frame checks; while the order is the same that is one comparison.
    /// </summary>
    private void FollowColumns()
    {
        var columns = Source.DisplayColumns;
        if (ReferenceEquals(columns, _rangeColumns)) return;
        var old = _rangeColumns;
        _rangeColumns = columns;
        _cellState = null;

        var moved = new int[old.Count]; // the new position of each old one, -1 when it is hidden or gone
        for (int i = 0; i < moved.Length; i++) moved[i] = Source.GetDisplayIndex(old[i]);
        if (_ranges.Length > 0) _ranges = MoveColumns(_ranges, moved);
        if (_proposedRanges is { Length: > 0 } proposed) _proposedRanges = MoveColumns(proposed, moved);
        if (_anchorColumn != null && Source.GetDisplayIndex(_anchorColumn) < 0)
            (_anchorColumn, _anchorKey, _anchorRow) = (null, _currentKey, _currentCell.Row); // collapses to the current cell
    }

    private static KumikoCellRange[] MoveColumns(KumikoCellRange[] ranges, int[] moved)
    {
        if (Array.TrueForAll(ranges, range => range.SpansAllColumns)) return ranges;

        var next = new List<KumikoCellRange>(ranges.Length);
        var columns = new SortedSet<int>();
        for (int i = 0; i < ranges.Length; i++)
        {
            var range = ranges[i];
            if (range.SpansAllColumns)
            {
                next.Add(range);
                continue;
            }

            // Ranges over the same rows that follow each other are the pieces of one: they join again
            for (int c = range.FirstDisplayColumn; c <= Math.Min(range.LastDisplayColumn, moved.Length - 1); c++)
            {
                if (moved[c] >= 0) columns.Add(moved[c]);
            }
            if (i + 1 < ranges.Length && !ranges[i + 1].SpansAllColumns && ranges[i + 1].SpansAllRows == range.SpansAllRows &&
                ranges[i + 1].TopRow == range.TopRow && ranges[i + 1].BottomRow == range.BottomRow)
                continue;

            int first = -1, previous = -1;
            foreach (int column in columns)
            {
                if (first >= 0 && column != previous + 1)
                {
                    next.Add(new KumikoCellRange(range.TopRow, range.BottomRow, first, previous, range.SpansAllRows, false));
                    first = -1;
                }
                if (first < 0) first = column;
                previous = column;
            }
            if (first >= 0) next.Add(new KumikoCellRange(range.TopRow, range.BottomRow, first, previous, range.SpansAllRows, false));
            columns.Clear();
        }
        return next.ToArray();
    }

    /// <summary>
    /// Follows a change of the columns that raised no notification, and raises <see cref="SelectionChanged"/> for it when
    /// the selected cells changed. The renderer calls it once per frame.
    /// </summary>
    internal void SyncColumnLayout()
    {
        if (SelectsCells && !ReferenceEquals(_reportedState, CellState)) ReportCellChange();
    }

    // ── Changing ──

    /// <summary>
    /// Replace the ranges, after asking <see cref="SelectionChanging"/>, and raise <see cref="SelectionChanged"/> when the
    /// selected cells differ.
    /// </summary>
    /// <param name="reason">What asked for the change; null when it cannot be canceled.</param>
    /// <param name="next">The ranges, on the columns and rows as they are now.</param>
    /// <param name="extend">What the next extension replaces.</param>
    /// <returns><c>false</c> when a handler canceled the change.</returns>
    private bool ChangeRanges(KumikoSelectionChangeReason? reason, KumikoCellRange[] next, ExtendTarget extend)
    {
        if (_raisingChanging && reason != null)
            throw new InvalidOperationException("The selection cannot be changed from a SelectionChanging handler.");

        ReportCellChange(); // a change of the columns nobody was told about is not part of this one
        next = Clip(next);
        var before = CellState;
        var after = ResolveState(next);
        if (reason is { } why && SelectionChanging is { } handler && !IsSameSelection(before, after))
        {
            var delta = new CellRowDelta(before, after, null);
            var args = new KumikoSelectionChangingEventArgs(delta.Added, delta.Removed, why, _unit,
                after.Ranges.Length == 0 ? KumikoCellSelection.Empty : new KumikoCellSelection(after, Source));
            _raisingChanging = true;
            _proposedRanges = next;
            try
            {
                handler(this, args);
                next = _proposedRanges;
            }
            finally
            {
                _raisingChanging = false;
                _proposedRanges = null;
            }
            if (args.Cancel) return false;
            if (!ReferenceEquals(after.View, CurrentCellView(next.Length > 0))) after = ResolveState(next); // the view moved
        }

        _ranges = next;
        _cellState = after;
        _extendTarget = extend;
        ReportCellChange(reason ?? KumikoSelectionChangeReason.ViewChanged);
        return true;
    }

    /// <summary>
    /// Cuts bounded ranges at the last row and column, so that rows or columns that appear there later are not selected.
    /// </summary>
    private KumikoCellRange[] Clip(KumikoCellRange[] ranges)
    {
        int rows = Source.RowCount, columns = Source.DisplayColumns.Count;
        if (Array.TrueForAll(ranges, r => (r.SpansAllRows || r.BottomRow < rows) && (r.SpansAllColumns || r.LastDisplayColumn < columns)))
            return ranges;
        return ranges.Select(range => range is { SpansAllRows: true, SpansAllColumns: true } ? range : Resolve(range, rows, columns))
            .Where(range => range != null).Select(range => range!.Value).ToArray();
    }

    /// <summary>Raises <see cref="SelectionChanged"/> when the cells differ from what was last reported.</summary>
    /// <param name="reason">What changed them.</param>
    /// <param name="e">The view change that moved them, if one did.</param>
    private void ReportCellChange(KumikoSelectionChangeReason reason = KumikoSelectionChangeReason.ViewChanged,
        KumikoViewChangedEventArgs? e = null)
    {
        var after = CellState;
        var before = _reportedState;
        if (ReferenceEquals(before, after)) return;
        _reportedState = after;
        if (before == null ? after.Ranges.Length == 0 : IsSameSelection(before, after)) return;

        before ??= new CellSelectionState(Array.Empty<KumikoCellRange>(), after.View);
        if (SelectionChanged is not { } handler) return;
        var delta = new CellRowDelta(before, after, e);
        handler(this, new KumikoSelectionChangedEventArgs(delta.Added, delta.Removed,
            new LazyList<int>(() => after.FullRowIndices().ToArray()), _currentCell, reason, _unit, CellSelection));
    }

    /// <summary>
    /// Whether two states select the same cells, as far as that can be told without looking at each: the same ranges,
    /// unless a whole axis took in other rows or columns.
    /// </summary>
    private static bool IsSameSelection(CellSelectionState a, CellSelectionState b)
    {
        if (!a.Ranges.AsSpan().SequenceEqual(b.Ranges)) return false;
        if (a.Ranges.Length == 0 || ReferenceEquals(a.View, b.View)) return true;
        if (!ReferenceEquals(a.View.RowKeys, b.View.RowKeys) && Array.Exists(a.Ranges, range => range.SpansAllRows)) return false;
        if (!ReferenceEquals(a.View.Columns, b.View.Columns) && a.CellCount != b.CellCount) return false;
        return !ReferenceEquals(a.View.RowKeys, b.View.RowKeys) || a.View.HasSameSelectableRows(b.View);
    }

    // ── Whole rows ──

    private int CurrentOrFirstColumn =>
        Source.ToDisplayIndex(_currentCell.Column) >= 0 ? _currentCell.Column : Source.ToColumnIndex(0);

    /// <summary>Whether <paramref name="rows"/> are exactly the fully selected rows.</summary>
    private bool IsSelectedRowSet(List<int> rows)
    {
        var state = CellState;
        if (rows.Count < state.FullRowCount) return false;
        return rows.TrueForAll(state.IsFullRow) && (rows.Count == state.FullRowCount || rows.Distinct().Count() == state.FullRowCount);
    }

    /// <summary>Selects all the cells of <paramref name="rows"/>, neighbors as one range.</summary>
    private bool SelectWholeRows(IReadOnlyList<int> rows, bool add, KumikoSelectionChangeReason reason)
    {
        var next = new List<KumikoCellRange>();
        if (add) next.AddRange(CurrentRanges);
        int top = -1, bottom = -1;
        foreach (int row in rows.Distinct().Order())
        {
            if (top >= 0 && row != bottom + 1)
            {
                next.Add(KumikoCellRange.EntireRows(top, bottom));
                top = -1;
            }
            if (top < 0) top = row;
            bottom = row;
        }
        if (top >= 0) next.Add(KumikoCellRange.EntireRows(top, bottom));
        return ChangeRanges(reason, next.ToArray(), ExtendTarget.ActiveRange);
    }

    /// <summary>The fully selected rows, read from the model on every access.</summary>
    private sealed class CellRowSet(KumikoSelectionModel model) : LiveSet<int>
    {
        public override int Count => model.CellState.FullRowCount;
        public override bool Contains(int item) => model.CellState.IsFullRow(item);
        public override IEnumerator<int> GetEnumerator() => model.CellState.FullRowIndices().GetEnumerator();
        protected override HashSet<int> ToHashSet() => new(this);
    }

    /// <summary>The items of the fully selected rows, read from the model on every access.</summary>
    private sealed class CellRowItemSet(KumikoSelectionModel model) : LiveSet<object>
    {
        public override int Count => model.CellState.FullRowCount;
        public override bool Contains(object item) => model.IsSelected(item);
        protected override HashSet<object> ToHashSet() => new(this, ReferenceEqualityComparer.Instance);

        public override IEnumerator<object> GetEnumerator()
        {
            var state = model.CellState;
            return state.FullRowIndices().Select(state.View.ItemAt).GetEnumerator();
        }
    }
}
