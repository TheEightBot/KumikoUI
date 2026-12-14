namespace KumikoUI.Core.Models;

// The expansion of a tree in a saved layout (#468): in the properties that hold the expansion of groups, which a tree
// does not have. A property of its own would be experimental API on a stable type, and an app's generated JSON
// serializer over KumikoLayoutState names every property.
public partial class KumikoSource
{
    /// <summary>Raised when the user or the app expanded or collapsed one node or all of them.</summary>
    internal event EventHandler? TreeExpansionChanged;

    /// <summary>The expansion the user chose, not the one a filter shows instead, in the order of the nodes.</summary>
    internal (bool ExpandedByDefault, List<KumikoGroupExpansionLayoutState> Nodes) CaptureTreeExpansion(Func<object, string?> selector)
    {
        EnsureView();
        var (expandedByDefault, toggled) = _tree!.OwnExpansion;
        var nodes = new List<KumikoGroupExpansionLayoutState>(toggled.Count);
        for (int i = 0; toggled.Count > 0 && i < _sourceItems.Count; i++)
        {
            if (_sourceItems[i] is not { } item || !toggled.Contains(_tree.Binding.GetKey(item)) || selector(item) is not { } key) continue;
            nodes.Add(new KumikoGroupExpansionLayoutState
            {
                Path = [new KumikoGroupKeyLayoutState { Value = key, ValueKind = KumikoFilterValueKind.Text }],
                IsExpanded = !expandedByDefault,
            });
        }
        return (expandedByDefault, nodes);
    }

    /// <summary>
    /// Replace the expansion with a saved one, in one rebuild and without node events, as restoring groups does. Keys
    /// are looked up among the items that are there now; entries that name a group are left out. A null part stays as
    /// it is.
    /// </summary>
    internal void RestoreTreeExpansion(bool? defaultExpanded, IReadOnlyList<KumikoGroupExpansionLayoutState>? saved, Func<object, string?> selector)
    {
        VerifyAccess();
        var (ownDefault, own) = _tree!.OwnExpansion;
        bool expandedByDefault = defaultExpanded ?? ownDefault;
        if (saved == null)
        {
            // Nodes toggled away from the old default keep their state, which is the new default when it changes.
            var kept = expandedByDefault == ownDefault ? own : [];
            _tree.RestoreExpansion(expandedByDefault, new HashSet<object>(kept, _tree.Binding.KeyComparer));
            RequestRebuild();
            return;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in saved)
        {
            if (entry?.Path is [{ Value: { } key } segment] && string.IsNullOrEmpty(segment.PropertyName) && entry.IsExpanded != expandedByDefault)
                keys.Add(key);
        }
        if (keys.Count > 0) EnsureView(); // the items are the nodes of the view

        var toggled = new HashSet<object>(_tree.Binding.KeyComparer);
        for (int i = 0; keys.Count > 0 && i < _sourceItems.Count; i++)
        {
            if (_sourceItems[i] is { } item && selector(item) is { } key && keys.Contains(key))
                toggled.Add(_tree.Binding.GetKey(item));
        }
        _tree.RestoreExpansion(expandedByDefault, toggled);
        RequestRebuild();
    }
}
