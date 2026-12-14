using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// Joins several sources into one: a parent source, and child sources whose roots appear under elements of the parent (a chart
/// and its data table, the two panes of a split control). Each child's ids get their own
/// <see cref="KumikoSemanticId.Part"/>, so equal keys in two sources stay apart.
/// </summary>
/// <remarks>
/// All sources share the control's coordinates. The focus is the parent's, unless the parent's focused element is one a child is
/// mounted at, which hands the focus to that child; a parent without a focus leaves it to the first child that has one. A
/// composite can itself be mounted in another.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoCompositeElementSource : IKumikoElementSource
{
    private readonly IKumikoElementSource _parent;
    private readonly List<Mounted> _mounts = [];

    // Outer part -> the source it belongs to and the part it has there. Part 0 is the parent's part 0. The parts of a removed
    // child stay: its ids must keep their hash code while a tree still holds them, and never name an element of another child.
    private readonly List<Part> _parts = [];
    private IKumikoSemanticSink? _sink;

    /// <summary>Creates a composite with the given parent.</summary>
    /// <param name="parent">The source that supplies the root.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parent"/> is null.</exception>
    public KumikoCompositeElementSource(IKumikoElementSource parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        _parent = parent;
        _parts.Add(new Part(parent, 0, IsRemoved: false));
        IdComparer = new PartComparer(this);
    }

    /// <summary>Compares ids with the key rule of the source each belongs to.</summary>
    internal IEqualityComparer<KumikoSemanticId> IdComparer { get; }

    /// <inheritdoc/>
    public KumikoSemanticId Root => Outer(_parent, _parent.Root);

    /// <inheritdoc/>
    public KumikoSemanticId Focused
    {
        get
        {
            var focused = Outer(_parent, _parent.Focused);
            foreach (var mount in _mounts)
            {
                if (!focused.IsEmpty && !IdComparer.Equals(mount.At, focused)) continue;
                var child = Outer(mount.Source, mount.Source.Focused);
                if (!child.IsEmpty) return child;
            }
            return focused;
        }
    }

    /// <inheritdoc/>
    /// <remarks>The parent's comparer. A <see cref="KumikoSemanticTree"/> compares each id with the comparer of its own source.</remarks>
    public IEqualityComparer<object>? KeyComparer => _parent.KeyComparer;

    /// <summary>Shows <paramref name="child"/> under an element of this composite, after the element's own children.</summary>
    /// <param name="at">The element, as this composite names it.</param>
    /// <param name="child">The source to add. A source can be mounted once.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="at"/> is empty, or the child is already part of this composite.</exception>
    public void Mount(in KumikoSemanticId at, IKumikoElementSource child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (at.IsEmpty) throw new ArgumentException("A source is mounted at an element.", nameof(at));
        if (ReferenceEquals(child, _parent) || Find(child) is not null)
            throw new ArgumentException("The source is already part of this composite.", nameof(child));

        var mount = new Mounted(this, at, child);
        _mounts.Add(mount);
        PartOf(child, 0); // the first part of a child is its own, whatever is asked first
        if (_sink is null) return;
        child.Attach(mount);
        Invalidated(at);
    }

    /// <summary>Removes a source added with <see cref="Mount"/> and detaches it.</summary>
    /// <param name="child">The source.</param>
    /// <returns>False when it is not mounted.</returns>
    public bool Unmount(IKumikoElementSource child)
    {
        if (Find(child) is not { } mount) return false;
        _mounts.Remove(mount);
        for (int i = 0; i < _parts.Count; i++)
            if (ReferenceEquals(_parts[i].Source, child)) _parts[i] = _parts[i] with { IsRemoved = true };
        if (_sink is null) return true;
        child.Attach(null);
        Invalidated(mount.At);
        return true;
    }

    /// <inheritdoc/>
    public void Attach(IKumikoSemanticSink? sink)
    {
        _sink = sink;
        _parent.Attach(sink is null ? null : new Mounted(this, default, _parent));
        foreach (var mount in _mounts) mount.Source.Attach(sink is null ? null : mount);
    }

    /// <inheritdoc/>
    public void Poll()
    {
        _parent.Poll();
        for (int i = 0; i < _mounts.Count; i++) _mounts[i].Source.Poll();
    }

    /// <inheritdoc/>
    public bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node)
    {
        if (SourceOf(id, out var inner) is not { } source || !source.TryGetNode(inner, out node))
        {
            node = default;
            return false;
        }

        var parent = Outer(source, node.Parent);
        if (parent.IsEmpty && Find(source) is { } mount) parent = mount.At;
        node = node with
        {
            Id = id,
            Parent = parent,
            Controls = Outer(source, node.Controls),
            LabeledBy = Outer(source, node.LabeledBy),
            Alternative = Outer(source, node.Alternative),
        };
        return true;
    }

    /// <inheritdoc/>
    public void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        int start = buffer.Count;
        if (SourceOf(parent, out var inner) is { } source)
        {
            source.GetChildren(inner, buffer);
            ToOuter(source, buffer, start);
        }
        foreach (var mount in _mounts)
            if (IdComparer.Equals(mount.At, parent)) buffer.Add(Outer(mount.Source, mount.Source.Root));
    }

    /// <inheritdoc/>
    public bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info)
    {
        if (SourceOf(container, out var inner) is { } source) return source.TryGetCollection(inner, out info);
        info = default;
        return false;
    }

    /// <inheritdoc/>
    public KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column) =>
        SourceOf(container, out var inner) is { } source ? Outer(source, source.GetItem(inner, row, column)) : default;

    /// <inheritdoc/>
    public void GetSelection(in KumikoSemanticId container, int maximum, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (SourceOf(container, out var inner) is not { } source) return;
        int start = buffer.Count;
        source.GetSelection(inner, maximum, buffer);
        ToOuter(source, buffer, start);
    }

    /// <inheritdoc/>
    public void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (SourceOf(item, out var inner) is not { } source) return;
        int start = buffer.Count;
        source.GetHeaders(inner, axis, buffer);
        ToOuter(source, buffer, start);
    }

    /// <inheritdoc/>
    public void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer)
    {
        if (SourceOf(id, out var inner) is { } source) source.GetCustomActions(inner, buffer);
    }

    /// <inheritdoc/>
    /// <remarks>Children first, the last mounted on top, then the parent.</remarks>
    public KumikoSemanticId HitTest(float x, float y)
    {
        for (int i = _mounts.Count - 1; i >= 0; i--)
        {
            var hit = _mounts[i].Source.HitTest(x, y);
            if (!hit.IsEmpty) return Outer(_mounts[i].Source, hit);
        }
        return Outer(_parent, _parent.HitTest(x, y));
    }

    /// <inheritdoc/>
    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args) =>
        SourceOf(id, out var inner) is { } source && source.Perform(inner, action, args);

    private void Invalidated(in KumikoSemanticId at) =>
        _sink?.Invalidate(new KumikoSemanticsChange(KumikoSemanticsChangeKind.Structure, at));

    private Mounted? Find(IKumikoElementSource source)
    {
        foreach (var mount in _mounts)
            if (ReferenceEquals(mount.Source, source)) return mount;
        return null;
    }

    private IKumikoElementSource? SourceOf(in KumikoSemanticId id, out KumikoSemanticId inner)
    {
        if (id.IsEmpty || id.Part >= _parts.Count || _parts[id.Part].IsRemoved)
        {
            inner = default;
            return null;
        }
        inner = id.WithPart(_parts[id.Part].InnerPart);
        return _parts[id.Part].Source;
    }

    private KumikoSemanticId Outer(IKumikoElementSource source, in KumikoSemanticId inner) =>
        inner.IsEmpty ? default : inner.WithPart(PartOf(source, inner.Part));

    private void ToOuter(IKumikoElementSource source, List<KumikoSemanticId> buffer, int start)
    {
        for (int i = start; i < buffer.Count; i++) buffer[i] = Outer(source, buffer[i]);
    }

    private byte PartOf(IKumikoElementSource source, byte inner)
    {
        for (int i = 0; i < _parts.Count; i++)
            if (_parts[i].InnerPart == inner && !_parts[i].IsRemoved && ReferenceEquals(_parts[i].Source, source)) return (byte)i;
        if (_parts.Count > byte.MaxValue)
            throw new InvalidOperationException("A composite source has at most 255 parts over its lifetime.");
        _parts.Add(new Part(source, inner, IsRemoved: false));
        return (byte)(_parts.Count - 1);
    }

    private readonly record struct Part(IKumikoElementSource Source, byte InnerPart, bool IsRemoved);

    /// <summary>A child, and the sink it reports to: its changes carry the composite's ids.</summary>
    private sealed class Mounted(KumikoCompositeElementSource owner, KumikoSemanticId at, IKumikoElementSource source)
        : IKumikoSemanticSink
    {
        public KumikoSemanticId At { get; } = at;

        public IKumikoElementSource Source { get; } = source;

        public void Invalidate(in KumikoSemanticsChange change)
        {
            // The whole control, for a child, is its root
            var node = change.Node.IsEmpty && !At.IsEmpty ? Source.Root : change.Node;
            owner._sink?.Invalidate(new KumikoSemanticsChange(change.Kind, owner.Outer(Source, node), change.Origin,
                change.FirstIndex, change.LastIndex));
        }

        public void Announce(string message, KumikoAnnouncementPriority priority) => owner._sink?.Announce(message, priority);
    }

    private sealed class PartComparer(KumikoCompositeElementSource owner) : IEqualityComparer<KumikoSemanticId>
    {
        private readonly Dictionary<IKumikoElementSource, IEqualityComparer<KumikoSemanticId>> _comparers =
            new(ReferenceEqualityComparer.Instance);

        public bool Equals(KumikoSemanticId x, KumikoSemanticId y) => x.Part == y.Part && For(x).Equals(x, y);

        public int GetHashCode(KumikoSemanticId id) => For(id).GetHashCode(id);

        private IEqualityComparer<KumikoSemanticId> For(in KumikoSemanticId id)
        {
            if (id.Part >= owner._parts.Count) return EqualityComparer<KumikoSemanticId>.Default;
            var source = owner._parts[id.Part].Source;
            if (_comparers.TryGetValue(source, out var comparer)) return comparer;
            comparer = source is KumikoCompositeElementSource nested
                ? new Nested(owner, nested)
                : new KumikoSemanticId.Comparer(source.KeyComparer);
            _comparers.Add(source, comparer);
            return comparer;
        }

        /// <summary>Compares ids of a nested composite, which knows them by its own parts.</summary>
        private sealed class Nested(KumikoCompositeElementSource owner, KumikoCompositeElementSource nested)
            : IEqualityComparer<KumikoSemanticId>
        {
            public bool Equals(KumikoSemanticId x, KumikoSemanticId y) => nested.IdComparer.Equals(Inner(x), Inner(y));

            public int GetHashCode(KumikoSemanticId id) => nested.IdComparer.GetHashCode(Inner(id));

            private KumikoSemanticId Inner(in KumikoSemanticId id) => id.WithPart(owner._parts[id.Part].InnerPart);
        }
    }
}
