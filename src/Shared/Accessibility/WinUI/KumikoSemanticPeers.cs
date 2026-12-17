#if WINDOWS || HAS_UNO
using KumikoUI.Core.Accessibility;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Point = Windows.Foundation.Point;

namespace KumikoUI.Hosting.Accessibility;

/// <summary>
/// Shows a <see cref="KumikoSemanticTree"/> to UI Automation (#456): gives each element a peer with no XAML element behind it,
/// and raises the automation events for the tree's changes. Shared by KumikoUI.Uno and the Windows head of KumikoUI.Maui
/// (linked from <c>src/Shared/Accessibility/WinUI</c>).
/// </summary>
/// <remarks>
/// <para>
/// Only realized elements are children of their parent's peer; any other is answered by position through the Grid pattern. A
/// peer holds an id, never an index, so it stays with its element when the control is sorted, filtered or scrolled.
/// </para>
/// <para>UI thread only, like the tree.</para>
/// </remarks>
internal sealed class KumikoSemanticPeers : IDisposable
{
    /// <summary>The selected rows <see cref="ISelectionProvider.GetSelection"/> returns at most; the item status has the total.</summary>
    internal const int MaxSelection = 1000;

    /// <summary>Peers kept for elements that are no longer realized, so a client that steps back finds the same element.</summary>
    internal const int MaxUnrealized = 256;

    // Above this many changes UI Automation asks for one "invalidated" event of the container
    private const int MaxSelectionEvents = 20;

    private readonly Func<bool> _isListening;
    private readonly Dictionary<KumikoSemanticId, KumikoNodePeer> _peers;
    private readonly List<KumikoNodePeer> _buffer = [];
    private readonly HashSet<KumikoSemanticId> _realized;
    private readonly List<KumikoNodePeer> _selectionChanges = [];
    private DispatcherQueue? _queue;
    private DispatcherQueueTimer? _timer;
    private DispatcherQueueHandler? _onQueued;
    private bool _flushQueued;
    private bool _asked;
    private bool _disposed;
    private int _clock;

    /// <param name="tree">The control's elements; disposed with the peers.</param>
    /// <param name="host">The control.</param>
    /// <param name="isListening">Whether a client listens to events; by default what UI Automation says.</param>
    public KumikoSemanticPeers(KumikoSemanticTree tree, IKumikoPeerHost host, Func<bool>? isListening = null)
    {
        Tree = tree;
        Host = host;
        _isListening = isListening ?? (static () =>
            AutomationPeer.ListenerExists(AutomationEvents.AutomationFocusChanged) ||
            AutomationPeer.ListenerExists(AutomationEvents.StructureChanged) ||
            AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged));
        _peers = new Dictionary<KumikoSemanticId, KumikoNodePeer>(tree.IdComparer);
        _realized = new HashSet<KumikoSemanticId>(tree.IdComparer);
        tree.Changed += OnTreeChanged;
    }

    /// <summary>The control's elements.</summary>
    public KumikoSemanticTree Tree { get; }

    /// <summary>The control.</summary>
    public IKumikoPeerHost Host { get; }

    /// <summary>
    /// Whether a client reads the elements and follows their events. While true the focus events say where the user is, and the
    /// control's own announcement of the current cell would say it twice.
    /// </summary>
    public bool IsActive => _asked && !_disposed && Tree.HasListeners;

    /// <summary>How many peers are kept.</summary>
    internal int Count => _peers.Count;

    // ── Peers ────────────────────────────────────────────────────

    /// <summary>The peers of the realized children of an element.</summary>
    public List<AutomationPeer> GetChildren(in KumikoSemanticId parent)
    {
        NoteClient();
        var ids = new List<KumikoSemanticId>();
        Tree.GetChildren(parent, ids);
        var children = new List<AutomationPeer>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
            if (GetPeer(ids[i]) is { } peer) children.Add(peer);
        return children;
    }

    /// <summary>The peer of an element, or null when there is no such element.</summary>
    public AutomationPeer? GetPeer(in KumikoSemanticId id)
    {
        if (_disposed || id.IsEmpty) return null;
        if (Tree.IdComparer.Equals(id, Tree.Root)) return Host.RootPeer;
        if (_peers.TryGetValue(id, out var peer))
        {
            peer.LastUsed = ++_clock;
            return peer;
        }
        if (!Tree.TryGetNode(id, out var node)) return null;

        peer = new KumikoNodePeer(this, node) { LastUsed = ++_clock };
        _peers.Add(id, peer);
        // Found by position or by focus, an element still needs its way up to the control
        peer.SetParent(GetPeer(node.Parent) ?? Host.RootPeer);
        return peer;
    }

    /// <summary>The providers of elements, for the pattern members that return several.</summary>
    public IRawElementProviderSimple[] GetProviders(List<KumikoSemanticId> ids)
    {
        var providers = new List<IRawElementProviderSimple>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
            if (GetPeer(ids[i]) is { } peer) providers.Add(Host.ToProvider(peer));
        return [.. providers];
    }

    /// <summary>The peer of the element at a point of the window, or null outside the control.</summary>
    public AutomationPeer? HitTest(Point window)
    {
        var point = Host.FromWindow(window);
        return GetPeer(Tree.HitTest((float)point.X, (float)point.Y));
    }

    /// <summary>The peer of the control's focus point, or null.</summary>
    public AutomationPeer? GetFocusedPeer() => GetPeer(Tree.Focused);

    /// <summary>The patterns of a table, for the peer that stands for it; null for other patterns and other elements.</summary>
    public object? GetTablePattern(in KumikoSemanticId id, PatternInterface pattern)
    {
        if (_disposed || pattern is not (PatternInterface.Grid or PatternInterface.Table or PatternInterface.Selection or PatternInterface.Scroll) ||
            !IsTable(id.Role) || !Tree.TryGetCollection(id, out var info)) return null;
        NoteClient();
        return pattern switch
        {
            PatternInterface.Selection when info.Selection == KumikoSelectionKind.None => null,
            PatternInterface.Scroll when Host.Scroll is null || !Tree.IdComparer.Equals(id, Tree.Root) => null,
            _ => new KumikoTablePatterns(this, id),
        };
    }

    /// <summary>The number of selected rows when <see cref="ISelectionProvider.GetSelection"/> does not return all; otherwise empty.</summary>
    public string GetSelectionStatus() =>
        !_disposed && Tree.TryGetCollection(Tree.Root, out var info) && info.SelectedCount > MaxSelection
            ? $"{info.SelectedCount} {Host.Strings.AccessibleSelected}"
            : string.Empty;

    /// <summary>The table an element is in, or an empty id.</summary>
    public KumikoSemanticId GetTable(in KumikoSemanticNode node)
    {
        var parent = node.Parent;
        while (!parent.IsEmpty)
        {
            if (IsTable(parent.Role)) return parent;
            parent = Tree.TryGetNode(parent, out var next) ? next.Parent : default;
        }
        return default;
    }

    private static bool IsTable(KumikoSemanticRole role) =>
        role is KumikoSemanticRole.Grid or KumikoSemanticRole.TreeGrid or KumikoSemanticRole.Calendar;

    // ── Frames ───────────────────────────────────────────────────

    /// <summary>
    /// A frame was drawn: publish what changed once this thread is free, never from inside drawing. Allocates nothing while no
    /// client listens.
    /// </summary>
    /// <param name="queue">The control's dispatcher queue.</param>
    public void OnFrameRendered(DispatcherQueue? queue)
    {
        if (_flushQueued || _disposed || queue is null) return;
        _queue = queue;
        _flushQueued = queue.TryEnqueue(_onQueued ??= OnQueued);
    }

    private void OnQueued()
    {
        _flushQueued = false;
        if (Flush() is not { } delay || delay <= TimeSpan.Zero || _queue is null) return;

        // The last frame of a scroll: its position is published when the interval is over, with no further frame to do it
        if (_timer is null)
        {
            _timer = _queue.CreateTimer();
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => OnFrameRendered(_queue);
        }
        _timer.Interval = delay;
        _timer.Start();
    }

    /// <summary>Publishes what changed, when a client listens. Returns how long to wait before the next call, or null.</summary>
    internal TimeSpan? Flush()
    {
        if (_disposed) return null;
        Tree.HasListeners = _isListening();
        Tree.Flush();
        return _disposed ? null : Tree.PendingFlushDelay;
    }

    /// <summary>Forgets the peers and disposes the tree.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Tree.Changed -= OnTreeChanged;
        _timer?.Stop();
        _peers.Clear();
        Tree.Dispose();
    }

    /// <summary>A client reads the elements: follow changes from now on, not only from the next frame.</summary>
    private void NoteClient()
    {
        if (_disposed) return;
        _asked = true;
        if (!Tree.HasListeners) Tree.HasListeners = _isListening();
    }

    // ── Events ───────────────────────────────────────────────────

    private void OnTreeChanged(KumikoSemanticTree sender, in KumikoSemanticsChange change)
    {
        var root = Host.RootPeer;
        if ((change.Kind & KumikoSemanticsChangeKind.Structure) != 0)
        {
            root.RaiseStructureChangedEvent(AutomationStructureChangeType.ChildrenInvalidated, null);
            Trim();
        }
        else if ((change.Kind & KumikoSemanticsChangeKind.Bounds) != 0)
        {
            root.RaiseAutomationEvent(AutomationEvents.LayoutInvalidated);
        }

        const KumikoSemanticsChangeKind Properties = KumikoSemanticsChangeKind.State | KumikoSemanticsChangeKind.Value |
            KumikoSemanticsChangeKind.Name | KumikoSemanticsChangeKind.Selection;
        if ((change.Kind & Properties) != 0) RaisePropertyChanges();

        // The reading position of a client stays where it is when the client itself, or a scroll, moved the current cell; and
        // an event while another control has the keyboard would pull the user away from it.
        if ((change.Kind & KumikoSemanticsChangeKind.Focus) != 0 &&
            change.Origin is not (KumikoChangeOrigin.AssistiveTechnology or KumikoChangeOrigin.Viewport) &&
            Host.HasKeyboardFocus)
        {
            GetFocusedPeer()?.RaiseAutomationEvent(AutomationEvents.AutomationFocusChanged);
        }
    }

    /// <summary>Compares what clients were told about each element with what it is now, and raises an event for each difference.</summary>
    private void RaisePropertyChanges()
    {
        _buffer.Clear();
        _buffer.AddRange(_peers.Values); // a client may ask for further peers from inside an event
        _selectionChanges.Clear();
        foreach (var peer in _buffer)
            if (peer.RaiseChanges()) _selectionChanges.Add(peer);
        _buffer.Clear();
        if (_selectionChanges.Count == 0) return;

        if (_selectionChanges.Count > MaxSelectionEvents)
        {
            Host.RootPeer.RaiseAutomationEvent(AutomationEvents.SelectionPatternOnInvalidated);
        }
        else
        {
            bool single = Tree.TryGetCollection(Tree.Root, out var info) && info.SelectedCount == 1;
            foreach (var peer in _selectionChanges)
            {
                peer.RaiseAutomationEvent(!peer.WasSelected ? AutomationEvents.SelectionItemPatternOnElementRemovedFromSelection
                    : single ? AutomationEvents.SelectionItemPatternOnElementSelected
                    : AutomationEvents.SelectionItemPatternOnElementAddedToSelection);
            }
        }
        _selectionChanges.Clear();
    }

    /// <summary>Drops the peers used longest ago among those whose element is not realized.</summary>
    private void Trim()
    {
        if (_peers.Count <= MaxUnrealized) return;
        _realized.Clear();
        AddRealized(Tree.Root);
        _buffer.Clear();
        foreach (var (id, peer) in _peers)
            if (!_realized.Contains(id)) _buffer.Add(peer);
        if (_buffer.Count > MaxUnrealized)
        {
            _buffer.Sort(static (a, b) => a.LastUsed.CompareTo(b.LastUsed));
            for (int i = 0; i < _buffer.Count - MaxUnrealized; i++) _peers.Remove(_buffer[i].Id);
        }
        _buffer.Clear();
        _realized.Clear();
    }

    private void AddRealized(in KumikoSemanticId parent)
    {
        var children = new List<KumikoSemanticId>();
        Tree.GetChildren(parent, children);
        foreach (var child in children)
            if (_realized.Add(child)) AddRealized(child);
    }
}
#endif
