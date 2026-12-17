using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// Describes how a <see cref="KumikoHierarchySource"/> finds the parent-child relations between items:
/// either through a child-collection accessor (<see cref="FromChildren(Func{object, IEnumerable})"/>) or
/// through an id and a parent id on every item of a flat list
/// (<see cref="FromParentId(Func{object, object}, Func{object, object})"/>).
/// </summary>
/// <remarks>
/// The selectors are called while the hierarchy is built, which can be on a worker thread
/// (<see cref="KumikoHierarchySource.RefreshAsync"/>). They must only read the items.
/// <para>
/// The <c>...Property</c> factories read the named properties through <see cref="KumikoAccessorRegistry"/>,
/// so a type marked <see cref="KumikoGridItemAttribute"/> uses its source-generated accessors and works
/// under Native AOT and full trimming without reflection.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public abstract class KumikoHierarchyBinding
{
    private protected KumikoHierarchyBinding()
    {
    }

    /// <summary>How this binding finds the children of an item.</summary>
    public abstract KumikoHierarchyShape Shape { get; }

    /// <summary>
    /// The key that identifies <paramref name="item"/> in expansion state and lookups: the item itself
    /// (by reference) for a child-collection binding, the item's id for a parent-id binding.
    /// </summary>
    internal abstract object GetKey(object item);

    /// <summary>
    /// The property paths the binding reads (empty for delegates): a change of one of them can move an item, which a
    /// hosted source has to follow.
    /// </summary>
    internal IReadOnlyList<string> ReadPaths { get; init; } = Array.Empty<string>();

    /// <summary>Compares the keys returned by <see cref="GetKey"/>.</summary>
    internal abstract IEqualityComparer<object> KeyComparer { get; }

    /// <summary>
    /// A binding in which the items source holds the roots and <paramref name="childrenSelector"/> returns
    /// the children of an item, or null when it has none. A child collection that implements
    /// <see cref="System.Collections.Specialized.INotifyCollectionChanged"/> is observed, and its changes
    /// update only the affected subtree.
    /// </summary>
    /// <param name="childrenSelector">Returns the children of an item; must only read.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="childrenSelector"/> is null.</exception>
    public static KumikoHierarchyBinding FromChildren(Func<object, IEnumerable?> childrenSelector)
    {
        ArgumentNullException.ThrowIfNull(childrenSelector);
        return new ChildCollectionBinding(childrenSelector);
    }

    /// <summary>
    /// A child-collection binding that reads the children from the property named
    /// <paramref name="propertyName"/> (a path such as <c>"Children"</c> or <c>"Details.Lines"</c>) through
    /// <see cref="KumikoAccessorRegistry"/>. A value that is not an <see cref="IEnumerable"/>, or is a string,
    /// counts as no children.
    /// </summary>
    /// <param name="propertyName">The property path of the child collection.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is null or empty.</exception>
    public static KumikoHierarchyBinding FromChildrenProperty(string propertyName)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        return new ChildCollectionBinding(item =>
            KumikoAccessorRegistry.GetPath(item.GetType(), propertyName).GetValue(item) is IEnumerable children
            and not string
                ? children
                : null)
        {
            ReadPaths = [propertyName],
        };
    }

    /// <summary>
    /// A binding over a flat list in which <paramref name="idSelector"/> returns an item's id and
    /// <paramref name="parentIdSelector"/> the id of its parent, or null for a root. Ids are compared with
    /// <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <param name="idSelector">Returns the id of an item; must only read.</param>
    /// <param name="parentIdSelector">Returns the id of an item's parent, or null; must only read.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentNullException">A selector is null.</exception>
    public static KumikoHierarchyBinding FromParentId(Func<object, object?> idSelector, Func<object, object?> parentIdSelector) =>
        FromParentId(idSelector, parentIdSelector, null);

    /// <summary>
    /// A binding over a flat list in which <paramref name="idSelector"/> returns an item's id and
    /// <paramref name="parentIdSelector"/> the id of its parent, or null for a root.
    /// </summary>
    /// <remarks>
    /// An item whose parent id matches no item (an orphan), and one item of every parent cycle, become
    /// roots and are reported in <see cref="KumikoHierarchySource.Issues"/>. When two items share an id, the
    /// first one in the list owns it and the second is reported.
    /// </remarks>
    /// <param name="idSelector">Returns the id of an item; must only read.</param>
    /// <param name="parentIdSelector">Returns the id of an item's parent, or null; must only read.</param>
    /// <param name="idComparer">Compares ids, or null for <see cref="EqualityComparer{T}.Default"/>.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentNullException">A selector is null.</exception>
    public static KumikoHierarchyBinding FromParentId(
        Func<object, object?> idSelector,
        Func<object, object?> parentIdSelector,
        IEqualityComparer<object>? idComparer)
    {
        ArgumentNullException.ThrowIfNull(idSelector);
        ArgumentNullException.ThrowIfNull(parentIdSelector);
        return new ParentIdBinding(idSelector, parentIdSelector, idComparer ?? EqualityComparer<object>.Default);
    }

    /// <summary>
    /// A parent-id binding that reads the id and the parent id from the properties named
    /// <paramref name="idPropertyName"/> and <paramref name="parentIdPropertyName"/> through
    /// <see cref="KumikoAccessorRegistry"/>. Ids are compared with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <param name="idPropertyName">The property path of the id.</param>
    /// <param name="parentIdPropertyName">The property path of the parent id.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentException">A property name is null or empty.</exception>
    public static KumikoHierarchyBinding FromParentIdProperties(string idPropertyName, string parentIdPropertyName) =>
        FromParentIdProperties(idPropertyName, parentIdPropertyName, null);

    /// <summary>
    /// A parent-id binding that reads the id and the parent id from the properties named
    /// <paramref name="idPropertyName"/> and <paramref name="parentIdPropertyName"/> through
    /// <see cref="KumikoAccessorRegistry"/>.
    /// </summary>
    /// <param name="idPropertyName">The property path of the id.</param>
    /// <param name="parentIdPropertyName">The property path of the parent id.</param>
    /// <param name="idComparer">Compares ids, or null for <see cref="EqualityComparer{T}.Default"/>.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentException">A property name is null or empty.</exception>
    public static KumikoHierarchyBinding FromParentIdProperties(
        string idPropertyName,
        string parentIdPropertyName,
        IEqualityComparer<object>? idComparer)
    {
        ArgumentException.ThrowIfNullOrEmpty(idPropertyName);
        ArgumentException.ThrowIfNullOrEmpty(parentIdPropertyName);
        return new ParentIdBinding(
            item => KumikoAccessorRegistry.GetPath(item.GetType(), idPropertyName).GetValue(item),
            item => KumikoAccessorRegistry.GetPath(item.GetType(), parentIdPropertyName).GetValue(item),
            idComparer ?? EqualityComparer<object>.Default)
        {
            ReadPaths = [idPropertyName, parentIdPropertyName],
        };
    }
}

/// <summary>Children come from a collection on each item; items are keyed by reference.</summary>
internal sealed class ChildCollectionBinding(Func<object, IEnumerable?> childrenSelector) : KumikoHierarchyBinding
{
    public override KumikoHierarchyShape Shape => KumikoHierarchyShape.ChildCollection;

    public IEnumerable? GetChildren(object item) => childrenSelector(item);

    internal override object GetKey(object item) => item;

    internal override IEqualityComparer<object> KeyComparer => ReferenceEqualityComparer.Instance;
}

/// <summary>Every item names its parent's id; items are keyed by id (by reference when the id is null).</summary>
internal sealed class ParentIdBinding : KumikoHierarchyBinding
{
    private readonly Func<object, object?> _idSelector;
    private readonly Func<object, object?> _parentIdSelector;

    public ParentIdBinding(Func<object, object?> idSelector, Func<object, object?> parentIdSelector, IEqualityComparer<object> idComparer)
    {
        _idSelector = idSelector;
        _parentIdSelector = parentIdSelector;
        KeyComparer = new KeyComparerImpl(idComparer);
    }

    public override KumikoHierarchyShape Shape => KumikoHierarchyShape.ParentId;

    public object? GetId(object item) => _idSelector(item);

    public object? GetParentId(object item) => _parentIdSelector(item);

    internal override object GetKey(object item) => _idSelector(item) ?? new ItemKey(item);

    internal override IEqualityComparer<object> KeyComparer { get; }

    /// <summary>The key of an item without an id: the item itself, compared by reference.</summary>
    private sealed class ItemKey(object item)
    {
        public object Item { get; } = item;

        public override bool Equals(object? obj) => obj is ItemKey other && ReferenceEquals(other.Item, Item);

        public override int GetHashCode() => RuntimeHelpers.GetHashCode(Item);
    }

    private sealed class KeyComparerImpl(IEqualityComparer<object> ids) : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) => (x, y) switch
        {
            (ItemKey a, ItemKey b) => a.Equals(b),
            (ItemKey, _) or (_, ItemKey) => false,
            (null, null) => true,
            (null, _) or (_, null) => false,
            _ => ids.Equals(x, y),
        };

        public int GetHashCode(object obj) => obj is ItemKey key ? key.GetHashCode() : ids.GetHashCode(obj);
    }
}
