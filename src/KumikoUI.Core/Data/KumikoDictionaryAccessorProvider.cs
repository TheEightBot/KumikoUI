using System.Collections;

namespace KumikoUI.Core.Data;

/// <summary>
/// Reads and writes the entries of dictionary rows by key, so rows held as <c>Dictionary&lt;string, object?&gt;</c>,
/// <see cref="System.Dynamic.ExpandoObject"/> or another string-keyed dictionary bind with no app code. Built in:
/// <see cref="KumikoAccessorRegistry"/> consults it after the providers an app registers and before reflection, while
/// <see cref="KumikoAccessorRegistry.IsDictionaryRowAccessSupported"/> is true.
/// </summary>
/// <remarks>
/// <para>Row types are recognized, in this order, by the interface they implement:</para>
/// <list type="number">
/// <item><see cref="IDictionary{TKey, TValue}"/> of <see cref="string"/> to <see cref="object"/> (which covers
/// <see cref="Dictionary{TKey, TValue}"/>, <see cref="System.Dynamic.ExpandoObject"/> and the concurrent and sorted
/// dictionaries): read and write;</item>
/// <item><see cref="IReadOnlyDictionary{TKey, TValue}"/> of <see cref="string"/> to <see cref="object"/>: read only;</item>
/// <item>the non-generic <see cref="IDictionary"/> with string keys (such as <see cref="Hashtable"/>, or a
/// <c>Dictionary&lt;string, int&gt;</c> whose values are boxed): read and write.</item>
/// </list>
/// <para>A key is matched exactly first, then by an <see cref="StringComparison.OrdinalIgnoreCase"/> scan of the
/// row's keys, so <c>PropertyName="name"</c> finds the key <c>"Name"</c>. A missing key reads as null; writing it adds
/// the key. Accessors report <see cref="object"/> as their type: set <see cref="Models.KumikoColumn.ValueType"/> to
/// choose what edited text converts to, otherwise it converts to the type of the cell's current value.</para>
/// <para>A dotted path such as <c>"Address.City"</c> reads through a nested dictionary. A key that itself contains a
/// dot cannot be named in a path; read it with <see cref="Models.KumikoColumn.ValueAccessor"/> instead. Plain dictionaries
/// raise no change notifications: after changing a row outside the grid, call
/// <see cref="Models.KumikoSource.Refresh"/>. <see cref="System.Dynamic.ExpandoObject"/> raises
/// <see cref="System.ComponentModel.INotifyPropertyChanged.PropertyChanged"/>, so its cells update by themselves.</para>
/// <para>The provider uses only interface casts and delegates: no reflection and no dynamic code, so it works under
/// Native AOT and full trimming.</para>
/// </remarks>
public sealed class KumikoDictionaryAccessorProvider : IKumikoAccessorProvider
{
    internal KumikoDictionaryAccessorProvider()
    {
    }

    /// <summary>The provider the registry uses.</summary>
    public static KumikoDictionaryAccessorProvider Instance { get; } = new();

    /// <summary>
    /// Returns an accessor for the entry <paramref name="propertyName"/> when <paramref name="itemType"/> is one of the
    /// dictionary types described in the remarks of <see cref="KumikoDictionaryAccessorProvider"/>, otherwise null.
    /// </summary>
    public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(propertyName);

        string name = propertyName;
        if (typeof(IDictionary<string, object?>).IsAssignableFrom(itemType))
        {
            return new KumikoPropertyAccessor(name, typeof(object),
                item => GetEntry((IDictionary<string, object?>)item, name),
                (item, value) => SetEntry((IDictionary<string, object?>)item, name, value));
        }

        if (typeof(IReadOnlyDictionary<string, object?>).IsAssignableFrom(itemType))
        {
            return new KumikoPropertyAccessor(name, typeof(object),
                item => GetEntry((IReadOnlyDictionary<string, object?>)item, name),
                setter: null);
        }

        if (typeof(IDictionary).IsAssignableFrom(itemType))
        {
            return new KumikoPropertyAccessor(name, typeof(object),
                item => GetEntry((IDictionary)item, name),
                (item, value) => SetEntry((IDictionary)item, name, value));
        }

        return null;
    }

    /// <summary>Whether rows of <paramref name="itemType"/> are dictionaries this provider reads.</summary>
    internal static bool Handles(Type itemType) =>
        typeof(IDictionary<string, object?>).IsAssignableFrom(itemType)
        || typeof(IReadOnlyDictionary<string, object?>).IsAssignableFrom(itemType)
        || typeof(IDictionary).IsAssignableFrom(itemType);

    /// <summary>
    /// The keys and values of a dictionary row in the dictionary's own order, or false when <paramref name="row"/> is
    /// not one this provider reads. Used to discover columns; allocates.
    /// </summary>
    internal static bool TryGetEntries(object row, out IEnumerable<KeyValuePair<string, object?>> entries)
    {
        switch (row)
        {
            case IDictionary<string, object?> generic:
                entries = generic;
                return true;
            case IReadOnlyDictionary<string, object?> readOnly:
                entries = readOnly;
                return true;
            case IDictionary dictionary:
                entries = NonGenericEntries(dictionary);
                return true;
            default:
                entries = Array.Empty<KeyValuePair<string, object?>>();
                return false;
        }
    }

    private static IEnumerable<KeyValuePair<string, object?>> NonGenericEntries(IDictionary dictionary)
    {
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key is string key)
                yield return new KeyValuePair<string, object?>(key, entry.Value);
        }
    }

    // ── IDictionary<string, object?> ─────────────────────────────

    private static object? GetEntry(IDictionary<string, object?> dictionary, string name)
    {
        if (dictionary.TryGetValue(name, out var value)) return value;
        return FindKey(dictionary, name) is { } key && dictionary.TryGetValue(key, out value) ? value : null;
    }

    private static void SetEntry(IDictionary<string, object?> dictionary, string name, object? value)
    {
        string key = dictionary.ContainsKey(name) ? name : FindKey(dictionary, name) ?? name;
        dictionary[key] = value;
    }

    private static string? FindKey(IDictionary<string, object?> dictionary, string name)
    {
        if (dictionary is Dictionary<string, object?> concrete)
        {
            // An ignore-case comparer already matched on the first lookup. The key collection is cached by the
            // dictionary and its enumerator is a struct: the scan allocates nothing.
            if (IsIgnoreCase(concrete.Comparer)) return null;
            foreach (string key in concrete.Keys)
            {
                if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return key;
            }
            return null;
        }

        foreach (var pair in dictionary)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)) return pair.Key;
        }
        return null;
    }

    // ── IReadOnlyDictionary<string, object?> ─────────────────────

    private static object? GetEntry(IReadOnlyDictionary<string, object?> dictionary, string name)
    {
        if (dictionary.TryGetValue(name, out var value)) return value;
        foreach (var pair in dictionary)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        }
        return null;
    }

    // ── IDictionary ──────────────────────────────────────────────

    private static object? GetEntry(IDictionary dictionary, string name)
    {
        if (dictionary.Contains(name)) return dictionary[name];
        return FindKey(dictionary, name) is { } key ? dictionary[key] : null;
    }

    private static void SetEntry(IDictionary dictionary, string name, object? value)
    {
        string key = dictionary.Contains(name) ? name : FindKey(dictionary, name) ?? name;
        dictionary[key] = value;
    }

    private static string? FindKey(IDictionary dictionary, string name)
    {
        foreach (object key in dictionary.Keys)
        {
            if (key is string text && string.Equals(text, name, StringComparison.OrdinalIgnoreCase)) return text;
        }
        return null;
    }

    private static bool IsIgnoreCase(IEqualityComparer<string> comparer) =>
        ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase)
        || ReferenceEquals(comparer, StringComparer.InvariantCultureIgnoreCase)
        || ReferenceEquals(comparer, StringComparer.CurrentCultureIgnoreCase);
}
