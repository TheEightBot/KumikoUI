namespace KumikoUI.Core.Models;

/// <summary>The place of a group among its siblings, for the accessibility tree (#456).</summary>
public sealed partial class KumikoSource
{
    private ViewSnapshot? _groupPositionsView;
    private int _groupPositionsVersion = -1;
    private int[] _groupPositions = [];
    private int[] _groupSetSizes = [];

    /// <summary>
    /// The 1-based position of the group at <paramref name="headerRow"/> among the groups of the same parent, and how many
    /// those are. False when the row is not a group header. Computed for all groups once per view.
    /// </summary>
    internal bool TryGetGroupPosition(int headerRow, out int position, out int setSize)
    {
        EnsureView();
        position = setSize = 0;
        var view = _view;
        if (view.FlatView is null) return false;
        int index = view.GroupHeaderRows.BinarySearch(headerRow);
        if (index < 0) return false;

        int count = view.GroupHeaderRows.Count;
        if (!ReferenceEquals(_groupPositionsView, view) || _groupPositionsVersion != ViewVersion)
        {
            if (_groupPositions.Length < count)
            {
                _groupPositions = new int[count];
                _groupSetSizes = new int[count];
            }
            // A parent comes before its children, so its slot can count them while they are numbered
            Array.Clear(_groupSetSizes, 0, count);
            int roots = 0;
            for (int i = 0; i < count; i++)
            {
                int parent = view.GroupHeaderParents[i];
                _groupPositions[i] = parent < 0 ? ++roots : ++_groupSetSizes[parent];
            }
            _groupRootCount = roots;
            _groupPositionsView = view;
            _groupPositionsVersion = ViewVersion;
        }

        int owner = view.GroupHeaderParents[index];
        position = _groupPositions[index];
        setSize = owner < 0 ? _groupRootCount : _groupSetSizes[owner]; // the parent's slot holds its number of children
        return true;
    }

    private int _groupRootCount;

    /// <summary>The 1-based position of a shown node among the children its parent shows, and how many those are.</summary>
    internal (int Position, int SetSize) GetTreePosition(Hierarchy.KumikoHierarchyNode node)
    {
        var siblings = node.Parent?.Children ?? _tree?.Roots;
        if (siblings is null) return (0, 0);
        int low = 0, high = siblings.Count - 1; // all of them are shown too, in row order
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int row = siblings[middle].RowIndex;
            if (row == node.RowIndex) return (middle + 1, siblings.Count);
            if (row < node.RowIndex) low = middle + 1;
            else high = middle - 1;
        }
        return (0, 0);
    }

    private readonly Dictionary<int, object?> _groupRowKeys = [];
    private ViewSnapshot? _groupRowKeysView;
    private int _groupRowKeysVersion = -1;

    /// <summary>
    /// The row's key like <see cref="GetRowKey"/>, but a group row's key is built once per view instead of once per call, so
    /// describing the same rows again allocates nothing.
    /// </summary>
    internal object? GetCachedRowKey(int visibleRow)
    {
        EnsureView();
        if (visibleRow < 0 || visibleRow >= RowCount) return null;
        if (!IsNonDataRow(visibleRow)) return GetRowKey(visibleRow);
        if (!ReferenceEquals(_groupRowKeysView, _view) || _groupRowKeysVersion != ViewVersion)
        {
            _groupRowKeys.Clear();
            _groupRowKeysView = _view;
            _groupRowKeysVersion = ViewVersion;
        }
        if (!_groupRowKeys.TryGetValue(visibleRow, out object? key))
            _groupRowKeys[visibleRow] = key = GetRowKey(visibleRow);
        return key;
    }
}
