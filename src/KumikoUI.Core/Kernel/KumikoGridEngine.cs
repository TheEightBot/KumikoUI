using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Kernel;

/// <summary>
/// The datagrid as an <see cref="IKumikoControlEngine"/>: a <see cref="KumikoRenderer"/>, a
/// <see cref="KumikoInputController"/> and the state they share (source, scroll, selection, edit session, style),
/// driven through the engine contract. A host that drives this engine needs no grid-specific frame or input code;
/// the grid's own features (column reorder, auto-fit, menus) still raise their events on
/// <see cref="InputController"/>.
/// </summary>
/// <remarks>
/// The renderer and input controller keep their public signatures: this engine only composes them, the way both
/// hosts compose them today. It connects them on construction (<see cref="KumikoRenderer.InputController"/> and
/// <see cref="KumikoInputController.EditSession"/>, when not already set), and subscribes to their events only while
/// attached, so a detached engine roots no host.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed partial class KumikoGridEngine : IKumikoControlEngine
{
    private readonly EventHandler _onRedraw;
    private readonly EventHandler _onKeyboardFocus;
    private readonly EventHandler<KumikoCursor> _onCursor;
    private readonly EventHandler<KumikoHapticEventArgs> _onHaptic;
    private readonly EventHandler<CellBeginEditEventArgs> _onBeginEdit;
    private readonly EventHandler<CellEndEditEventArgs> _onEndEdit;

    private IKumikoEngineHost? _host;
    private IKumikoClipboard? _clipboardBeforeAttach;
    private bool _assignedClipboard;
    private ITextInputSession? _lastTextInput;
    private KumikoStyle _style; // what is drawn: the app's style, or its scaled copy (KumikoGridEngine.TextScale.cs)

    /// <summary>Creates a grid engine over <paramref name="source"/>, with a new renderer, controller and state.</summary>
    /// <param name="source">The rows and columns to show.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public KumikoGridEngine(KumikoSource source)
        : this(new KumikoRenderer(), new KumikoInputController(), source ?? throw new ArgumentNullException(nameof(source)),
            new ScrollState(), new KumikoSelectionModel(source), new EditSession(), new KumikoStyle())
    {
    }

    /// <summary>
    /// Creates a grid engine over parts the caller already owns, as a host that keeps references to them does.
    /// </summary>
    /// <param name="renderer">Draws the frame.</param>
    /// <param name="inputController">Handles pointer and key input.</param>
    /// <param name="source">The rows and columns to show.</param>
    /// <param name="scroll">The scroll offsets and extents; the engine sets its viewport on every frame.</param>
    /// <param name="selection">The selection, over <paramref name="source"/>.</param>
    /// <param name="editSession">Inline cell editing.</param>
    /// <param name="style">The grid style.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public KumikoGridEngine(KumikoRenderer renderer, KumikoInputController inputController, KumikoSource source,
        ScrollState scroll, KumikoSelectionModel selection, EditSession editSession, KumikoStyle style)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(inputController);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(editSession);
        ArgumentNullException.ThrowIfNull(style);

        Renderer = renderer;
        InputController = inputController;
        Source = source;
        Scroll = scroll;
        Selection = selection;
        EditSession = editSession;
        _style = _appStyle = style;

        renderer.InputController ??= inputController;
        inputController.EditSession ??= editSession;
        editSession.Style ??= style;
        selection.FollowRowEdits(editSession); // KumikoSelectionModel.RowEdit.cs
        editSession.UndoStack.Attach(source);  // (#363)
        source.IsNewRowLocked = editSession.IsReadOnly; // a read-only grid hides the new-item row (#348)
        editSession.IsReadOnlyChanged += () => source.IsNewRowLocked = editSession.IsReadOnly;

        InitializePaging(); // KumikoGridEngine.Paging.cs

        // Cached once, so attaching and detaching allocate no delegates
        _onRedraw = (_, _) => _host?.InvalidateFrame();
        _onKeyboardFocus = (_, _) => _host?.RequestKeyboardFocus();
        _onCursor = (_, cursor) => _host?.SetCursor(cursor);
        _onHaptic = (_, e) => _host?.PerformHaptic(e.Kind);
        _onBeginEdit = (_, _) => SyncTextInput();
        _onEndEdit = (_, _) => SyncTextInput();
        inputController.ZoomChanged += (_, _) => OnZoomChanged(); // KumikoGridEngine.Zoom.cs
    }

    /// <summary>The renderer that draws the grid.</summary>
    public KumikoRenderer Renderer { get; }

    /// <summary>The input controller; the grid's feature events (reorder, auto-fit, menus, taps) are raised here.</summary>
    public KumikoInputController InputController { get; }

    /// <summary>The rows and columns shown.</summary>
    public KumikoSource Source { get; }

    /// <summary>
    /// The scroll offsets and extents; its viewport is set on every frame to the control's size divided by
    /// <see cref="KumikoInputController.ZoomFactor"/>.
    /// </summary>
    public ScrollState Scroll { get; }

    /// <summary>The selection.</summary>
    public KumikoSelectionModel Selection { get; }

    /// <summary>Inline cell editing.</summary>
    public EditSession EditSession { get; }

    /// <summary>
    /// The grid style. Setting it also gives it to <see cref="EditSession"/> and asks the host for a redraw.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public KumikoStyle Style
    {
        get
        {
            SyncStyle();
            return _style;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_appStyle, value) || ReferenceEquals(_style, value)) return;
            _appStyle = value;
            SyncStyle();
            _host?.InvalidateFrame();
        }
    }

    /// <summary>The host this engine is attached to, or null while detached.</summary>
    public IKumikoEngineHost? Host => _host;

    /// <inheritdoc/>
    public KumikoColor BackgroundColor => Style.BackgroundColor;

    /// <inheritdoc/>
    public bool IsEnabled
    {
        get => InputController.IsEnabled;
        set
        {
            if (InputController.IsEnabled == value) return;
            InputController.IsEnabled = value;
            SyncTextInput();
            _host?.InvalidateFrame();
        }
    }

    /// <inheritdoc/>
    public bool NeedsFrames =>
        InputController.IsInertialScrolling
        || InputController.IsAutoScrolling
        || InputController.IsAnimating
        || EditSession.IsAnimating;

    /// <inheritdoc/>
    public ITextInputSession? ActiveTextInput => InputController.ActiveTextInput;

    /// <inheritdoc/>
    public KumikoCursor Cursor => InputController.Cursor;

    /// <inheritdoc/>
    public void Attach(IKumikoEngineHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (ReferenceEquals(_host, host)) return;
        if (_host != null)
            throw new InvalidOperationException("The engine is attached to another host; detach it first.");

        _host = host;
        InputController.NeedsRedraw += _onRedraw;
        Renderer.RedrawRequested += _onRedraw;
        EditSession.NeedsRedraw += _onRedraw;
        InputController.KeyboardFocusRequested += _onKeyboardFocus;
        InputController.CursorChanged += _onCursor;
        InputController.HapticFeedbackRequested += _onHaptic;
        EditSession.CellBeginEdit += _onBeginEdit;
        EditSession.CellEndEdit += _onEndEdit;

        if (host.Clipboard is { } clipboard)
        {
            _clipboardBeforeAttach = InputController.Clipboard;
            InputController.Clipboard = clipboard;
            _assignedClipboard = true;
        }

        _lastTextInput = ActiveTextInput;
        if (NeedsFrames) host.RequestFrames();
        host.InvalidateFrame();
    }

    /// <inheritdoc/>
    public void Detach()
    {
        if (_host == null) return;

        InputController.NeedsRedraw -= _onRedraw;
        Renderer.RedrawRequested -= _onRedraw;
        EditSession.NeedsRedraw -= _onRedraw;
        InputController.KeyboardFocusRequested -= _onKeyboardFocus;
        InputController.CursorChanged -= _onCursor;
        InputController.HapticFeedbackRequested -= _onHaptic;
        EditSession.CellBeginEdit -= _onBeginEdit;
        EditSession.CellEndEdit -= _onEndEdit;

        if (_assignedClipboard)
        {
            InputController.Clipboard = _clipboardBeforeAttach;
            _clipboardBeforeAttach = null;
            _assignedClipboard = false;
        }

        _host = null;
    }

    /// <inheritdoc/>
    public void Render(IDrawingContext context, float width, float height)
    {
        ArgumentNullException.ThrowIfNull(context);
        SyncStyle();
        bool zoomed = BeginZoomedFrame(context, width, height); // sets the scroll viewport (KumikoGridEngine.Zoom.cs)

        Renderer.RenderFrame(context, Source, Scroll, Selection, _style,
            InputController.DragColumnIndex, InputController.DragColumnScreenX,
            InputController.DragRowIndex, InputController.DragRowScreenY,
            EditSession, InputController.PopupManager);
        if (zoomed) context.Restore();

        // A frame can start a transition (the current row's highlight fading in) or begin an edit in code
        AfterWork();
    }

    /// <inheritdoc/>
    public void HandlePointer(KumikoPointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var outer = BeginInput(KumikoChangeOrigin.Pointer);
        try
        {
            if (!TryHandleZoomGesture(e)) // KumikoGridEngine.Zoom.cs
            {
                var inGrid = ToGridUnits(e);
                InputController.HandlePointer(inGrid, Scroll, Selection, Style, Source);
                e.Handled = inGrid.Handled;
            }
        }
        finally
        {
            InputOrigin = outer;
        }
        AfterWork();
    }

    /// <inheritdoc/>
    public void HandleKey(KumikoKeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var outer = BeginInput(KumikoChangeOrigin.Keyboard);
        try
        {
            InputController.HandleKey(e, Scroll, Selection, Style, Source);
        }
        finally
        {
            InputOrigin = outer;
        }
        AfterWork();
    }

    /// <inheritdoc/>
    public bool Tick(float frameIntervalMs)
    {
        // Each step scrolls or moves and raises NeedsRedraw itself when it changed something
        bool scrolling = InputController.UpdateInertialScroll(Scroll, frameIntervalMs);
        bool autoScrolling = InputController.UpdateAutoScroll(Scroll, frameIntervalMs);
        bool animating = EditSession.UpdateAnimation(frameIntervalMs);
        bool transitioning = InputController.UpdateAnimations(frameIntervalMs);
        // A scroll picker settling can commit the edit
        SyncTextInput();
        return scrolling || autoScrolling || animating || transitioning;
    }

    /// <summary>
    /// What is driving the grid right now, for the accessibility tree (#456): a pointer or a key while the engine handles one,
    /// an assistive technology while it runs an action, else app code.
    /// </summary>
    internal KumikoChangeOrigin InputOrigin { get; set; } = KumikoChangeOrigin.Programmatic;

    /// <summary>The last origin that was not app code; what opened a popup or an editor found open after a frame.</summary>
    internal KumikoChangeOrigin LastInputOrigin { get; private set; } = KumikoChangeOrigin.Programmatic;

    /// <summary>Starts an input from <paramref name="origin"/> and returns the origin to restore in <see cref="InputOrigin"/> afterwards.</summary>
    internal KumikoChangeOrigin BeginInput(KumikoChangeOrigin origin)
    {
        var outer = InputOrigin;
        InputOrigin = LastInputOrigin = origin;
        return outer;
    }

    internal void AfterWork()
    {
        SyncTextInput();
        if (_host != null && NeedsFrames) _host.RequestFrames();
    }

    private void SyncTextInput()
    {
        var current = ActiveTextInput;
        if (ReferenceEquals(current, _lastTextInput)) return;
        _lastTextInput = current;
        _host?.TextInputChanged();
    }
}
