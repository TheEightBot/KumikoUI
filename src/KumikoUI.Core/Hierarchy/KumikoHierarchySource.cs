using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// A control-neutral hierarchical row source: it reads parent-child relations between items through a
/// <see cref="KumikoHierarchyBinding"/>, sorts each sibling set, filters while keeping the ancestors of matches,
/// tracks expansion, and exposes both a read-only tree (<see cref="Roots"/>) and the flattened rows a list
/// control draws (<see cref="Rows"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Updates.</b> With a child-collection binding, the items source and every child collection that implements
/// <see cref="INotifyCollectionChanged"/> are observed. A change to one collection re-reads only that sibling set:
/// unchanged siblings keep their nodes and subtrees, new items have their subtrees read, and removed items drop
/// theirs; <see cref="RowsChanged"/> then reports the replaced range of rows. When the data has reported issues, or
/// a change alters whether a filtered parent is kept, the source rebuilds instead. With a parent-id binding, any
/// change to the items source rebuilds. Changes to an item's own properties (a new parent id, a value the sort or
/// filter reads) are not observed; call <see cref="Refresh"/>.
/// </para>
/// <para>
/// <b>Threads.</b> The source is not thread-safe: use it, and raise the collections' change notifications, on one
/// thread. <see cref="RefreshAsync"/> builds on a worker; during that build the binding's selectors, the comparer and
/// the filter run on the worker and must only read.
/// </para>
/// <para>
/// Items that are null are skipped. Problems in the data (orphans, cycles, duplicates) never stop a build; they
/// are listed in <see cref="Issues"/>.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed partial class KumikoHierarchySource : IDisposable
{
    private readonly KumikoHierarchyBinding _binding;
    private IEnumerable? _itemsSource;
    private INotifyCollectionChanged? _observedRoot;
    private IComparer<object>? _sortComparer;
    private Predicate<object>? _filter;
    private bool _expandedByDefault;
    private HashSet<object> _toggled;                   // keys whose expansion differs from _expandedByDefault
    private int _expansionVersion;

    private List<KumikoHierarchyNode> _allRoots = new();
    private List<KumikoHierarchyNode> _visibleRoots = new();
    private Dictionary<object, KumikoHierarchyNode> _nodes;
    private List<KumikoHierarchyIssue> _issues = new();
    private List<KumikoHierarchyRow> _rows = new();

    private int _generation;
    private int _pendingBuilds;
    private bool _changedDuringBuild;
    private bool _disposed;

    /// <summary>Creates an empty source that reads the hierarchy through <paramref name="binding"/>.</summary>
    /// <param name="binding">How the source finds the children of an item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="binding"/> is null.</exception>
    public KumikoHierarchySource(KumikoHierarchyBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        _binding = binding;
        _toggled = new HashSet<object>(binding.KeyComparer);
        _nodes = new Dictionary<object, KumikoHierarchyNode>(binding.KeyComparer);
    }

    /// <summary>How the source finds the children of an item.</summary>
    public KumikoHierarchyBinding Binding => _binding;

    /// <summary>
    /// The items: the roots for a child-collection binding, every item for a parent-id binding. Setting it
    /// rebuilds the hierarchy.
    /// </summary>
    public IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_itemsSource, value))
                return;
            if (_observedRoot is not null)
                _observedRoot.CollectionChanged -= OnRootCollectionChanged;
            _itemsSource = value;
            _observedRoot = value as INotifyCollectionChanged;
            if (_observedRoot is not null)
                _observedRoot.CollectionChanged += OnRootCollectionChanged;
            Refresh();
        }
    }

    /// <summary>
    /// Orders the items within each sibling set, or null to keep source order. Equal items keep their source
    /// order. Setting it rebuilds the hierarchy.
    /// </summary>
    public IComparer<object>? SortComparer
    {
        get => _sortComparer;
        set
        {
            if (ReferenceEquals(_sortComparer, value))
                return;
            _sortComparer = value;
            Refresh();
        }
    }

    /// <summary>
    /// Decides which items match, or null to show every item. A node is shown when it matches or one of its
    /// descendants does, so the ancestors of a match stay visible (with <see cref="KumikoHierarchyNode.IsMatch"/>
    /// false). Setting it rebuilds the hierarchy.
    /// </summary>
    public Predicate<object>? Filter
    {
        get => _filter;
        set
        {
            if (ReferenceEquals(_filter, value))
                return;
            _filter = value;
            Refresh();
        }
    }

    /// <summary>
    /// Whether nodes are expanded unless collapsed explicitly. Setting it forgets every explicit expansion and
    /// collapse, as <see cref="ExpandAll"/> and <see cref="CollapseAll"/> do. False by default.
    /// </summary>
    public bool IsExpandedByDefault
    {
        get => _expandedByDefault;
        set => SetAllExpanded(value);
    }

    /// <summary>The root nodes that pass the filter, sorted: the read-only tree view of the hierarchy.</summary>
    public IReadOnlyList<KumikoHierarchyNode> Roots => _visibleRoots;

    /// <summary>
    /// The flattened rows in display order: every visible root followed, when it is expanded, by the rows of its
    /// children, recursively.
    /// </summary>
    public IReadOnlyList<KumikoHierarchyRow> Rows => _rows;

    /// <summary>The problems found in the data by the last build and the updates since.</summary>
    public IReadOnlyList<KumikoHierarchyIssue> Issues => _issues;

    /// <summary>Raised after <see cref="Rows"/> changes.</summary>
    public event EventHandler<KumikoHierarchyChangedEventArgs>? RowsChanged;

    /// <summary>Rebuilds the hierarchy from the items source on the calling thread.</summary>
    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _generation++;
        _changedDuringBuild = false;
        var result = HierarchyBuilder.Build(_itemsSource, CreateSettings(_expandedByDefault, _toggled), CancellationToken.None);
        Apply(result, _expansionVersion);
    }

    /// <summary>
    /// Rebuilds the hierarchy on a worker thread and swaps the result in when the build finishes. Until then
    /// every member answers from the current hierarchy. A later <see cref="Refresh"/>, <see cref="RefreshAsync"/> or
    /// setting change supersedes the build, whose result is then discarded.
    /// </summary>
    /// <remarks>
    /// The result is applied on the thread the method was called on when that thread has a
    /// <see cref="SynchronizationContext"/> (a UI thread). Collection changes raised while the build runs are not
    /// applied to the current hierarchy; the source rebuilds once more when the build finishes. Expansion changes
    /// made meanwhile are kept.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the build; the current hierarchy stays.</param>
    /// <returns>A task that completes when the new hierarchy is in place, or the build was superseded.</returns>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int generation = ++_generation;
        int expansionVersion = _expansionVersion;
        var settings = CreateSettings(_expandedByDefault, new HashSet<object>(_toggled, _binding.KeyComparer));
        var items = _itemsSource;
        HierarchyBuilder.Result? result = null;
        _changedDuringBuild = false; // this build reads everything changed so far
        _pendingBuilds++;
        try
        {
            result = await Task.Run(() => HierarchyBuilder.Build(items, settings, cancellationToken), cancellationToken)
                .ConfigureAwait(true);
        }
        catch (InvalidOperationException) when (_changedDuringBuild || generation != _generation)
        {
            // A collection changed while the worker enumerated it; the rebuild below reads it again.
        }
        finally
        {
            _pendingBuilds--;
        }

        if (_disposed)
            return;
        if (generation != _generation)
        {
            // Superseded. When the newer request was a synchronous refresh, nothing else will pick up the
            // collection changes that were held back while this build ran.
            if (_pendingBuilds == 0 && _changedDuringBuild)
                Refresh();
            return;
        }

        if (result is null || _changedDuringBuild)
        {
            Refresh();
            return;
        }

        Apply(result, expansionVersion);
    }

    /// <summary>Returns the node of <paramref name="item"/>, or null when the item is not in the hierarchy.</summary>
    /// <param name="item">The item to look up.</param>
    /// <returns>The node, or null.</returns>
    public KumikoHierarchyNode? FindNode(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _nodes.TryGetValue(_binding.GetKey(item), out var node) ? node : null;
    }

    /// <summary>Whether <paramref name="item"/> is expanded (or will be, once it is in the hierarchy).</summary>
    /// <param name="item">The item.</param>
    /// <returns>True when expanded.</returns>
    public bool IsExpanded(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return IsExpandedKey(_binding.GetKey(item));
    }

    /// <summary>
    /// Expands or collapses <paramref name="item"/>. The state is kept by item key, so it survives rebuilds and
    /// applies to an item that is not in the hierarchy yet. When the item's row is shown, the rows of its
    /// children are inserted or removed and <see cref="RowsChanged"/> reports the range.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="expanded">True to expand, false to collapse.</param>
    public void SetExpanded(object item, bool expanded)
    {
        ArgumentNullException.ThrowIfNull(item);
        var key = _binding.GetKey(item);
        bool changed = expanded != _expandedByDefault ? _toggled.Add(key) : _toggled.Remove(key);
        if (changed)
            _expansionVersion++;

        // The node can differ from the stored state while a build of a hosted tree is pending (see SetFilterExpansion).
        if (!_nodes.TryGetValue(key, out var node) || node.IsExpanded == expanded)
            return;
        if (node.RowIndex < 0)
        {
            node.IsExpanded = expanded;
            return;
        }

        int start = node.RowIndex;
        int oldCount = 1 + CountRowsBelow(node);
        node.IsExpanded = expanded;
        var replacement = new List<KumikoHierarchyRow> { new(node) };
        if (expanded && node.VisibleChildren is { Count: > 0 } children)
            HierarchyBuilder.Flatten(children, replacement);
        Splice(start, oldCount, replacement);
    }

    /// <summary>Expands every node, now and as they are added.</summary>
    public void ExpandAll() => SetAllExpanded(true);

    /// <summary>Collapses every node, now and as they are added.</summary>
    public void CollapseAll() => SetAllExpanded(false);

    /// <summary>Expands the ancestors of <paramref name="item"/> so that its row is shown.</summary>
    /// <param name="item">The item to bring into the rows.</param>
    /// <returns>True when the item's row is shown afterward; false when the item is not in the hierarchy or is filtered out.</returns>
    public bool ExpandTo(object item)
    {
        var node = FindNode(item);
        if (node is null)
            return false;
        var ancestors = new Stack<KumikoHierarchyNode>();
        for (var a = node.Parent; a is not null; a = a.Parent)
            ancestors.Push(a);
        while (ancestors.TryPop(out var ancestor))
            SetExpanded(ancestor.DataItem, true);
        return node.RowIndex >= 0;
    }

    /// <summary>Stops observing the items source and the child collections.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_observedRoot is not null)
            _observedRoot.CollectionChanged -= OnRootCollectionChanged;
        _observedRoot = null;
        HierarchyBuilder.ForEachNode(_allRoots, Unsubscribe);
    }

    // ---- state ---------------------------------------------------------------------------------------------

    private bool IsExpandedKey(object key) => _toggled.Contains(key) != _expandedByDefault;

    private HierarchyBuilder.Settings CreateSettings(bool expandedByDefault, HashSet<object> toggled) => new()
    {
        Binding = _binding,
        Comparer = _sortComparer,
        Filter = _filter,
        IsExpanded = key => toggled.Contains(key) != expandedByDefault,
    };

    private void Apply(HierarchyBuilder.Result result, int expansionVersion)
    {
        HierarchyBuilder.ForEachNode(_allRoots, Unsubscribe);
        foreach (var row in _rows)
            row.Node!.RowIndex = -1;
        int oldCount = _rows.Count;

        _allRoots = result.AllRoots;
        _visibleRoots = result.VisibleRoots;
        _nodes = result.Nodes;
        _issues = result.Issues;
        _rows = result.Rows;

        if (expansionVersion != _expansionVersion)
        {
            // Expansion changed while a background build ran; the build used the old state.
            HierarchyBuilder.ForEachNode(_allRoots, n => n.IsExpanded = IsExpandedKey(n.Key));
            foreach (var row in _rows)
                row.Node!.RowIndex = -1;
            _rows = new List<KumikoHierarchyRow>(_rows.Count);
            HierarchyBuilder.Flatten(_visibleRoots, _rows);
        }

        HierarchyBuilder.ForEachNode(_allRoots, Subscribe);
        RowsChanged?.Invoke(this, new KumikoHierarchyChangedEventArgs(KumikoHierarchyChangeKind.Reset, 0, oldCount, _rows.Count));
    }

    private void SetAllExpanded(bool expanded)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _expandedByDefault = expanded;
        _toggled.Clear();
        _expansionVersion++;
        HierarchyBuilder.ForEachNode(_allRoots, n => n.IsExpanded = expanded);
        Reflatten();
    }

    /// <summary>Rebuilds the rows from the current tree without reading the items.</summary>
    private void Reflatten()
    {
        foreach (var row in _rows)
            row.Node!.RowIndex = -1;
        int oldCount = _rows.Count;
        var rows = new List<KumikoHierarchyRow>(oldCount);
        HierarchyBuilder.Flatten(_visibleRoots, rows);
        _rows = rows;
        RowsChanged?.Invoke(this, new KumikoHierarchyChangedEventArgs(KumikoHierarchyChangeKind.Reset, 0, oldCount, rows.Count));
    }

    /// <summary>The number of rows that follow <paramref name="node"/>'s (shown) row and belong to its subtree.</summary>
    private int CountRowsBelow(KumikoHierarchyNode node)
    {
        int i = node.RowIndex + 1;
        while (i < _rows.Count && _rows[i].Level > node.Level)
            i++;
        return i - node.RowIndex - 1;
    }

    /// <summary>Replaces <paramref name="oldCount"/> rows at <paramref name="start"/> and reports the change.</summary>
    private void Splice(int start, int oldCount, List<KumikoHierarchyRow> replacement)
    {
        for (int i = start; i < start + oldCount; i++)
            _rows[i].Node!.RowIndex = -1;
        _rows.RemoveRange(start, oldCount);
        _rows.InsertRange(start, replacement);
        for (int i = start; i < _rows.Count; i++)
            _rows[i].Node!.RowIndex = i;
        RowsChanged?.Invoke(this, new KumikoHierarchyChangedEventArgs(KumikoHierarchyChangeKind.Replace, start, oldCount, replacement.Count));
    }

    // ---- change notifications ------------------------------------------------------------------------------

    private void Subscribe(KumikoHierarchyNode node)
    {
        if (node.ObservedChildren is null || node.ChildrenHandler is not null || !_observing)
            return;
        node.ChildrenHandler = (_, _) => OnChildrenChanged(node);
        node.ObservedChildren.CollectionChanged += node.ChildrenHandler;
    }

    private static void Unsubscribe(KumikoHierarchyNode node)
    {
        if (node.ChildrenHandler is null)
            return;
        node.ObservedChildren!.CollectionChanged -= node.ChildrenHandler;
        node.ChildrenHandler = null;
    }

    private void OnRootCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_binding is ParentIdBinding)
        {
            if (_disposed || _host?.DeferChange() == true)
                return;
            if (_pendingBuilds > 0)
                _changedDuringBuild = true;
            else
                RebuildAll();
            return;
        }

        OnChildrenChanged(owner: null);
    }

    /// <summary>
    /// Re-reads the children of <paramref name="owner"/> (the roots when null) and replaces only the rows of that
    /// subtree.
    /// </summary>
    private void OnChildrenChanged(KumikoHierarchyNode? owner)
    {
        if (_disposed || _host?.DeferChange() == true)
            return;
        if (_pendingBuilds > 0)
        {
            _changedDuringBuild = true;
            return;
        }

        if (owner is not null && (!_nodes.TryGetValue(owner.Key, out var current) || !ReferenceEquals(current, owner)))
            return; // a node that has left the hierarchy
        if (_issues.Count > 0)
        {
            // Which occurrence of a repeated item wins depends on the whole tree.
            RebuildAll();
            return;
        }

        var binding = (ChildCollectionBinding)_binding;
        var settings = CreateSettings(_expandedByDefault, _toggled);

        int oldStart = 0, oldCount = 0;
        if (owner is null)
        {
            oldCount = _rows.Count;
        }
        else if (owner.RowIndex >= 0)
        {
            oldStart = owner.RowIndex;
            oldCount = 1 + CountRowsBelow(owner);
        }

        bool ownerWasVisible = owner?.IsVisible ?? true;
        var children = owner is null ? _itemsSource : binding.GetChildren(owner.DataItem);
        var oldChildren = owner is null ? _allRoots : owner.AllChildren;
        var reuse = new Dictionary<object, KumikoHierarchyNode>(_binding.KeyComparer);
        if (oldChildren is not null)
        {
            foreach (var child in oldChildren)
                reuse[child.Key] = child;
        }

        // Children still in the collection keep their nodes and subtrees (a move only reorders them); the ones
        // left in `reuse` afterward were removed. Only new items have their subtrees read.
        var newChildren = new List<KumikoHierarchyNode>();
        var created = new List<KumikoHierarchyNode>();
        if (children is not null)
            HierarchyBuilder.ReadSiblings(children, owner, binding, settings, _nodes, _issues, newChildren, reuse, created);
        foreach (var removed in reuse.Values)
            RemoveSubtree(removed);
        foreach (var node in created)
            HierarchyBuilder.ExpandSubtree(node, binding, settings, _nodes, _issues, CancellationToken.None);
        if (_issues.Count > 0)
        {
            RebuildAll();
            return;
        }

        HierarchyBuilder.Sort(newChildren, _sortComparer);
        HierarchyBuilder.ApplyFilter(created, _filter, CancellationToken.None);
        HierarchyBuilder.ForEachNode(created, Subscribe);

        if (owner is null)
        {
            _allRoots = newChildren;
            _visibleRoots = _filter is null ? newChildren : newChildren.FindAll(static n => n.IsVisible);
            foreach (var row in _rows)
                row.Node!.RowIndex = -1;
            var rows = new List<KumikoHierarchyRow>(_rows.Count);
            HierarchyBuilder.Flatten(_visibleRoots, rows);
            _rows = rows;
            RowsChanged?.Invoke(this, new KumikoHierarchyChangedEventArgs(KumikoHierarchyChangeKind.Replace, 0, oldCount, rows.Count));
            _host?.OnStructureChanged();
            return;
        }

        owner.Relation = children;
        var observed = children as INotifyCollectionChanged;
        if (!ReferenceEquals(observed, owner.ObservedChildren))
        {
            Unsubscribe(owner);
            owner.ObservedChildren = observed;
            Subscribe(owner);
        }

        owner.AllChildren = newChildren.Count > 0 ? newChildren : null;
        HierarchyBuilder.UpdateVisibility(owner, _filter);
        if (owner.IsVisible != ownerWasVisible)
        {
            // Whether the owner is kept changed, which can change its ancestors and their siblings' rows.
            for (var a = owner.Parent; a is not null; a = a.Parent)
                HierarchyBuilder.UpdateVisibility(a, _filter);
            _visibleRoots = _filter is null ? _allRoots : _allRoots.FindAll(static n => n.IsVisible);
            Reflatten();
            _host?.OnStructureChanged();
            return;
        }

        if (owner.RowIndex < 0)
        {
            _host?.OnStructureChanged();
            return; // the owner's row is not shown, so no row changed
        }

        var replacement = new List<KumikoHierarchyRow> { new(owner) };
        if (owner.IsExpanded && owner.VisibleChildren is { Count: > 0 } visible)
            HierarchyBuilder.Flatten(visible, replacement);
        Splice(oldStart, oldCount, replacement);
        _host?.OnStructureChanged();
    }

    /// <summary>Forgets <paramref name="node"/> and its descendants.</summary>
    private void RemoveSubtree(KumikoHierarchyNode node) =>
        HierarchyBuilder.ForEachNode([node], n =>
        {
            Unsubscribe(n);
            _nodes.Remove(n.Key);
            n.RowIndex = -1;
        });
}
