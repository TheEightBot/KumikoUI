#pragma warning disable KUMIKOEXP002 // the tree grid's own event data

using System.Collections;
using System.ComponentModel;
using KumikoUI.Core.Hierarchy;

namespace KumikoUI.Core.Models;

// Hierarchy mode (#461): with a hierarchy binding set, the items are the input of a KumikoHierarchySource instead of the
// rows, and the view is its flattened rows: one Data row per shown node in FlatView, so the renderer, the hit tester, the
// selection and the edit session read them like any other data row. The hierarchy is built by the view pipeline (on the
// worker too) with the source's own sort and filters; between builds its incremental updates and expansion changes are
// mirrored into the published view. Internal: the tree grid controls are the public API.
public partial class KumikoSource : IHierarchyHost
{
    /// <summary>The message of the exception a group description throws on a hierarchy (#469).</summary>
    internal const string TreeGroupMessage =
        "A hierarchy cannot be grouped: every row already has a parent. To group the roots, add the group as the root " +
        "level of the data, or show the items in a data grid.";

    internal const string TreeRemoteMessage =
        "A remote or virtual source cannot supply the rows of a hierarchy: the tree needs its items. Clear RemoteSource and " +
        "VirtualSource, or bind the items.";

    /// <summary>The message of the exception for pages of a hierarchy (#345).</summary>
    internal const string TreePagingMessage =
        "The rows of a hierarchy cannot be shown in pages: a page would separate nodes from their parents. Set Paging.PageSize to 0.";

    private KumikoHierarchySource? _tree;
    private bool _treeAdopted;          // the published view was built from _tree
    private int _treeInputCount;        // the number of bound items, when the collection knows it
    private bool _treeExpandedByDefault;
    private bool _treeExpandsToMatches;

    /// <summary>Raised before a node that has children expands. Not raised by <see cref="SetAllTreeNodesExpanded"/>.</summary>
    internal event EventHandler<KumikoTreeNodeCancelEventArgs>? TreeNodeExpanding;

    /// <summary>Raised before a node that has children collapses.</summary>
    internal event EventHandler<KumikoTreeNodeCancelEventArgs>? TreeNodeCollapsing;

    /// <summary>Raised after a node that has children expanded.</summary>
    internal event EventHandler<KumikoTreeNodeEventArgs>? TreeNodeExpanded;

    /// <summary>Raised after a node that has children collapsed.</summary>
    internal event EventHandler<KumikoTreeNodeEventArgs>? TreeNodeCollapsed;

    /// <summary>Whether the source shows a hierarchy.</summary>
    internal bool IsTree => _tree != null;

    /// <summary>The hierarchy behind the rows, or null for a flat source (tests, diagnostics).</summary>
    internal KumikoHierarchySource? Tree => _tree;

    /// <summary>
    /// How the parent-child relations are read, or null (the default) for flat rows. Setting it shows the items of
    /// <see cref="SetItems"/> again under the new relations, and forgets what was expanded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The source is grouped, has a <see cref="RemoteSource"/> or a <see cref="VirtualSource"/>, or shows pages.</exception>
    internal KumikoHierarchyBinding? HierarchyBinding
    {
        get => _tree?.Binding;
        set
        {
            VerifyAccess();
            if (_disposed || ReferenceEquals(value, _tree?.Binding)) return;
            if (value != null)
            {
                if (_groupDescriptions.Count > 0) throw new InvalidOperationException(TreeGroupMessage);
                if (IsRemoteActive || IsVirtualActive) throw new InvalidOperationException(TreeRemoteMessage);
                if (IsPagingActive) throw new InvalidOperationException(TreePagingMessage);
            }

            CancelBackgroundRebuild(); // a build of the old shape must not be published
            DisposeTree();
            if (value != null)
            {
                _tree = new KumikoHierarchySource(value, this);
                _tree.IsExpandedByDefault = _treeExpandedByDefault;
            }

            bool detached = _detached;
            SetItemsCore(_itemsArgument ?? Array.Empty<object>());
            if (detached) Detach();
        }
    }

    /// <summary>Whether nodes start expanded. Setting it expands or collapses every node.</summary>
    internal bool TreeExpandedByDefault
    {
        get => _treeExpandedByDefault;
        set
        {
            VerifyAccess();
            if (_treeExpandedByDefault == value) return;
            _treeExpandedByDefault = value;
            if (_tree != null) SetAllTreeNodesExpanded(value);
        }
    }

    /// <summary>
    /// Whether the ancestors of matches are shown expanded while a filter is active. What the user expands or collapses
    /// meanwhile is forgotten with the filter, and the expansion from before it is back.
    /// </summary>
    internal bool TreeExpandsToMatches
    {
        get => _treeExpandsToMatches;
        set
        {
            VerifyAccess();
            if (_treeExpandsToMatches == value) return;
            _treeExpandsToMatches = value;
            if (_tree != null && HasRowFilter) RequestRebuild();
        }
    }

    /// <summary>The node a visible row shows, or null for a flat source or a row out of range. Allocation-free.</summary>
    internal KumikoHierarchyNode? GetTreeNode(int visibleRow)
    {
        EnsureView();
        if (_view.Tree is not { } tree || _view.FlatView is not { } flat || (uint)visibleRow >= (uint)flat.Count) return null;
        return tree.Nodes[flat[visibleRow].SourceIndex];
    }

    /// <summary>The node of <paramref name="item"/>, or null when it is not in the hierarchy.</summary>
    internal KumikoHierarchyNode? FindTreeNode(object item)
    {
        EnsureView();
        return _tree?.FindNode(item);
    }

    /// <summary>
    /// The nearest ancestor of <paramref name="key"/>'s node that has a row, when the node itself has none because an
    /// ancestor is collapsed; null otherwise (a flat source, a group row, an item a filter hides).
    /// </summary>
    internal object? FindShownAncestor(object key)
    {
        if (_tree == null || key is GroupRowKey || _tree.FindNode(key) is not { IsVisible: true } node) return null;
        while (node.Parent is { } parent)
        {
            if (parent.RowIndex >= 0) return parent.DataItem;
            node = parent;
        }
        return null;
    }

    /// <summary>
    /// Expand or collapse the node of <paramref name="item"/>, raising the cancelable event before and the plain one
    /// after when the node has children (the state of a leaf is only remembered, for when it gets some).
    /// </summary>
    /// <returns>Whether the node is in the hierarchy and now has the state asked for.</returns>
    internal bool SetTreeNodeExpanded(object item, bool expanded)
    {
        ArgumentNullException.ThrowIfNull(item);
        VerifyAccess();
        if (_tree is not { } tree || FindTreeNode(item) is not { } node) return false;
        if (node.IsExpanded == expanded) return true;

        bool raises = node.HasChildren;
        if (raises && (expanded ? TreeNodeExpanding : TreeNodeCollapsing) is { } changing)
        {
            var args = new KumikoTreeNodeCancelEventArgs(node.DataItem, node.Level);
            changing(this, args);
            if (args.Cancel) return false;
            // The handler may have loaded the children or changed the tree.
            if (!ReferenceEquals(tree, _tree) || FindTreeNode(item) is not { } current) return false;
            node = current;
        }

        if (!_treeAdopted)
        {
            tree.SetExpanded(node.DataItem, expanded); // the rebuild that is due reads it
            RequestRebuild();
        }
        else
        {
            int row = node.RowIndex;
            int before = tree.Rows.Count;
            tree.SetExpanded(node.DataItem, expanded);
            MirrorTreeToggle(row + 1, tree.Rows.Count - before);
        }

        TreeExpansionChanged?.Invoke(this, EventArgs.Empty);
        if (raises)
            (expanded ? TreeNodeExpanded : TreeNodeCollapsed)?.Invoke(this, new KumikoTreeNodeEventArgs(node.DataItem, node.Level));
        return true;
    }

    /// <summary>Expand or collapse every node, now and as they are added. Raises no node events, as expanding all groups does not.</summary>
    internal void SetAllTreeNodesExpanded(bool expanded)
    {
        VerifyAccess();
        if (_tree is not { } tree) return;
        EnsureView();
        tree.SetEveryExpanded(expanded);
        if (!_treeAdopted)
        {
            RequestRebuild();
        }
        else
        {
            ViewBuilder.FillTreeRows(_view, tree.Rows);
            ViewVersion++;
            ContentVersion++;
            _rowLayout?.OnViewRebuilt();
            RaiseTreeRowsChanged();
        }
        TreeExpansionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The row of <paramref name="item"/>, first expanding its collapsed ancestors, outermost first. -1, expanding nothing,
    /// for an item a filter hides or that is not in the hierarchy, and when a handler cancels an expansion.
    /// </summary>
    private int ExpandToTreeItem(object item)
    {
        if (FindTreeNode(item) is not { IsVisible: true } node) return -1;
        var ancestors = new Stack<object>();
        for (var a = node.Parent; a != null; a = a.Parent) ancestors.Push(a.DataItem);
        while (ancestors.TryPop(out var ancestor))
            if (!SetTreeNodeExpanded(ancestor, true)) return -1;
        return IndexOfItem(node.DataItem);
    }

    /// <summary>Drop the hierarchy and stop observing its collections.</summary>
    private void DisposeTree()
    {
        _tree?.Dispose();
        _tree = null;
        _treeAdopted = false;
        _treeInputCount = 0;
    }

    // ── View pipeline ────────────────────────────────────────────

    /// <summary>Refuse a group description on a hierarchy (#469).</summary>
    private void VerifyNoTree()
    {
        if (_tree != null) throw new InvalidOperationException(TreeGroupMessage);
    }

    /// <summary>Hand the bound items to the hierarchy; the rebuild that follows reads them.</summary>
    private void BindTreeItems(IEnumerable items)
    {
        _treeAdopted = false;
        _treeInputCount = items is ICollection collection ? collection.Count : 0;
        _sourceItems = Array.Empty<object>(); // every node's item, once the view is built
        _tree!.SetObserving(true);
        _tree.SetHostedItems(items);
    }

    /// <summary>
    /// The number of items a rebuild reads, as far as it is known. The first build of child collections always runs
    /// synchronously: nobody observes them before it is done, so a worker could miss a change.
    /// </summary>
    private int RebuildItemCount =>
        _tree == null ? _sourceItems.Count
        : _treeAdopted || _tree.Binding is ParentIdBinding ? Math.Max(_sourceItems.Count, _treeInputCount)
        : 0;

    /// <summary>Whether anything can hide a row: the predicate, a column filter, the search (in filter mode) or the filter expression.</summary>
    private bool HasRowFilter =>
        _filterPredicate != null || _columns.Any(c => c.ActiveFilter is { IsActive: true }) ||
        SearchHidesLocalRows || CaptureFilterExpression(_comparer) != null;

    private KumikoHierarchySource.HostedBuild? CaptureTreeBuild(bool forWorker)
    {
        if (_tree is not { } tree) return null;
        tree.SetFilterExpansion(_treeExpandsToMatches && HasRowFilter);
        return tree.CaptureBuild(forWorker);
    }

    /// <summary>A view is being published: make the hierarchy it was built from the current one.</summary>
    private void AdoptTree(ViewSnapshot view)
    {
        if (view.Tree is not { } data || _tree is not { } tree) return;
        if (data.Result is { } result)
        {
            if (tree.AdoptBuild(result, data.Comparer, data.Filter, data.ExpansionVersion))
            {
                ViewBuilder.FillTreeRows(view, tree.Rows); // expanded or collapsed while the view was built
                view.RowKeys = null;
            }
            data.Result = null;
        }
        _treeAdopted = true;
        _rowLayout?.InvalidateAll(); // a node can be at another level, which leaves its wrapped text another width
        _sourceItems = view.Items;
        TrackTreeItems(view.Items);
    }

    /// <summary>Observe the items that joined the hierarchy and stop observing the ones that left.</summary>
    private void TrackTreeItems(IList items)
    {
        if (_detached) return;
        int distinct = 0;
        HashSet<object>? seen = null;
        if (_trackedItems.Count > 0) seen = new HashSet<object>(items.Count, ReferenceEqualityComparer.Instance);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not INotifyPropertyChanged inpc) continue;
            if (seen == null || seen.Add(inpc)) distinct++;
            TrackItem(inpc);
        }
        if (seen == null || _trackedItems.Count == distinct) return;
        foreach (var gone in _trackedItems.Where(tracked => !seen.Contains(tracked)).ToList()) // rare: items left
        {
            UntrackItem(gone);
            _rowLayout?.ForgetItem(gone);
        }
    }

    /// <summary>
    /// A worker read a child collection while it changed. The change asked for another build already, so the failure is
    /// not an error. False when it is one.
    /// </summary>
    private bool RestartTornTreeBuild(Exception failure)
    {
        if (_tree == null || !_bgRequested || failure is not InvalidOperationException) return false;
        if (!_bgStartPosted) ScheduleBackgroundRebuild();
        return true;
    }

    /// <summary>The rows an export of the filtered rows reads: every node the filter keeps, as if all were expanded.</summary>
    private static ViewSnapshot CaptureTreeExportView(ViewSnapshot live)
    {
        var view = new ViewSnapshot { Items = live.Items };
        view.ViewIndices.AddRange(live.GroupOrder!);
        view.TopSummaries.AddRange(live.TopSummaries);
        view.BottomSummaries.AddRange(live.BottomSummaries);
        return view;
    }

    // ── Changes of the data ──────────────────────────────────────

    /// <summary>Whether the hierarchy binding reads the property <paramref name="propName"/> (it is known for bindings by property path).</summary>
    private bool TreeRelationReads(string propName)
    {
        if (_tree == null) return false;
        foreach (string path in _tree.Binding.ReadPaths)
            if (PropertyPathAffected(path, propName)) return true;
        return false;
    }

    /// <summary>
    /// Whether a change of an item moved it, for a binding made of delegates, which cannot say what they read: its parent
    /// id, its id or its child collection differs from what the hierarchy was built with. A child selector that returns a
    /// new object every time is compared only by whether it returns one, unless either is observable.
    /// </summary>
    private bool TreeRelationChanged(object? item, string? propertyName)
    {
        if (_tree is not { } tree || item == null || tree.Binding.ReadPaths.Count > 0 || string.IsNullOrEmpty(propertyName) ||
            !_treeAdopted || !TryGetSourceIndex(item, out int index))
            return false;
        var node = _view.Tree!.Nodes[index];
        if (tree.Binding is ParentIdBinding ids)
        {
            return !Equals(node.Relation, ids.GetParentId(item)) || !ids.KeyComparer.Equals(node.Key, ids.GetKey(item));
        }

        var children = ((ChildCollectionBinding)tree.Binding).GetChildren(item);
        if (ReferenceEquals(children, node.Relation)) return false;
        return children is null || node.Relation is null ||
               children is System.Collections.Specialized.INotifyCollectionChanged ||
               node.Relation is System.Collections.Specialized.INotifyCollectionChanged;
    }

    bool IHierarchyHost.DeferChange()
    {
        if (_disposed || _detached) return true;
        if (IsForeignThreadChange()) return true; // throws: a hierarchy does not marshal changes of other threads
        ContentVersion++;
        _collectionVersion++;
        if (_updateDepth > 0)
        {
            _pendingRebuild = true;
            if (!UseBackgroundRebuild()) _viewStale = true; // rows read before the batch ends rebuild first
            return true;
        }
        if (!_treeAdopted || IsViewUpdatePending)
        {
            RequestRebuild(); // a build that is pending would not include the change
            return true;
        }
        return false;
    }

    void IHierarchyHost.RequestRebuild() => RequestRebuild();

    void IHierarchyHost.OnStructureChanged()
    {
        var tree = _tree!;
        ViewBuilder.FillTree(_view, tree.AllRoots, tree.Roots, tree.Rows, CancellationToken.None);
        if (_tableSummaryRows.Count > 0) ComputeTableSummaries();
        PublishView(_view);
        RaiseTreeRowsChanged();
    }

    /// <summary>
    /// Nodes below one row were shown (<paramref name="delta"/> positive) or hidden: change the same rows of the view.
    /// </summary>
    private void MirrorTreeToggle(int firstRow, int delta)
    {
        if (delta == 0)
        {
            NotifyRedraw(); // only the chevron, or nothing that shows
            return;
        }

        var flat = _view.FlatView!;
        if (delta > 0)
        {
            var added = new FlatViewRow[delta];
            var rows = _tree!.Rows;
            for (int i = 0; i < delta; i++) added[i] = FlatViewRow.Data(rows[firstRow + i].Node!.ItemIndex);
            flat.InsertRange(firstRow, added);
            _rowLayout?.OnRowsInserted(firstRow, delta);
        }
        else
        {
            flat.RemoveRange(firstRow, -delta);
            _rowLayout?.OnRowsRemoved(firstRow, -delta);
        }
        _view.RowKeyIndex = null;
        ViewVersion++;
        ContentVersion++;

        if (_updateDepth > 0)
        {
            _pendingStructural = true;
        }
        else if (_viewChanged != null)
        {
            var keys = GetRowKeys();
            RaiseStructural(keys, delta > 0
                ? KumikoViewChangedEventArgs.Insert(firstRow, delta, keys)
                : KumikoViewChangedEventArgs.Remove(firstRow, -delta, keys));
        }
    }

    /// <summary>
    /// Raise the change from the rows last reported to the current ones as the smallest one that says it: an insertion, a
    /// removal, a repaint when the rows are the same, otherwise a rebuild.
    /// </summary>
    private void RaiseTreeRowsChanged()
    {
        if (_updateDepth > 0)
        {
            _pendingStructural = true;
            return;
        }
        if (_viewChanged == null) return;

        var old = _rowKeys!;
        var keys = GetRowKeys();
        int start = 0, shared = Math.Min(old.Length, keys.Length);
        while (start < shared && ReferenceEquals(old[start], keys[start])) start++;
        int tail = 0;
        while (tail < shared - start && ReferenceEquals(old[old.Length - 1 - tail], keys[keys.Length - 1 - tail])) tail++;
        int removed = old.Length - start - tail, inserted = keys.Length - start - tail;

        if (removed == 0 && inserted == 0)
            NotifyRedraw();
        else if (removed == 0)
            RaiseStructural(keys, KumikoViewChangedEventArgs.Insert(start, inserted, keys));
        else if (inserted == 0)
            RaiseStructural(keys, KumikoViewChangedEventArgs.Remove(start, removed, keys));
        else
            RaiseStructural(keys, KumikoViewChangedEventArgs.Rebuild(old, keys));
    }
}
