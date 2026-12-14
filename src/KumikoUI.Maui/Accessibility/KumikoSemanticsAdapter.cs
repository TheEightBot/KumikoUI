using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui.Accessibility;

/// <summary>What the platform adapters need from the control whose elements they show.</summary>
internal interface IKumikoSemanticsOwner
{
    /// <summary>Makes the control's tree. Called once per adapter, when an assistive technology first asks.</summary>
    KumikoSemanticTree CreateSemanticTree();

    /// <summary>The control's texts.</summary>
    KumikoStrings Strings { get; }

    /// <summary>The scroll state of the control's main table, or null when it does not scroll.</summary>
    ScrollState? Scroll { get; }

    /// <summary>The control's dispatcher.</summary>
    IDispatcher Dispatcher { get; }
}

/// <summary>Shows a control's elements to the platform's assistive technologies (#456).</summary>
internal interface IKumikoSemanticsAdapter : IDisposable
{
    /// <summary>The control's elements, or null until an assistive technology asked for them.</summary>
    KumikoSemanticTree? Tree { get; }

    /// <summary>
    /// Whether the assistive technology itself says the cell that became current, so the control's own announcement would say it
    /// twice.
    /// </summary>
    bool SpeaksCurrentCell { get; }

    /// <summary>A frame was drawn. Allocates nothing while no assistive technology is running.</summary>
    void OnFrameRendered();
}

/// <summary>
/// The part the iOS, Mac Catalyst and Android adapters have in common: the tree made on first use, its changes published once
/// the thread is free after a frame, and where the reading position goes when the current cell moves.
/// </summary>
internal abstract class KumikoSemanticsAdapter(IKumikoSemanticsOwner owner) : IKumikoSemanticsAdapter
{
    private KumikoSemanticTree? _tree;
    private KumikoSpokenElements? _elements;
    private Action? _flush;
    private IDispatcherTimer? _timer;
    private bool _flushQueued;
    private bool _readerFollowed;
    private bool _disposed;

    /// <inheritdoc/>
    public KumikoSemanticTree? Tree => _tree;

    /// <inheritdoc/>
    public bool SpeaksCurrentCell => _readerFollowed && _tree is { HasListeners: true };

    /// <summary>The control.</summary>
    protected IKumikoSemanticsOwner Owner => owner;

    /// <summary>The elements, making the tree on first use. Null once disposed.</summary>
    protected KumikoSpokenElements? Elements
    {
        get
        {
            if (_elements is not null || _disposed) return _elements;
            _tree = owner.CreateSemanticTree();
            _tree.Changed += OnTreeChanged;
            _tree.HasListeners = IsListening;
            return _elements = new KumikoSpokenElements(_tree, () => owner.Strings);
        }
    }

    /// <summary>Whether an assistive technology that follows changes is running. Asked once per frame.</summary>
    protected abstract bool IsListening { get; }

    /// <summary>Whether the reading position is on one of the control's elements.</summary>
    protected abstract bool IsReaderInside { get; }

    /// <summary>Moves the reading position to an element. False when the platform did not.</summary>
    protected abstract bool MoveReader(in KumikoSemanticId id);

    /// <summary>Tells the platform what changed.</summary>
    protected abstract void Publish(in KumikoSemanticsChange change);

    /// <inheritdoc/>
    public void OnFrameRendered()
    {
        _elements?.Invalidate();
        if (_tree is null || _flushQueued) return;
        if (!IsListening)
        {
            _tree.HasListeners = false;
            _tree.Flush(); // forgets handles of rows that are gone; raises nothing
            return;
        }
        // Never from inside drawing
        _flushQueued = true;
        if (!owner.Dispatcher.Dispatch(_flush ??= Flush)) _flushQueued = false;
    }

    private void Flush()
    {
        _flushQueued = false;
        if (_tree is not { } tree) return;
        tree.HasListeners = IsListening;
        tree.Flush();
        if (_tree is null || tree.PendingFlushDelay is not { } delay || delay <= TimeSpan.Zero) return;

        // The last frame of a scroll: its position is published when the interval is over, with no further frame to do it
        if (_timer is null)
        {
            _timer = owner.Dispatcher.CreateTimer();
            _timer.IsRepeating = false;
            _timer.Tick += OnTimerTick;
        }
        _timer.Interval = delay;
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e) => Flush();

    private void OnTreeChanged(KumikoSemanticTree sender, in KumikoSemanticsChange change)
    {
        _elements?.Invalidate();
        if ((change.Kind & ~KumikoSemanticsChangeKind.Focus) != 0) Publish(change);
        if ((change.Kind & KumikoSemanticsChangeKind.Focus) == 0 || _tree is null) return;

        // The reader follows the keyboard. It is not pulled into the control by code, nor moved by a scroll or by itself.
        _readerFollowed = change.Origin == KumikoChangeOrigin.AssistiveTechnology ||
            (change.Origin == KumikoChangeOrigin.Keyboard || change.Origin == KumikoChangeOrigin.Programmatic && IsReaderInside) &&
            sender.Focused is { IsEmpty: false } focused && MoveReader(focused);
    }

    /// <summary>Takes the elements away from the platform.</summary>
    public virtual void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnTimerTick;
            _timer = null;
        }
        if (_tree is not null)
        {
            _tree.Changed -= OnTreeChanged;
            _tree.Dispose();
        }
        _tree = null;
        _elements = null;
    }
}
