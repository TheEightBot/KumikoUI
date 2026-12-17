using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// The accessibility tree of one control: a host adapter reads it, and an <see cref="IKumikoElementSource"/> fills it. The tree
/// gives realized elements integer handles, merges changes and publishes them after a frame, and passes everything else through
/// to the source.
/// </summary>
/// <remarks>
/// A host creates the tree when the platform first asks for accessibility, so a control nobody inspects has none. UI thread only.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoSemanticTree : IDisposable
{
    // Structure and bounds that follow the viewport are expensive for a platform to re-read: at most one publish per interval
    private static readonly TimeSpan s_viewportInterval = TimeSpan.FromMilliseconds(100);

    private const KumikoSemanticsChangeKind ThrottledKinds =
        KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds;

    // More distinct changes than this in one flush are published as a change of the whole control
    private const int MaxPendingChanges = 32;
    private const int MinSweepThreshold = 1024;

    private readonly TimeProvider _time;
    private readonly Sink _sink;
    private readonly Dictionary<KumikoSemanticId, HandleEntry> _handles;
    private readonly Dictionary<int, KumikoSemanticId> _ids = [];
    private readonly List<List<KumikoSemanticId>> _walkBuffers = [];
    private List<KumikoSemanticsChange> _pending = [];
    private List<KumikoSemanticsChange> _publishing = [];
    private long _lastViewportPublish;
    private bool _publishedViewport;
    private bool _flushing;
    private bool _sweepNeeded;
    private bool _hasListeners;
    private bool _disposed;
    private int _nextHandle = 1;
    private int _generation;
    private int _sweepThreshold = MinSweepThreshold;

    /// <summary>Creates the tree and attaches <paramref name="source"/> to it.</summary>
    /// <param name="source">The control's elements.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public KumikoSemanticTree(IKumikoElementSource source)
        : this(source, TimeProvider.System)
    {
    }

    internal KumikoSemanticTree(IKumikoElementSource source, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        _time = time;
        IdComparer = source is KumikoCompositeElementSource composite
            ? composite.IdComparer
            : new KumikoSemanticId.Comparer(source.KeyComparer);
        _handles = new Dictionary<KumikoSemanticId, HandleEntry>(IdComparer);
        _sink = new Sink(this);
        source.Attach(_sink);
    }

    /// <summary>The control's elements.</summary>
    public IKumikoElementSource Source { get; }

    /// <summary>The control's root element.</summary>
    public KumikoSemanticId Root => Source.Root;

    /// <summary>The control's single focus point, or empty. It is always realized.</summary>
    public KumikoSemanticId Focused => Source.Focused;

    /// <summary>Counts the published <see cref="KumikoSemanticsChangeKind.Structure"/> changes.</summary>
    public int Version { get; private set; }

    /// <summary>Compares ids of this tree, with the source's rule for keys. Use it for collections keyed by id.</summary>
    public IEqualityComparer<KumikoSemanticId> IdComparer { get; }

    /// <summary>
    /// Whether an assistive technology listens; the adapter sets it from its platform's signal. While false nothing is polled,
    /// recorded or published. When it becomes true the next flush publishes a change of the whole control, so a platform that
    /// kept elements from an earlier session reads them again.
    /// </summary>
    public bool HasListeners
    {
        get => _hasListeners;
        set
        {
            if (_hasListeners == value || _disposed) return;
            _hasListeners = value;
            _pending.Clear();
            _publishedViewport = false;
            if (value)
                Record(new KumikoSemanticsChange(KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds));
        }
    }

    /// <summary>
    /// How long until <see cref="Flush"/> has something to publish: null when nothing waits, zero when a change waits for the
    /// next flush, and longer while changes that follow a scroll are held back. A host that draws no further frame flushes again
    /// after this delay, so the last position of a scroll is always published.
    /// </summary>
    public TimeSpan? PendingFlushDelay
    {
        get
        {
            if (_pending.Count == 0) return null;
            foreach (ref readonly var change in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_pending))
                if (change.Origin != KumikoChangeOrigin.Viewport || (change.Kind & ~ThrottledKinds) != 0) return TimeSpan.Zero;
            return ViewportDelay();
        }
    }

    /// <summary>Raised by <see cref="Flush"/> for each merged change, changes of structure first and a move of the focus last.</summary>
    public event KumikoSemanticsChangedHandler? Changed;

    /// <summary>Raised when the control has a message for the user.</summary>
    public event KumikoAnnouncementHandler? Announcement;

    /// <summary>Describes an element, realized or not.</summary>
    /// <param name="id">The element.</param>
    /// <param name="node">The element as it is now.</param>
    /// <returns>False when the element does not exist (any more).</returns>
    public bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node)
    {
        if (!id.IsEmpty && !_disposed) return Source.TryGetNode(id, out node);
        node = default;
        return false;
    }

    /// <summary>Adds the realized children of an element to <paramref name="buffer"/>, in reading order.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="buffer">Receives the ids; it is not cleared.</param>
    public void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!parent.IsEmpty && !_disposed) Source.GetChildren(parent, buffer);
    }

    /// <summary>Describes a container's size.</summary>
    /// <param name="container">The container.</param>
    /// <param name="info">Its size and kind.</param>
    /// <returns>False when the element is not a container with rows or items.</returns>
    public bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info)
    {
        if (!container.IsEmpty && !_disposed) return Source.TryGetCollection(container, out info);
        info = default;
        return false;
    }

    /// <summary>The element at a row and column of a container, realized or not.</summary>
    /// <param name="container">The container.</param>
    /// <param name="row">The 0-based row, header rows included.</param>
    /// <param name="column">The 0-based column, or -1 for the row itself.</param>
    /// <returns>The element, or an empty id when the position is out of range.</returns>
    public KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column) =>
        container.IsEmpty || _disposed ? default : Source.GetItem(container, row, column);

    /// <summary>Adds the selected items of a container to <paramref name="buffer"/>, in reading order, realized or not.</summary>
    /// <param name="container">The container.</param>
    /// <param name="maximum">How many ids to add at most; <see cref="KumikoCollectionInfo.SelectedCount"/> is the total.</param>
    /// <param name="buffer">Receives the ids; it is not cleared.</param>
    public void GetSelection(in KumikoSemanticId container, int maximum, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!container.IsEmpty && !_disposed) Source.GetSelection(container, maximum, buffer);
    }

    /// <summary>Adds the headers that describe an element to <paramref name="buffer"/>.</summary>
    /// <param name="item">The element.</param>
    /// <param name="axis">Row or column headers.</param>
    /// <param name="buffer">Receives the ids; it is not cleared.</param>
    public void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!item.IsEmpty && !_disposed) Source.GetHeaders(item, axis, buffer);
    }

    /// <summary>Adds the actions of an element that are not in <see cref="KumikoSemanticActions"/> to <paramref name="buffer"/>.</summary>
    /// <param name="id">The element.</param>
    /// <param name="buffer">Receives the actions; it is not cleared.</param>
    public void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!id.IsEmpty && !_disposed) Source.GetCustomActions(id, buffer);
    }

    /// <summary>The deepest element at a point.</summary>
    /// <param name="x">Device-independent pixels from the control's left edge.</param>
    /// <param name="y">Device-independent pixels from the control's top edge.</param>
    /// <returns>The element, or an empty id when the point is outside the control.</returns>
    public KumikoSemanticId HitTest(float x, float y) => _disposed ? default : Source.HitTest(x, y);

    /// <summary>Runs an action on an element the way the keyboard or a pointer would.</summary>
    /// <param name="id">The element.</param>
    /// <param name="action">Exactly one action.</param>
    /// <param name="args">The action's arguments; an adapter sets <see cref="KumikoSemanticActionArgs.Origin"/>.</param>
    /// <returns>False when the element does not offer the action now, or the control refused it.</returns>
    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args = default) =>
        BitOperations.PopCount((uint)action) == 1 &&
        TryGetNode(id, out var node) && (node.Actions & action) != 0 &&
        Source.Perform(id, action, args);

    /// <summary>
    /// A number for an element, for platforms that need one (a virtual view id, a DOM id). It stays the same while the element
    /// is realized and is never given to another element; an element that leaves and comes back gets a new one.
    /// </summary>
    /// <param name="id">The element.</param>
    /// <returns>A positive number, or 0 for an empty id.</returns>
    public int GetHandle(in KumikoSemanticId id)
    {
        if (id.IsEmpty || _disposed) return 0;
        if (_handles.TryGetValue(id, out var entry)) return entry.Handle;

        // Only elements outside the realized set can pile up here (a platform asking for items by position)
        if (_handles.Count >= _sweepThreshold)
        {
            SweepHandles();
            _sweepThreshold = Math.Max(MinSweepThreshold, _handles.Count * 2);
        }
        int handle = _nextHandle++;
        _handles[id] = new HandleEntry(handle, _generation);
        _ids[handle] = id;
        return handle;
    }

    /// <summary>The element a handle stands for.</summary>
    /// <param name="handle">A number from <see cref="GetHandle"/>.</param>
    /// <param name="id">The element.</param>
    /// <returns>False when the handle was released or never given out.</returns>
    public bool TryGetId(int handle, out KumikoSemanticId id) => _ids.TryGetValue(handle, out id);

    /// <summary>
    /// Publishes the changes since the last flush. The host calls it after a frame, never from inside rendering, and after a
    /// change that draws nothing. Does nothing while <see cref="HasListeners"/> is false.
    /// </summary>
    public void Flush()
    {
        if (_disposed || _flushing) return;
        if (!_hasListeners)
        {
            if (_sweepNeeded) SweepHandles();
            return;
        }

        _flushing = true;
        try
        {
            Source.Poll();
            if (_pending.Count == 0) return;

            (_pending, _publishing) = (_publishing, _pending);
            HoldBackViewportChanges();

            bool structure = false;
            foreach (ref readonly var change in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_publishing))
                structure |= (change.Kind & KumikoSemanticsChangeKind.Structure) != 0;
            if (structure)
            {
                Version++;
                SweepHandles();
            }

            Publish(static kind => (kind & KumikoSemanticsChangeKind.Structure) != 0 && (kind & KumikoSemanticsChangeKind.Focus) == 0);
            Publish(static kind => (kind & (KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Focus)) == 0);
            Publish(static kind => (kind & KumikoSemanticsChangeKind.Focus) != 0);
        }
        finally
        {
            _publishing.Clear();
            _flushing = false;
        }
    }

    /// <summary>Detaches the source and releases every handle.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _hasListeners = false;
        Source.Attach(null);
        _pending.Clear();
        _handles.Clear();
        _ids.Clear();
    }

    private void Publish(Func<KumikoSemanticsChangeKind, bool> include)
    {
        // By index: a handler may stop listening or dispose the tree
        for (int i = 0; i < _publishing.Count && _hasListeners; i++)
        {
            var change = _publishing[i];
            if (include(change.Kind)) Changed?.Invoke(this, change);
        }
    }

    /// <summary>Moves viewport structure and bounds back to the pending list while the interval since the last such publish runs.</summary>
    private void HoldBackViewportChanges()
    {
        bool due = ViewportDelay() == TimeSpan.Zero;
        bool published = false;
        int kept = 0;
        for (int i = 0; i < _publishing.Count; i++)
        {
            var change = _publishing[i];
            if (change.Origin == KumikoChangeOrigin.Viewport && (change.Kind & ThrottledKinds) != 0)
            {
                if (due)
                {
                    published = true;
                }
                else
                {
                    Record(new KumikoSemanticsChange(change.Kind & ThrottledKinds, change.Node, change.Origin,
                        change.FirstIndex, change.LastIndex));
                    var now = change.Kind & ~ThrottledKinds;
                    if (now == KumikoSemanticsChangeKind.None) continue;
                    change = new KumikoSemanticsChange(now, change.Node, change.Origin, change.FirstIndex, change.LastIndex);
                }
            }
            _publishing[kept++] = change;
        }
        _publishing.RemoveRange(kept, _publishing.Count - kept);
        if (published)
        {
            _publishedViewport = true;
            _lastViewportPublish = _time.GetTimestamp();
        }
    }

    private TimeSpan ViewportDelay()
    {
        if (!_publishedViewport) return TimeSpan.Zero;
        var left = s_viewportInterval - _time.GetElapsedTime(_lastViewportPublish);
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    /// <summary>Merges a change with one of the same element and origin, or adds it.</summary>
    private void Record(in KumikoSemanticsChange change)
    {
        if (change.Kind == KumikoSemanticsChangeKind.None) return;
        for (int i = 0; i < _pending.Count; i++)
        {
            var other = _pending[i];
            if (other.Origin != change.Origin || !IdComparer.Equals(other.Node, change.Node)) continue;
            bool known = other.FirstIndex >= 0 && change.FirstIndex >= 0;
            _pending[i] = new KumikoSemanticsChange(other.Kind | change.Kind, other.Node, other.Origin,
                known ? Math.Min(other.FirstIndex, change.FirstIndex) : -1,
                known ? Math.Max(other.LastIndex, change.LastIndex) : -1);
            return;
        }

        if (_pending.Count < MaxPendingChanges)
        {
            _pending.Add(change);
            return;
        }

        // Too many to tell apart: one change of the whole control. The focus keeps its own origin.
        var kinds = change.Kind;
        var focusOrigin = change.Origin;
        foreach (ref readonly var other in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_pending))
        {
            kinds |= other.Kind;
            if ((change.Kind & KumikoSemanticsChangeKind.Focus) == 0 && (other.Kind & KumikoSemanticsChangeKind.Focus) != 0)
                focusOrigin = other.Origin;
        }
        _pending.Clear();
        _pending.Add(new KumikoSemanticsChange(kinds & ~KumikoSemanticsChangeKind.Focus));
        if ((kinds & KumikoSemanticsChangeKind.Focus) != 0)
            _pending.Add(new KumikoSemanticsChange(KumikoSemanticsChangeKind.Focus, default, focusOrigin));
    }

    /// <summary>Releases the handles of elements that are no longer realized.</summary>
    private void SweepHandles()
    {
        _sweepNeeded = false;
        if (_handles.Count == 0) return;
        _generation++;
        Mark(Source.Root);
        MarkRealized(Source.Root, 0);
        foreach (var (id, entry) in _handles) // removing while enumerating is allowed
        {
            if (entry.Generation == _generation) continue;
            _handles.Remove(id);
            _ids.Remove(entry.Handle);
        }
    }

    private void MarkRealized(in KumikoSemanticId parent, int depth)
    {
        if (depth == _walkBuffers.Count) _walkBuffers.Add([]);
        var children = _walkBuffers[depth];
        children.Clear();
        Source.GetChildren(parent, children);
        for (int i = 0; i < children.Count; i++)
        {
            Mark(children[i]);
            MarkRealized(children[i], depth + 1);
        }
        children.Clear(); // keeps no data alive
    }

    private void Mark(in KumikoSemanticId id)
    {
        if (_handles.TryGetValue(id, out var entry))
            _handles[id] = entry with { Generation = _generation };
    }

    private readonly record struct HandleEntry(int Handle, int Generation);

    private sealed class Sink(KumikoSemanticTree tree) : IKumikoSemanticSink
    {
        public void Invalidate(in KumikoSemanticsChange change)
        {
            if (tree._disposed) return;
            if ((change.Kind & KumikoSemanticsChangeKind.Structure) != 0 && tree._handles.Count > 0) tree._sweepNeeded = true;
            if (tree._hasListeners) tree.Record(change);
        }

        public void Announce(string message, KumikoAnnouncementPriority priority)
        {
            if (!tree._disposed && !string.IsNullOrEmpty(message)) tree.Announcement?.Invoke(tree, message, priority);
        }
    }
}
