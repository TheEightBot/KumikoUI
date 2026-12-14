using System.Collections;

namespace KumikoUI.Core.Models;

/// <summary>
/// A read-only set computed from something else: a derived class answers counting, containment and enumeration, and the
/// set comparisons, which nothing needs to be fast, go through a copy.
/// </summary>
internal abstract class LiveSet<T> : IReadOnlySet<T>
{
    public abstract int Count { get; }
    public abstract bool Contains(T item);
    public abstract IEnumerator<T> GetEnumerator();
    protected abstract HashSet<T> ToHashSet();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public bool IsProperSubsetOf(IEnumerable<T> other) => ToHashSet().IsProperSubsetOf(other);
    public bool IsProperSupersetOf(IEnumerable<T> other) => ToHashSet().IsProperSupersetOf(other);
    public bool IsSubsetOf(IEnumerable<T> other) => ToHashSet().IsSubsetOf(other);
    public bool IsSupersetOf(IEnumerable<T> other) => other.All(Contains);
    public bool Overlaps(IEnumerable<T> other) => other.Any(Contains);
    public bool SetEquals(IEnumerable<T> other) => ToHashSet().SetEquals(other);
}

/// <summary>A read-only list that is worked out when it is first read, for event args that are often not looked at.</summary>
internal sealed class LazyList<T>(Func<IReadOnlyList<T>> create) : IReadOnlyList<T>
{
    private Func<IReadOnlyList<T>>? _create = create;
    private IReadOnlyList<T>? _items;

    private IReadOnlyList<T> Items
    {
        get
        {
            if (_items == null)
            {
                _items = _create!();
                _create = null;
            }
            return _items;
        }
    }

    public int Count => Items.Count;
    public T this[int index] => Items[index];
    public IEnumerator<T> GetEnumerator() => Items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
