using KumikoUI.Core.Kernel;
using System.Diagnostics.CodeAnalysis;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using KumikoUI.Core;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.SkiaSharp;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SkiaSharp;

namespace KumikoUI.Uno;

/// <summary>
/// Uno Platform / WinUI KumikoUI DataGrid control backed by SkiaSharp rendering.
/// Drop this into any Uno page. The entire grid is drawn onto a single Skia surface (see
/// <see cref="RenderMode"/>) — there are no templated parts or visual
/// states. The surface and the keyboard proxy are the control's private content: it has no
/// layout API, and its XAML content is <see cref="Columns"/>. Mirrors
/// <c>KumikoUI.Maui.KumikoDataGrid</c> (a <c>ContentView</c> with private content) so the reused
/// <see cref="KumikoRenderer"/> / <see cref="KumikoInputController"/> drive the
/// same way on both platforms.
/// </summary>
/// <remarks>
/// Layout host + DependencyProperty surface + lifecycle live in this file and
/// <c>KumikoDataGrid.Properties.cs</c>; the drawing surface, frame loop, caret blink and DPI handling in
/// <c>KumikoDataGrid.Rendering.cs</c>. Pointer / keyboard / focus event wiring lives in
/// <c>KumikoDataGrid.Input.cs</c> (attached from
/// <see cref="OnLoaded"/>, detached from <see cref="OnUnloaded"/>) and the mapping helpers in
/// <c>Input/InputMapping.cs</c>.
/// </remarks>
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Columns))]
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A control is not disposed by its owner; the grid releases its resources when its handler is disconnected or it is unloaded.")]
[SuppressMessage("Design", "CA1010:Generic interface should also be implemented",
    Justification = "Inherited from the Uno framework element, which enumerates its children; not part of the grid's own API.")]
public partial class KumikoDataGrid : UserControl
{
    private readonly Grid _root = CreateRootPanel();
    private readonly KumikoRenderer _renderer = new();
    private readonly KumikoSource _dataSource = new();
    private readonly ScrollState _scroll = new();
    private readonly KumikoSelectionModel _selection;
    private readonly KumikoInputController _inputController = new();
    private readonly EditSession _editSession = new();
    /// <summary>The style the grid draws with: the app's, at the text scale (<see cref="EffectiveTextScale"/>).</summary>
    private KumikoStyle _style => _engine.Style;

    // The host kit's base control (#452): surface, frame loop, pointer, cursor, haptics; it draws the grid's engine
    private readonly KumikoControlHost _host;
    // The grid as a kernel engine (#444), over the renderer, controller and state above
    private readonly KumikoGridEngine _engine;

    /// <summary>
    /// Creates a new <see cref="KumikoDataGrid"/>, adds the Skia surface child, and
    /// wires the Core redraw signals. Pointer / keyboard handlers are attached in
    /// <see cref="OnLoaded"/> (see <c>KumikoDataGrid.Input.cs</c>).
    /// </summary>
    public KumikoDataGrid()
    {
        // The selection follows the source's view changes by itself (item-based, #30).
        _selection = new KumikoSelectionModel(_dataSource);
        InitializeSelectionBinding();

        // Layout: the drawing surface fills the grid; the host kit's base control owns it and draws the grid's engine
        // (KumikoDataGrid.Rendering.cs, KumikoDataGrid.Hosting.cs). The grid manages its own clipboard (Clipboard).
        _engine = new KumikoGridEngine(_renderer, _inputController, _dataSource, _scroll, _selection, _editSession, new KumikoStyle());
        _elementTheme = new ElementThemeSubscription(
            () => ActualThemeChanged += OnActualThemeChanged, () => ActualThemeChanged -= OnActualThemeChanged);
        _systemAccessibility = new SystemAccessibilityFollower(new SystemAccessibilitySettings(), OnSystemAccessibilityChanged);
        _host = new KumikoControlHost(this, _root, _engine, RenderMode) { Clipboard = null };
        Content = _root;
        UseSystemFocusVisuals = false; // the grid draws its own focus (the current cell)
        // Focusable, so it takes part in tab navigation and receives KeyDown. Set once: a consumer's
        // IsTabStop="False" or TabIndex is respected.
        IsTabStop = true;

        // The hidden TextBox proxy and the text-input adapter (KumikoDataGrid.Editing.cs).
        _textInput = SetupInputProxy();
        _syncTextInput = SyncTextInputQueued;
        _scrollAboveKeyboard = ScrollEditedCellAboveKeyboard;

        // The content is the grid's own: replacing it would detach the canvas
        RegisterPropertyChangedCallback(ContentProperty, OnContentReplaced);

        // Auto-init the bindable collections so XAML can add items directly,
        // matching the MAUI control's ctor.
        Columns = new ObservableCollection<KumikoColumn>();
        DataContextChanged += OnGridDataContextChanged;
        TableSummaryRows = new ObservableCollection<TableSummaryRow>();
        ColumnBands = new ObservableCollection<KumikoColumnBand>(); // KumikoDataGrid.ColumnBands.cs (#346)

        // Grouping collections, option storage and command wiring (KumikoDataGrid.Options.cs)
        InitializeOptions();
        InitializeScrolling(); // KumikoDataGrid.Scrolling.cs
        InitializeZoom(); // KumikoDataGrid.Zoom.cs (#412)
        InitializeImages(); // KumikoDataGrid.Images.cs
        InitializeLoadMore(); // KumikoDataGrid.LoadMore.cs
        InitializeRemote(); // KumikoDataGrid.Remote.cs (#359)
        InitializePaging(); // KumikoDataGrid.Paging.cs (#345)
        InitializeVirtual(); // KumikoDataGrid.Virtual.cs (#360)
        InitializeBusy(); // KumikoDataGrid.Busy.cs (#327)
        InitializeLayoutAutoSave(); // KumikoDataGrid.LayoutAutoSave.cs (#411)
        InitializeSearch(); // grid-wide search, its panel and announcements (KumikoDataGrid.Search.cs, #317)
        InitializeFilterExpression(); // the cross-column filter expression (KumikoDataGrid.FilterExpression.cs, #408)

        // Default accessible name + hint refresh (KumikoDataGrid.Accessibility.cs)
        InitializeAccessibility();

        // Large sources sort, filter and group on a worker; the new view is swapped in on the UI thread, which raises
        // ViewChanged and then ViewUpdated (#254). Below the threshold rebuilds stay synchronous. Single-threaded
        // WebAssembly has no worker to build on, so it stays synchronous there.
        // The property's default is not applied through its change callback, so give the source the default here.
        if (OperatingSystem.IsBrowser())
            BackgroundRebuildThreshold = int.MaxValue;
        else
            _dataSource.BackgroundRebuildThreshold = KumikoSource.DefaultBackgroundRebuildThreshold;
        InitializeCrossThread(); // KumikoDataGrid.CrossThread.cs (#410)

        // Core "invalidate" signals → request a single canvas repaint.
        _dataSource.ViewChanged += OnDataSourceViewChanged;
        _dataSource.ViewUpdated += OnDataSourceViewUpdated;
        // The source is the grid's own, so this never needs removing (KumikoDataGrid.Layout.cs)
        _dataSource.ColumnOrderChanged += OnDataSourceColumnOrderChanged;
        _dataSource.SummaryChanged += OnDataSourceSummaryChanged;
        _dataSource.GroupDescriptionsChanged += OnDataSourceGroupDescriptionsChanged;

        _inputController.NeedsRedraw += OnInputControllerNeedsRedraw;
        _inputController.ColumnReordered += OnColumnReordered;
        _inputController.AutoFitColumnRequested += OnAutoFitColumnRequested;
        _inputController.AutoFitRowRequested += OnAutoFitRowRequested;
        _inputController.FilterPopupOpened += OnFilterPopupOpened;
        _inputController.FilterPopupClosed += OnFilterPopupClosed;
        InitializeColumnMenu(); // KumikoDataGrid.ColumnMenu.cs
        InitializeColumnChooser(); // KumikoDataGrid.ColumnChooser.cs (#335)
        InitializeDeleting(); // KumikoDataGrid.Deleting.cs
        InitializeRowEdit(); // KumikoDataGrid.RowEdit.cs
        InitializeNewRow(); // KumikoDataGrid.NewRow.cs
        InitializeUndo(); // KumikoDataGrid.Undo.cs
        InitializePullToRefresh(); // KumikoDataGrid.PullToRefresh.cs
        InitializeSwipe(); // KumikoDataGrid.Swipe.cs (#329)
        InitializeRowMenu(); // KumikoDataGrid.RowMenu.cs (#331)
        InitializeEditForm(); // KumikoDataGrid.EditForm.cs (#364)

        // IsEnabled=false stops all input in Core (KumikoDataGrid.Input.cs). Own event: wired once, no leak.
        IsEnabledChanged += OnIsEnabledChanged;

        // Wire edit session to input controller and style (mirrors MAUI).
        _inputController.EditSession = _editSession;
        _inputController.ScrollSettings = ScrollSettings.FromPreset(PlatformMomentumPreset); // KumikoDataGrid.Theming.cs

        // The renderer publishes what it measured while drawing (group chips) to the controller's hit tester, and draws
        // the controller's hover and pressed feedback (#101).
        _renderer.InputController = _inputController;
        InitializeClipboard(); // KumikoDataGrid.Clipboard.cs
        InitializeHyperlinks(); // KumikoDataGrid.Hyperlink.cs
        _editSession.Style = _style;
        ConnectTheming();
        _editSession.NeedsRedraw += OnEditSessionNeedsRedraw;

        // Edit lifecycle drives the cursor-blink repaint timer (mirrors MAUI). These target the
        // owned _editSession, so they're wired once in the ctor and don't leak the page.
        _editSession.CellBeginEdit += OnEditSessionCellBeginEdit;
        _editSession.CellEndEdit += OnEditSessionCellEndEdit;

        // Loaded/Unloaded attach/detach the paint loop and the pointer/keyboard handlers
        // idempotently — Uno raises these on navigation (wiring in KumikoDataGrid.Input.cs).
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    // ── Public API (parity with MAUI) ─────────────────────────────

    /// <summary>Gets the underlying data source.</summary>
    public KumikoSource DataSource => _dataSource;

    /// <summary>Gets the selection model.</summary>
    public KumikoSelectionModel Selection => _selection;

    /// <summary>Gets the input controller for advanced event wiring.</summary>
    public KumikoInputController InputController => _inputController;

    /// <summary>Gets the edit session for inline cell editing.</summary>
    public EditSession EditSession => _editSession;

    /// <summary>
    /// The panel that holds the drawing surface and the keyboard proxy. Its transparent background makes the
    /// whole grid hit-testable: a panel without a background takes no pointer input, and on Uno 7 the Skia
    /// surface element is not hit-testable either, so without it no press, tap or wheel reached the grid.
    /// </summary>
    internal static Grid CreateRootPanel() => new()
    {
        Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
    };

    private void OnContentReplaced(DependencyObject sender, DependencyProperty property)
    {
        if (ReferenceEquals(Content, _root)) return;
        Content = _root;
        throw new InvalidOperationException(
            "KumikoDataGrid draws its own content; it cannot be replaced. Add columns through Columns.");
    }

    // ── Core structural event handlers (forwarded into the data source) ──

    private void OnColumnReordered(object? sender, KumikoColumnReorderedEventArgs e)
    {
        _dataSource.ApplyColumnReorder(e); // one column, or a band with its columns; Columns follows (KumikoDataGrid.Layout.cs)
        ColumnReordered?.Invoke(this, e);
    }

    private void OnAutoFitColumnRequested(object? sender, AutoFitColumnEventArgs e)
    {
        using var measurer = new AutoFitMeasurer(ResourceCache);

        // Samples the rows on screen plus the first and last rows of the view, never every row (#24); a Star or
        // Auto column becomes Fixed at the fitted width so it keeps it.
        if (e.Band is { } band)
            _renderer.AutoFitBand(band, e.ColumnIndex, _dataSource, measurer.Context, _style); // its columns (#346)
        else
            _renderer.AutoFitColumn(e.Column, _dataSource, measurer.Context, _style);
        InvalidateSurface();
    }

    // ── Core → platform callbacks (input wiring lives in KumikoDataGrid.Input.cs) ──


    /// <summary>A filter popup opened: start the cursor-blink repaint timer so its search caret blinks.</summary>
    private void OnFilterPopupOpened(object? sender, EventArgs e)
    {
        _filterPopupActive = true;
        StartCursorBlinkTimer();
        _textInput.Sync(); // the popup's search box is now the active text input
    }

    /// <summary>The filter popup closed: stop the cursor-blink timer (unless a cell edit is still active).</summary>
    private void OnFilterPopupClosed(object? sender, EventArgs e)
    {
        _filterPopupActive = false;
        if (!_editSession.IsEditing)
            StopCursorBlinkTimer();
        _textInput.Sync();
    }

    /// <summary>
    /// Begin-edit: start the cursor-blink timer and focus the hidden TextBox proxy so the
    /// soft keyboard appears on iOS/Android (mirrors MAUI's <c>FocusKeyboardInput</c> call).
    /// </summary>
    private void OnEditSessionCellBeginEdit(object? sender, CellBeginEditEventArgs e)
    {
        if (e.Cancel) return;
        StartCursorBlinkTimer();
        // FocusKeyboardInput mirrors the new editor into the proxy and focuses the TextBox.
        // On iOS/Android this summons the on-screen keyboard; on every head it routes
        // subsequent keys and text to the proxy → OnProxyKeyDown / OnProxyTextChanging.
        // CellBeginEdit is raised before the editor exists, so after a touch the focus waits for it: an editor that
        // takes no typed text (a picker, a date picker, a combo box) must not focus the text box, which would raise
        // the soft keyboard. A mouse or hardware keyboard raises none, so it focuses at once.
        if (_lastPointerWasTouch) DispatcherQueue?.TryEnqueue(FocusKeyboardInputForOpenEditor);
        else FocusKeyboardInput();
    }

    private void FocusKeyboardInputForOpenEditor()
    {
        if (_editSession.IsEditing) FocusKeyboardInput();
    }

    /// <summary>
    /// End-edit: empty the proxy, stop the cursor-blink timer (unless a filter popup is still
    /// open), and keep the keyboard on the proxy so arrow-key navigation and type-to-edit keep
    /// working without another click — also for a hardware keyboard on a touch device. After a
    /// touch edit the soft keyboard is hidden explicitly instead of by moving focus away.
    /// </summary>
    private void OnEditSessionCellEndEdit(object? sender, CellEndEditEventArgs e)
    {
        _selection.IsEditing = false;
        QueueKeyboardInsetRelease();
        if (!_filterPopupActive)
            StopCursorBlinkTimer();
        if (_lastPointerWasTouch)
        {
            _textInput.Sync();
            HideSoftKeyboard();
        }
        else
        {
            FocusKeyboardInput();
        }
    }

    // ── Public events (parity with MAUI) ──────────────────────────

    /// <summary>Fires when a row is tapped.</summary>
    public event EventHandler<RowTappedEventArgs>? RowTapped
    {
        add => _inputController.RowTapped += value;
        remove => _inputController.RowTapped -= value;
    }

    /// <summary>Fires when a row is double-tapped.</summary>
    public event EventHandler<RowTappedEventArgs>? RowDoubleTapped
    {
        add => _inputController.RowDoubleTapped += value;
        remove => _inputController.RowDoubleTapped -= value;
    }

    /// <summary>
    /// Fires when a data cell is tapped with the primary button or a finger, with the column, the position and the
    /// click count (see <see cref="KumikoInputController.CellTapped"/>).
    /// </summary>
    public event EventHandler<KumikoCellTappedEventArgs>? CellTapped
    {
        add => _inputController.CellTapped += value;
        remove => _inputController.CellTapped -= value;
    }

    /// <summary>
    /// Fires when a column header is tapped with the primary button or a finger, after the tap sorted the column
    /// (see <see cref="KumikoInputController.HeaderTapped"/>).
    /// </summary>
    public event EventHandler<KumikoHeaderTappedEventArgs>? HeaderTapped
    {
        add => _inputController.HeaderTapped += value;
        remove => _inputController.HeaderTapped -= value;
    }

    /// <summary>
    /// Fires when the user asks for a context menu: a right click (on its release) or a touch or pen long press that
    /// neither starts a row drag nor edits the cell. A right click never sorts, scrolls, drags or edits; on a data
    /// row the row is selected first unless it already is (see <see cref="KumikoContextRequestedEventArgs"/>).
    /// <see cref="KumikoContextRequestedEventArgs.X"/> and <see cref="KumikoContextRequestedEventArgs.Y"/> are relative
    /// to the grid's drawing surface, which fills this control, so a menu opens at the pointer with
    /// <c>flyout.ShowAt(grid, new FlyoutShowOptions { Position = new Point(e.X, e.Y) })</c>. It re-surfaces
    /// <see cref="KumikoInputController.ContextRequested"/> (named so as not to hide WinUI's
    /// <c>UIElement.ContextRequested</c>, which knows nothing of rows and columns).
    /// </summary>
    public event EventHandler<KumikoContextRequestedEventArgs>? ContextMenuRequested
    {
        add => _inputController.ContextRequested += value;
        remove => _inputController.ContextRequested -= value;
    }

    /// <summary>Fires before a cell enters edit mode. Set <c>Cancel=true</c> to prevent.</summary>
    public event EventHandler<CellBeginEditEventArgs>? CellBeginEdit
    {
        add => _editSession.CellBeginEdit += value;
        remove => _editSession.CellBeginEdit -= value;
    }

    /// <summary>Fires after a cell exits edit mode.</summary>
    public event EventHandler<CellEndEditEventArgs>? CellEndEdit
    {
        add => _editSession.CellEndEdit += value;
        remove => _editSession.CellEndEdit -= value;
    }

    /// <summary>Fires when a cell value changes via editing.</summary>
    public event EventHandler<CellValueChangedEventArgs>? CellValueChanged
    {
        add => _editSession.CellValueChanged += value;
        remove => _editSession.CellValueChanged -= value;
    }

    // ── Lifecycle ─────────────────────────────────────────────────

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ConnectTheming(loaded: true); // KumikoDataGrid.Theming.cs

        // Re-attach the surface's renderer, DPI tracking and any pending frame work (redraws at the
        // current DPI) in case Unloaded detached them on a prior navigation. Idempotent.
        SyncReducedMotion(); // KumikoDataGrid.Motion.cs
        ConnectSystemAccessibility(); // KumikoDataGrid.SystemAccessibility.cs
        _host.Attach(); // the engine, surface, frame loop, DPI tracking and pointer handlers
        ConnectImages();

        _isUnloaded = false;

        // Resume following the app's collection if Unloaded detached it (no-op on first load), then the
        // collections the grid observes, then the app's SelectedItems list.
        _dataSource.Attach();
        ReconnectLoadMore(); // KumikoDataGrid.LoadMore.cs
        ReconnectBusy(); // KumikoDataGrid.Busy.cs
        ResubscribeObservedCollections();
        _selectionBinder.Attach();

        // Restore the saved layout (LayoutStateKey) before the first frame is drawn
        AttachLayoutAutoSave(); // KumikoDataGrid.LayoutAutoSave.cs

        // (Re)attach pointer + keyboard handlers and enable focusability. Idempotent —
        // see AttachInputHandlers in KumikoDataGrid.Input.cs (pointer input is the host's, attached above).
        AttachInputHandlers();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        // Save what is pending while the source is still attached (LayoutStateKey)
        DetachLayoutAutoSave(); // KumikoDataGrid.LayoutAutoSave.cs

        // Stop the frame loop (a static CompositionTarget.Rendering subscription that would root `this`),
        // the caret timer and DPI tracking, and release the surface's renderer. The Core redraw-signal
        // subscriptions target owned objects (this control owns _dataSource/_inputController/
        // _editSession), so they don't leak the page.
        _host.Detach();
        DisconnectTheming(); // KumikoDataGrid.Theming.cs
        _systemAccessibility.Detach();

        // Stop observing the app's collection and its items so they do not keep this grid's source alive;
        // OnLoaded re-attaches (the control can be reloaded, so the source is detached, not disposed).
        _dataSource.Detach();
        DisconnectLoadMore(); // KumikoDataGrid.LoadMore.cs
        DisconnectBusy(); // KumikoDataGrid.Busy.cs

        // Unsubscribe the bound items, the Columns/summary/grouping collections and the app's SelectedItems
        // list, which can outlive the page; OnLoaded restores them.
        _isUnloaded = true;
        UnsubscribeObservedCollections();
        _selectionBinder.Detach();

        // Stop listening to action-button commands (a cell renderer can outlive this grid). The renderer
        // re-attaches to them on the next paint after a reload.
        _renderer.Dispose();

        // Cancel image loads and dispose the cached images; the first frame after OnLoaded loads them again.
        DisconnectImages();

        // Detach the keyboard and text-input handlers (pointer handlers go with the host) — see DetachInputHandlers.
        DetachInputHandlers();
    }
}
