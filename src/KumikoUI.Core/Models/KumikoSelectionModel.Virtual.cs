namespace KumikoUI.Core.Models;

// The selection over a virtual source (#360): a row keeps its position while the query stays the same, but its item changes
// when the row is dropped and loaded again, and a row that is not loaded has none.
public sealed partial class KumikoSelectionModel
{
    /// <summary>The row of <paramref name="key"/> after the change: by position when only the row count was read again.</summary>
    private static int ViewRowOf(KumikoViewChangedEventArgs e, object key, int oldRow) =>
        e.KeepsPositions ? e.MapRow(oldRow) : e.GetViewRow(key);

    /// <summary>Give the current cell, the anchor and the selected rows the items their rows show now.</summary>
    private void FollowVirtualRows(KumikoViewChangedEventArgs e)
    {
        if (e.IsStructural && !e.KeepsPositions) return; // other rows: they are looked up, and gone if not found
        if (_currentKey != null) _currentKey = LoadedKey(_currentCell.Row) ?? _currentKey;
        if (_anchorKey != null) _anchorKey = LoadedKey(_anchorRow) ?? _anchorKey;

        List<(object Old, object New, int Row)>? replaced = null;
        foreach (var (item, row) in _rowOfItem)
        {
            if (LoadedKey(row) is { } now && !ReferenceEquals(now, item)) (replaced ??= new()).Add((item, now, row));
        }
        if (replaced == null) return;
        Change(reason: null, () =>
        {
            foreach (var (old, _, _) in replaced) RemoveItem(old);
            foreach (var (_, item, row) in replaced)
            {
                if (!_items.Add(item)) continue;
                _rowOfItem[item] = row;
                _rows.Add(row);
            }
        });
    }

    private object? LoadedKey(int row) =>
        row >= 0 && row < Source.RowCount && Source.IsRowLoaded(row) ? Source.GetItem(row) : null;
}
