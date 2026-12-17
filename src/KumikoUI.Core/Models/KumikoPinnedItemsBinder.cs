using System.Collections;
using System.Collections.Specialized;

namespace KumikoUI.Core.Models;

/// <summary>
/// Keeps the pinned items of a <see cref="KumikoSource"/> (#356) and the lists a view model binds to a host's
/// <c>PinnedTopItems</c> and <c>PinnedBottomItems</c> in step, for both hosts. A bound list decides what is pinned at its
/// end: its changes are followed when it raises <see cref="INotifyCollectionChanged"/>, and what the grid changes (a
/// pinned row dragged, <see cref="KumikoSource.Pin"/>) is written back to it unless it is read-only. Items the bound
/// collection loses stay in the view model's lists, which own them, so they are pinned again when they return.
/// </summary>
internal sealed class KumikoPinnedItemsBinder
{
    private readonly KumikoSource _source;
    private IList? _top, _bottom;
    private bool _syncing, _detached;

    /// <summary>Creates the binder over <paramref name="source"/>, with no list bound.</summary>
    public KumikoPinnedItemsBinder(KumikoSource source)
    {
        _source = source;
        _source.PinnedItemsChanged += (_, _) => WriteLists();
    }

    /// <summary>Binds <paramref name="list"/> as the items pinned to the top; null unbinds it and unpins them.</summary>
    public void SetTop(IList? list) => Set(ref _top, list, _bottom, () => Apply(list ?? Array.Empty<object>(), _bottom));

    /// <summary>Binds <paramref name="list"/> as the items pinned to the bottom; null unbinds it and unpins them.</summary>
    public void SetBottom(IList? list) => Set(ref _bottom, list, _top, () => Apply(_top, list ?? Array.Empty<object>()));

    /// <summary>Stops listening to the lists, so one that outlives the grid does not keep it alive.</summary>
    public void Detach()
    {
        if (_detached) return;
        Listen(false);
        _detached = true;
    }

    /// <summary>Listens again after <see cref="Detach"/> and takes over what changed meanwhile.</summary>
    public void Attach()
    {
        if (!_detached) return;
        _detached = false;
        Listen(true);
        if (_top != null || _bottom != null) Apply(_top, _bottom);
    }

    private void Set(ref IList? field, IList? list, IList? other, Action apply)
    {
        if (ReferenceEquals(field, list)) return;
        if (!_detached) Listen(false);
        field = list;
        if (!_detached) Listen(true);
        _source.KeepRemovedPins = list != null || other != null;
        apply();
    }

    private void Listen(bool listen)
    {
        foreach (var list in new[] { _top, _bottom })
        {
            if (list is not INotifyCollectionChanged notify) continue;
            notify.CollectionChanged -= OnListChanged; // the same list may be bound to both ends
            if (listen) notify.CollectionChanged += OnListChanged;
        }
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_syncing) Apply(_top, _bottom);
    }

    /// <summary>Pins what the lists hold; an end without a list keeps its items.</summary>
    private void Apply(IList? top, IList? bottom)
    {
        _syncing = true;
        try
        {
            _source.SetPinnedItems(top?.OfType<object>() ?? _source.PinnedTopItems.ToArray(),
                bottom?.OfType<object>() ?? _source.PinnedBottomItems.ToArray());
        }
        finally { _syncing = false; }
    }

    private void WriteLists()
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            Write(_top, _source.PinnedTopItems);
            Write(_bottom, _source.PinnedBottomItems);
        }
        finally { _syncing = false; }
    }

    /// <summary>Makes <paramref name="list"/> equal to <paramref name="items"/>, touching only what differs.</summary>
    private static void Write(IList? list, IReadOnlyList<object> items)
    {
        if (list == null || list.IsReadOnly || list.IsFixedSize) return;
        for (int i = 0; i < items.Count; i++)
        {
            int at = i;
            while (at < list.Count && !ReferenceEquals(list[at], items[i])) at++;
            if (at == i && at < list.Count) continue;
            if (at < list.Count) list.RemoveAt(at);
            list.Insert(i, items[i]);
        }
        while (list.Count > items.Count) list.RemoveAt(list.Count - 1);
    }
}
