using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// The identity of an element of a <see cref="KumikoSemanticTree"/>. It comes from the data (a row's item, a column), never
/// from a position, so it stays the same while the view is sorted, filtered, grouped or scrolled.
/// </summary>
/// <remarks>
/// <see cref="Equals(KumikoSemanticId)"/> compares <see cref="Key"/> with <see cref="object.Equals(object, object)"/>. A source
/// whose keys need another rule supplies <see cref="IKumikoElementSource.KeyComparer"/>; key collections of ids with
/// <see cref="KumikoSemanticTree.IdComparer"/>, which applies it.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoSemanticId : IEquatable<KumikoSemanticId>
{
    private readonly bool _hasValue;

    /// <summary>Creates an id.</summary>
    /// <param name="role">The element's role, which keeps a row and its cells apart.</param>
    /// <param name="key">The data the element stands for (a row key, a series, an appointment).</param>
    /// <param name="subKey">A second part, compared by reference (a column).</param>
    /// <param name="index">A number that completes the identity (a point, a day, a band, a button).</param>
    /// <param name="part">The part of a composite source; 0 for a simple source.</param>
    public KumikoSemanticId(KumikoSemanticRole role, object? key = null, object? subKey = null, long index = 0, byte part = 0)
    {
        _hasValue = true;
        Role = role;
        Key = key;
        SubKey = subKey;
        Index = index;
        Part = part;
    }

    /// <summary>The element's role.</summary>
    public KumikoSemanticRole Role { get; }

    /// <summary>The part of a <see cref="KumikoCompositeElementSource"/> the element belongs to; 0 for a simple source.</summary>
    public byte Part { get; }

    /// <summary>The data the element stands for, or null.</summary>
    public object? Key { get; }

    /// <summary>The second part of the identity, compared by reference, or null.</summary>
    public object? SubKey { get; }

    /// <summary>The number that completes the identity.</summary>
    public long Index { get; }

    /// <summary>Whether this is the default id, which stands for no element.</summary>
    public bool IsEmpty => !_hasValue;

    /// <summary>The same id in another part of a composite source. An empty id stays empty.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The id.</returns>
    public KumikoSemanticId WithPart(byte part) =>
        IsEmpty || part == Part ? this : new KumikoSemanticId(Role, Key, SubKey, Index, part);

    /// <inheritdoc/>
    public bool Equals(KumikoSemanticId other) => SameShape(this, other) && Equals(Key, other.Key);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is KumikoSemanticId other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => IsEmpty ? 0 : HashCode.Combine(ShapeHash(this), Key);

    /// <summary>Whether two ids are equal.</summary>
    /// <param name="left">The first id.</param>
    /// <param name="right">The second id.</param>
    public static bool operator ==(KumikoSemanticId left, KumikoSemanticId right) => left.Equals(right);

    /// <summary>Whether two ids differ.</summary>
    /// <param name="left">The first id.</param>
    /// <param name="right">The second id.</param>
    public static bool operator !=(KumikoSemanticId left, KumikoSemanticId right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString() => IsEmpty
        ? "(empty)"
        : $"{Role}({Part}; {Key}; {SubKey}; {Index})";

    private static bool SameShape(in KumikoSemanticId a, in KumikoSemanticId b) =>
        a._hasValue == b._hasValue && a.Role == b.Role && a.Part == b.Part && a.Index == b.Index &&
        ReferenceEquals(a.SubKey, b.SubKey);

    private static int ShapeHash(in KumikoSemanticId id) =>
        HashCode.Combine((int)id.Role, id.Part, id.Index, id.SubKey is null ? 0 : RuntimeHelpers.GetHashCode(id.SubKey));

    /// <summary>Compares ids with a source's rule for keys.</summary>
    internal sealed class Comparer(IEqualityComparer<object>? keys) : IEqualityComparer<KumikoSemanticId>
    {
        private readonly IEqualityComparer<object> _keys = keys ?? EqualityComparer<object>.Default;

        public bool Equals(KumikoSemanticId x, KumikoSemanticId y) =>
            SameShape(x, y) &&
            (ReferenceEquals(x.Key, y.Key) || (x.Key is not null && y.Key is not null && _keys.Equals(x.Key, y.Key)));

        public int GetHashCode(KumikoSemanticId id) =>
            id.IsEmpty ? 0 : HashCode.Combine(ShapeHash(id), id.Key is null ? 0 : _keys.GetHashCode(id.Key));
    }
}
