using System.Collections;

namespace KumikoUI.Core.Models;

// The group expansion and the item scan a saved layout (KumikoLayoutState) needs from the source.
public partial class KumikoSource
{
    /// <summary>The bound items (every item, whether or not a filter shows it), for scanning; in Marshal mode the view's copy (#410).</summary>
    internal IList SourceItems => ReadItems;

    /// <summary>
    /// The expanded or collapsed state the user chose, as saved paths: every group whose state differs from
    /// <see cref="DefaultGroupExpanded"/>, in a stable order.
    /// </summary>
    internal List<KumikoGroupExpansionLayoutState> CaptureGroupExpansion()
    {
        var entries = new List<(string Sort, KumikoGroupExpansionLayoutState State)>();
        foreach (var (path, expanded) in _groupExpandedState)
        {
            if (expanded == _defaultGroupExpanded) continue;

            var segments = new KumikoGroupKeyLayoutState[path.Depth];
            var sort = new System.Text.StringBuilder();
            int level = path.Depth;
            for (var p = path; p != null; p = p.Parent)
            {
                var (kind, text) = KumikoLayoutValue.Encode(p.Key);
                segments[--level] = new KumikoGroupKeyLayoutState { PropertyName = p.PropertyName, Value = text, ValueKind = kind };
            }
            foreach (var segment in segments)
                sort.Append(segment.PropertyName).Append('\0').Append((int)segment.ValueKind).Append('\0').Append(segment.Value).Append('\u0001');
            entries.Add((sort.ToString(), new KumikoGroupExpansionLayoutState { Path = segments.ToList(), IsExpanded = expanded }));
        }
        entries.Sort((a, b) => string.CompareOrdinal(a.Sort, b.Sort));
        return entries.Select(e => e.State).ToList();
    }

    /// <summary>
    /// Replace the expanded state with <paramref name="saved"/> (when not null) and the default with
    /// <paramref name="defaultExpanded"/> (when it has a value), one rebuild. A saved group is found by scanning the
    /// items for the group key whose text matches, so a key of any type comes back as itself; a path whose property no
    /// longer matches the grouping, or whose key no item has, is left out. Call it after the group descriptions are set.
    /// </summary>
    internal void RestoreGroupExpansion(bool? defaultExpanded, IReadOnlyList<KumikoGroupExpansionLayoutState>? saved)
    {
        VerifyAccess();
        BeginUpdate();
        try
        {
            if (defaultExpanded is { } expandedByDefault)
                _defaultGroupExpanded = expandedByDefault;

            if (saved != null)
            {
                _groupExpandedState.Clear();
                foreach (var (path, expanded) in ResolveGroupPaths(saved))
                    _groupExpandedState[path] = expanded;
            }
            if (_groupDescriptions.Count > 0)
                RequestRebuild();
        }
        finally
        {
            EndUpdate();
        }
    }

    /// <summary>One saved group name while its keys are matched to the items' group keys.</summary>
    private sealed class GroupPathNode
    {
        public readonly List<(KumikoFilterValueKind Kind, string? Text, GroupPathNode Node)> Children = new();
        public Dictionary<object, GroupPathNode?>? Cache;
        public GroupPathNode? NullChild;
        public bool NullChecked;
        public GroupKeyPath? Path;
        public bool? Expanded;
    }

    private List<(GroupKeyPath Path, bool Expanded)> ResolveGroupPaths(IReadOnlyList<KumikoGroupExpansionLayoutState> saved)
    {
        // The saved paths as a tree of (kind, text) keys, ignoring paths that cannot name a group of the current grouping.
        var root = new GroupPathNode();
        int wanted = 0;
        foreach (var entry in saved)
        {
            if (entry?.Path is not { Count: > 0 } path || path.Count > _groupDescriptions.Count) continue;
            var node = root;
            bool valid = true;
            for (int level = 0; level < path.Count && valid; level++)
            {
                var segment = path[level];
                valid = segment != null
                    && string.Equals(segment.PropertyName, _groupDescriptions[level].PropertyName, StringComparison.Ordinal);
                if (!valid) break;

                GroupPathNode? child = null;
                foreach (var existing in node.Children)
                {
                    if (existing.Kind == segment!.ValueKind && string.Equals(existing.Text, segment.Value, StringComparison.Ordinal))
                    {
                        child = existing.Node;
                        break;
                    }
                }
                if (child == null)
                {
                    child = new GroupPathNode();
                    node.Children.Add((segment!.ValueKind, segment.Value, child));
                }
                node = child;
            }
            if (!valid) continue;
            if (node.Expanded == null) wanted++;
            node.Expanded = entry.IsExpanded;
        }
        if (wanted == 0) return new List<(GroupKeyPath, bool)>();

        // One pass over the items, reading only the group keys the saved paths can still match. Each distinct key is
        // matched once (a cache per saved group), so the pass allocates nothing per item.
        int levels = _groupDescriptions.Count;
        var columns = new KumikoColumn?[levels];
        for (int level = 0; level < levels; level++)
        {
            var property = _groupDescriptions[level].PropertyName;
            columns[level] = FindColumnByValueName(property); // also an expression or unbound column by its key (#378)
        }

        var keyComparer = new GroupKeyComparer(_comparer.TextComparer);
        var resolved = new List<(GroupKeyPath Path, bool Expanded)>();
        var items = ReadItems; // the view's copy while other threads may change the collection (#410)
        for (int i = 0; i < items.Count && resolved.Count < wanted; i++)
        {
            var item = items[i];
            if (item == null) continue;

            var node = root;
            for (int level = 0; level < levels && node.Children.Count > 0; level++)
            {
                var description = _groupDescriptions[level];
                var column = columns[level];
                object? raw = column != null ? ReadColumnValue(item, column) : null;
                object? key = description.KeySelector != null ? description.KeySelector(raw) : raw;

                GroupPathNode? child;
                if (key == null)
                {
                    if (!node.NullChecked)
                    {
                        node.NullChecked = true;
                        node.NullChild = node.Children.FirstOrDefault(c => c.Text == null && c.Kind == KumikoFilterValueKind.None).Node;
                    }
                    child = node.NullChild;
                }
                else
                {
                    node.Cache ??= new Dictionary<object, GroupPathNode?>(keyComparer);
                    if (!node.Cache.TryGetValue(key, out child))
                    {
                        var (kind, text) = KumikoLayoutValue.Encode(key);
                        child = node.Children.FirstOrDefault(c => c.Kind == kind && string.Equals(c.Text, text, StringComparison.Ordinal)).Node;
                        node.Cache[key] = child;
                    }
                }
                if (child == null) break;

                if (child.Path == null)
                {
                    child.Path = new GroupKeyPath(node.Path, description.PropertyName, key);
                    if (child.Expanded is { } expanded) resolved.Add((child.Path, expanded));
                }
                node = child;
            }
        }
        return resolved;
    }
}
