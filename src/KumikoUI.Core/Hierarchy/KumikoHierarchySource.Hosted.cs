using System.Collections;
using System.Collections.Specialized;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// What a <see cref="Models.KumikoSource"/> that shows a hierarchy does for it: it decides when the hierarchy is
/// rebuilt (its own pipeline builds it, with its sort and filter), and follows the incremental updates.
/// </summary>
internal interface IHierarchyHost
{
    /// <summary>
    /// A collection changed. True when the host handles it with a rebuild of its own (a batch is open, a build is
    /// pending, the host is detached), so the hierarchy must leave its nodes as they are.
    /// </summary>
    bool DeferChange();

    /// <summary>The change cannot be applied incrementally: rebuild the hierarchy through the host.</summary>
    void RequestRebuild();

    /// <summary>Nodes were added, removed or moved, and the rows follow.</summary>
    void OnStructureChanged();
}

// Hosted mode: a KumikoSource owns the hierarchy, builds it in its view pipeline (synchronously or on a worker) and
// hands the result in. Nothing here rebuilds on its own.
public sealed partial class KumikoHierarchySource
{
    private IHierarchyHost? _host;
    private bool _observing = true;

    // The user's own expansion state while the state of a filtered view replaces it (SetFilterExpansion).
    private (bool ExpandedByDefault, HashSet<object> Toggled)? _ownExpansion;

    internal KumikoHierarchySource(KumikoHierarchyBinding binding, IHierarchyHost host) : this(binding) => _host = host;

    /// <summary>What a hosted build reads, captured on the source's thread.</summary>
    internal sealed record HostedBuild(IEnumerable? Items, KumikoHierarchyBinding Binding, Func<object, bool> IsExpanded, int ExpansionVersion);

    /// <summary>Observe <paramref name="items"/> from now on, without building anything.</summary>
    internal void SetHostedItems(IEnumerable? items)
    {
        ObserveRoot(false);
        _itemsSource = items;
        ObserveRoot(_observing);
    }

    /// <summary>
    /// Stop or resume observing every collection. They may have changed meanwhile, so a build must follow resuming.
    /// </summary>
    internal void SetObserving(bool observing)
    {
        _observing = observing;
        ObserveRoot(observing);
        HierarchyBuilder.ForEachNode(_allRoots, observing ? Subscribe : Unsubscribe);
    }

    private void ObserveRoot(bool observe)
    {
        if (_observedRoot is not null)
            _observedRoot.CollectionChanged -= OnRootCollectionChanged;
        _observedRoot = observe ? _itemsSource as INotifyCollectionChanged : null;
        if (_observedRoot is not null)
            _observedRoot.CollectionChanged += OnRootCollectionChanged;
    }

    /// <summary>The input of a build; for a worker the expansion state is a copy.</summary>
    internal HostedBuild CaptureBuild(bool forWorker)
    {
        bool expandedByDefault = _expandedByDefault;
        var toggled = forWorker ? new HashSet<object>(_toggled, _binding.KeyComparer) : _toggled;
        return new HostedBuild(_itemsSource, _binding, key => toggled.Contains(key) != expandedByDefault, _expansionVersion);
    }

    /// <summary>Make a finished build the hierarchy. The sort and the filter apply to later incremental updates.</summary>
    /// <returns>Whether the rows differ from the result's because the expansion changed while it was built.</returns>
    internal bool AdoptBuild(HierarchyBuilder.Result result, IComparer<object>? comparer, Predicate<object>? filter, int expansionVersion)
    {
        _sortComparer = comparer;
        _filter = filter;
        bool reflattened = expansionVersion != _expansionVersion;
        Apply(result, expansionVersion);
        return reflattened;
    }

    /// <summary>Every node's root, including the roots the filter hides.</summary>
    internal IReadOnlyList<KumikoHierarchyNode> AllRoots => _allRoots;

    /// <summary>
    /// While <paramref name="active"/>, nodes are expanded by default and what the user expands or collapses is kept
    /// apart; afterward the user's own expansion state is back. The nodes follow with the next build.
    /// </summary>
    internal void SetFilterExpansion(bool active)
    {
        if (active == _ownExpansion.HasValue)
            return;
        if (active)
        {
            _ownExpansion = (_expandedByDefault, _toggled);
            _expandedByDefault = true;
            _toggled = new HashSet<object>(_binding.KeyComparer);
        }
        else
        {
            (_expandedByDefault, _toggled) = _ownExpansion!.Value;
            _ownExpansion = null;
        }

        _expansionVersion++;
    }

    /// <summary>The user's own expansion state: the default, and the keys of the nodes that differ from it.</summary>
    internal (bool ExpandedByDefault, HashSet<object> Toggled) OwnExpansion => _ownExpansion ?? (_expandedByDefault, _toggled);

    /// <summary>Replace the user's own expansion state. The nodes follow with the next build.</summary>
    internal void RestoreExpansion(bool expandedByDefault, HashSet<object> toggled)
    {
        if (_ownExpansion.HasValue)
        {
            _ownExpansion = (expandedByDefault, toggled);
            return;
        }
        (_expandedByDefault, _toggled) = (expandedByDefault, toggled);
        _expansionVersion++;
    }

    /// <summary>Expand or collapse every node, in the state of a filtered view and in the user's own.</summary>
    internal void SetEveryExpanded(bool expanded)
    {
        if (_ownExpansion.HasValue)
            _ownExpansion = (expanded, new HashSet<object>(_binding.KeyComparer));
        SetAllExpanded(expanded);
    }

    private void RebuildAll()
    {
        if (_host is { } host)
            host.RequestRebuild();
        else
            Refresh();
    }
}
