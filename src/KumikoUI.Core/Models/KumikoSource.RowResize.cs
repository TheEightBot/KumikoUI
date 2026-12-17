using System.Collections;
using KumikoUI.Core.Layout;

namespace KumikoUI.Core.Models;

// Row resizing (#403): the heights the user, or the app, gave to single rows. They win over the resolver and the row
// height mode. The row layout clamps them and lays the rows out.
public partial class KumikoSource
{
    private Dictionary<object, float>? _rowHeightOverrides; // null until a row is resized

    /// <summary>
    /// Gives the row of <paramref name="item"/> a height of its own, as dragging its bottom edge does
    /// (<see cref="KumikoStyle.AllowRowResize"/>). It wins over <see cref="KumikoStyle.RowHeightResolver"/> and
    /// <see cref="KumikoStyle.RowHeightMode"/>, within <see cref="KumikoStyle.MinRowHeight"/> and
    /// <see cref="KumikoStyle.MaxRowHeight"/>, and never below the height of a line of text. It is kept by item, through
    /// sorting, filtering and grouping, until the item leaves the source.
    /// </summary>
    /// <param name="item">The row's item. Nothing happens to one that is not in the source until it is.</param>
    /// <param name="height">The height of the row's cells in pixels, which the grid's text scaling multiplies as it does the
    /// style's row height; <c>null</c> gives the row its usual height again.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="height"/> is not a finite number above 0.</exception>
    public void SetRowHeight(object item, float? height)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (height is { } value && (!float.IsFinite(value) || value <= 0f))
            throw new ArgumentOutOfRangeException(nameof(height), height, "The height must be a finite number above 0, or null.");
        VerifyAccess();

        if (height is { } set)
        {
            _rowHeightOverrides ??= new Dictionary<object, float>(RowKeyComparer.Instance);
            if (_rowHeightOverrides.TryGetValue(item, out float old) && !Input.InertialScroller.Differs(old, set)) return;
            _rowHeightOverrides[item] = set;
        }
        else
        {
            if (_rowHeightOverrides?.Remove(item) != true) return;
            _rowLayout?.ForgetItem(item); // the height measured last was the one it was given
        }
        _rowLayout?.OnItemHeightChanged(item, IndexOfItem(item));
        NotifyRedraw();
    }

    /// <summary>The height set for the row of <paramref name="item"/> (<see cref="SetRowHeight"/>), as it was set; <c>null</c> when it has none.</summary>
    /// <param name="item">The row's item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public float? GetRowHeightOverride(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return TryGetRowHeightOverride(item, out float height) ? height : null;
    }

    /// <summary>Gives every row its usual height again (<see cref="SetRowHeight"/>).</summary>
    public void ClearRowHeightOverrides()
    {
        VerifyAccess();
        if (!HasRowHeightOverrides) return;
        if (_rowLayout is { } layout)
            foreach (object item in _rowHeightOverrides!.Keys) layout.ForgetItem(item);
        _rowHeightOverrides!.Clear();
        _rowLayout?.OnHeightsReset();
        NotifyRedraw();
    }

    /// <summary>Whether any item has a height of its own.</summary>
    internal bool HasRowHeightOverrides => _rowHeightOverrides is { Count: > 0 };

    /// <summary>The height set for <paramref name="item"/>. A hash lookup; allocates nothing.</summary>
    internal bool TryGetRowHeightOverride(object item, out float height)
    {
        height = 0f;
        return _rowHeightOverrides is { Count: > 0 } overrides && overrides.TryGetValue(item, out height);
    }

    // ── What is kept per item, when items leave the source ───────

    /// <summary>Forgets the open details (#341) and the height (#403) of items that left the source.</summary>
    private void ForgetRowStateOf(IList? items)
    {
        _rowDetails?.Forget(items);
        if (items == null || !HasRowHeightOverrides) return;
        for (int i = 0; i < items.Count; i++)
            if (items[i] is { } item) _rowHeightOverrides!.Remove(item);
    }

    /// <summary><see cref="ForgetRowStateOf"/> for every item that the source does not hold any more.</summary>
    private void ForgetRowStateOfMissingItems()
    {
        _rowDetails?.ForgetMissing(_sourceItems);
        if (!HasRowHeightOverrides) return;
        var kept = new Dictionary<object, float>(RowKeyComparer.Instance);
        for (int i = 0; i < _sourceItems.Count; i++)
            if (_sourceItems[i] is { } item && _rowHeightOverrides!.TryGetValue(item, out float height)) kept[item] = height;
        _rowHeightOverrides = kept;
    }

    private void ForgetAllRowState()
    {
        _rowDetails?.ForgetAll();
        _rowHeightOverrides = null;
    }
}
