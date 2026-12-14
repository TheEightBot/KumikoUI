#pragma warning disable KUMIKOEXP002 // the tree grid's own saved state

namespace KumikoUI.Core.Models;

// The expansion of a tree in a saved layout (#468).
public partial class KumikoSource
{
    /// <summary>Raised when the user or the app expanded or collapsed one node or all of them.</summary>
    internal event EventHandler? TreeExpansionChanged;

    /// <summary>The expansion the user chose, not the one a filter shows instead, in the order of the nodes.</summary>
    internal KumikoNodeExpansionLayoutState CaptureTreeExpansion(Func<object, string?> selector)
    {
        EnsureView();
        var (expandedByDefault, toggled) = _tree!.OwnExpansion;
        var state = new KumikoNodeExpansionLayoutState { IsExpandedByDefault = expandedByDefault };
        if (toggled.Count == 0) return state;
        for (int i = 0; i < _sourceItems.Count; i++)
        {
            if (_sourceItems[i] is { } item && toggled.Contains(_tree.Binding.GetKey(item)) && selector(item) is { } key)
                state.Keys.Add(key);
        }
        return state;
    }

    /// <summary>
    /// Replace the expansion with a saved one, in one rebuild and without node events, as restoring groups does. Keys
    /// are looked up among the items that are there now.
    /// </summary>
    internal void RestoreTreeExpansion(KumikoNodeExpansionLayoutState saved, Func<object, string?> selector)
    {
        VerifyAccess();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? key in saved.Keys ?? [])
            if (key != null) keys.Add(key);
        if (keys.Count > 0) EnsureView(); // the items are the nodes of the view

        var toggled = new HashSet<object>(_tree!.Binding.KeyComparer);
        for (int i = 0; keys.Count > 0 && i < _sourceItems.Count; i++)
        {
            if (_sourceItems[i] is { } item && selector(item) is { } key && keys.Contains(key))
                toggled.Add(_tree.Binding.GetKey(item));
        }
        _tree.RestoreExpansion(saved.IsExpandedByDefault, toggled);
        RequestRebuild();
    }
}
