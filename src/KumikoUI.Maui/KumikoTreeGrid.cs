using System.Collections;
using System.Diagnostics.CodeAnalysis;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// A grid of hierarchical rows: the items form a tree, one column shows it, and nodes expand and collapse. Say how
/// parents and children are related with <see cref="ChildrenPath"/> (each item has a collection of children), with
/// <see cref="IdPath"/> and <see cref="ParentIdPath"/> (a flat list in which each item names its parent), or with a
/// <see cref="HierarchyBinding"/> made in code.
/// </summary>
/// <remarks>
/// <para>
/// Sorting, filtering, searching, selecting, editing, frozen columns, themes and the layout state work as in
/// <see cref="KumikoDataGrid"/>: both controls run on the same engine, and the tree grid draws through a private grid. A
/// tree is never grouped, so there is no grouping here and adding a group to <see cref="DataSource"/> throws.
/// </para>
/// <para>
/// Child collections and items may change on the UI thread only. Property paths are read through
/// <see cref="KumikoUI.Core.Data.KumikoAccessorRegistry"/>, so item types marked
/// <see cref="KumikoUI.Core.Data.KumikoGridItemAttribute"/> need no reflection.
/// </para>
/// </remarks>
[ContentProperty(nameof(Columns))]
[Experimental("KUMIKOEXP002", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public partial class KumikoTreeGrid : ContentView
{
    private readonly KumikoDataGrid _grid = new();
    private readonly TreeGridHierarchy _hierarchy;
    private readonly bool _contentSealed;

    /// <summary>Creates the tree grid with empty <see cref="Columns"/>.</summary>
    public KumikoTreeGrid()
    {
        _hierarchy = new TreeGridHierarchy(_grid.DataSource);
        PullAll();
        _grid.PropertyChanged += OnGridPropertyChanged;
        InitializeEvents();
        InitializeNodeEvents();
        InitializeLayoutEvents();
        Content = _grid;
        _contentSealed = true;
    }

    /// <summary>The grid the control draws through (tests).</summary>
    internal KumikoDataGrid Grid => _grid;

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">When <see cref="ContentView.Content"/> is replaced: the control draws
    /// everything itself, so it has no content slot. Add columns through <see cref="Columns"/>.</exception>
    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (_contentSealed && propertyName == ContentProperty.PropertyName && !ReferenceEquals(Content, _grid))
        {
            throw new InvalidOperationException(
                "KumikoTreeGrid draws its own content; it cannot be replaced. Add columns through Columns.");
        }
    }

    // ── Items ──

    /// <summary>Identifies the <see cref="ItemsSource"/> bindable property.</summary>
    public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(
        nameof(ItemsSource), typeof(IEnumerable), typeof(KumikoTreeGrid),
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.ItemsSource = (IEnumerable?)n);

    /// <summary>
    /// The items: the roots when <see cref="ChildrenPath"/> finds the children, every item when
    /// <see cref="ParentIdPath"/> names the parents. Collections that implement
    /// <see cref="System.Collections.Specialized.INotifyCollectionChanged"/> are followed at every level.
    /// </summary>
    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    // ── Hierarchy ──

    /// <summary>Identifies the <see cref="ChildrenPath"/> bindable property.</summary>
    public static readonly BindableProperty ChildrenPathProperty = BindableProperty.Create(
        nameof(ChildrenPath), typeof(string), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._hierarchy.ChildrenPath = (string?)n);

    /// <summary>
    /// The property path of an item's children, such as <c>Children</c>. <see cref="ItemsSource"/> then holds the roots.
    /// Wins over <see cref="IdPath"/> and <see cref="ParentIdPath"/>.
    /// </summary>
    public string? ChildrenPath
    {
        get => (string?)GetValue(ChildrenPathProperty);
        set => SetValue(ChildrenPathProperty, value);
    }

    /// <summary>Identifies the <see cref="IdPath"/> bindable property.</summary>
    public static readonly BindableProperty IdPathProperty = BindableProperty.Create(
        nameof(IdPath), typeof(string), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._hierarchy.IdPath = (string?)n);

    /// <summary>
    /// The property path of an item's id, for a flat <see cref="ItemsSource"/>. Set <see cref="ParentIdPath"/> too.
    /// </summary>
    public string? IdPath
    {
        get => (string?)GetValue(IdPathProperty);
        set => SetValue(IdPathProperty, value);
    }

    /// <summary>Identifies the <see cref="ParentIdPath"/> bindable property.</summary>
    public static readonly BindableProperty ParentIdPathProperty = BindableProperty.Create(
        nameof(ParentIdPath), typeof(string), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._hierarchy.ParentIdPath = (string?)n);

    /// <summary>
    /// The property path of the id of an item's parent, for a flat <see cref="ItemsSource"/>. Items whose parent id is
    /// null, is <see cref="RootParentId"/> or matches no item are roots. Set <see cref="IdPath"/> too.
    /// </summary>
    public string? ParentIdPath
    {
        get => (string?)GetValue(ParentIdPathProperty);
        set => SetValue(ParentIdPathProperty, value);
    }

    /// <summary>Identifies the <see cref="RootParentId"/> bindable property.</summary>
    public static readonly BindableProperty RootParentIdProperty = BindableProperty.Create(
        nameof(RootParentId), typeof(object), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._hierarchy.RootParentId = n);

    /// <summary>
    /// The parent id that marks a root, such as 0 or -1, for lists that do not use null. A string (what XAML sets) also
    /// matches an id of another type with that text.
    /// </summary>
    public object? RootParentId
    {
        get => GetValue(RootParentIdProperty);
        set => SetValue(RootParentIdProperty, value);
    }

    /// <summary>Identifies the <see cref="HierarchyBinding"/> bindable property.</summary>
    public static readonly BindableProperty HierarchyBindingProperty = BindableProperty.Create(
        nameof(HierarchyBinding), typeof(KumikoHierarchyBinding), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._hierarchy.Binding = (KumikoHierarchyBinding?)n);

    /// <summary>
    /// How children are found, made in code: with delegates, or with an id comparer. Null (the default) uses the paths;
    /// when set it wins over all of them.
    /// </summary>
    public KumikoHierarchyBinding? HierarchyBinding
    {
        get => (KumikoHierarchyBinding?)GetValue(HierarchyBindingProperty);
        set => SetValue(HierarchyBindingProperty, value);
    }

    /// <summary>Identifies the <see cref="IsExpandedByDefault"/> bindable property.</summary>
    public static readonly BindableProperty IsExpandedByDefaultProperty = BindableProperty.Create(
        nameof(IsExpandedByDefault), typeof(bool), typeof(KumikoTreeGrid), false,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.DataSource.TreeExpandedByDefault = (bool)n);

    /// <summary>
    /// Whether nodes start expanded, the ones added later too. Default <c>false</c>: only the roots show. Changing it
    /// expands or collapses every node.
    /// </summary>
    public bool IsExpandedByDefault
    {
        get => (bool)GetValue(IsExpandedByDefaultProperty);
        set => SetValue(IsExpandedByDefaultProperty, value);
    }

    // ── Engine ──

    /// <summary>The rows as shown: one per visible node. Grouping it throws.</summary>
    public KumikoSource DataSource => _grid.DataSource;

    /// <summary>The selection.</summary>
    public KumikoSelectionModel Selection => _grid.Selection;

    /// <summary>The input controller, for advanced event wiring.</summary>
    public KumikoInputController InputController => _grid.InputController;

    /// <summary>The edit session of the cell being edited.</summary>
    public EditSession EditSession => _grid.EditSession;

    /// <inheritdoc cref="KumikoDataGrid.GetSemanticTree"/>
    [System.Diagnostics.CodeAnalysis.Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public KumikoUI.Core.Accessibility.KumikoSemanticTree? GetSemanticTree() => _grid.GetSemanticTree();

    /// <summary>Repaints the control, for a change nothing reports.</summary>
    public void Invalidate() => _grid.Invalidate();

    /// <summary>
    /// Scrolls to the row of <paramref name="item"/>, expanding its ancestors when <paramref name="expandAncestors"/>.
    /// </summary>
    /// <param name="item">An item of the tree.</param>
    /// <param name="position">Where its row lands; <see cref="KumikoScrollPosition.Nearest"/> by default.</param>
    /// <param name="expandAncestors">Whether collapsed ancestors expand. When false, an item below one is not found.</param>
    /// <returns>False when the item has no row: it is not in the tree, or a filter hides it.</returns>
    public bool ScrollToItem(object item, KumikoScrollPosition position = KumikoScrollPosition.Nearest, bool expandAncestors = true) =>
        _grid.ScrollToItem(item, position, expandAncestors);

    // ── Events ──

    /// <summary>Raised after the selection changed, with the items added to it and removed from it.</summary>
    public event EventHandler<KumikoSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>Raised when a row is tapped.</summary>
    public event EventHandler<RowTappedEventArgs>? RowTapped;

    /// <summary>Raised when a row is double-tapped.</summary>
    public event EventHandler<RowTappedEventArgs>? RowDoubleTapped;

    /// <summary>Raised when a cell is tapped with the primary button or a finger.</summary>
    public event EventHandler<KumikoCellTappedEventArgs>? CellTapped;

    /// <summary>Raised when the user asks for a context menu: a right click or a long press.</summary>
    public event EventHandler<KumikoContextRequestedEventArgs>? ContextMenuRequested;

    /// <summary>Raised before a cell is edited. Set <c>Cancel</c> to prevent it.</summary>
    public event EventHandler<CellBeginEditEventArgs>? CellBeginEdit;

    /// <summary>Raised after the edit of a cell ended.</summary>
    public event EventHandler<CellEndEditEventArgs>? CellEndEdit;

    /// <summary>Raised after an edit changed the value of a cell.</summary>
    public event EventHandler<CellValueChangedEventArgs>? CellValueChanged;

    /// <inheritdoc cref="KumikoDataGrid.RowValidating"/>
    public event EventHandler<KumikoRowValidatingEventArgs>? RowValidating;

    /// <inheritdoc cref="KumikoDataGrid.RowEditEnded"/>
    public event EventHandler<KumikoRowEditEndedEventArgs>? RowEditEnded;

    /// <inheritdoc cref="KumikoDataGrid.CellsPasting"/>
    public event EventHandler<KumikoCellsPastingEventArgs>? CellsPasting;

    /// <inheritdoc cref="KumikoDataGrid.CellsPasted"/>
    public event EventHandler<KumikoCellsPastedEventArgs>? CellsPasted;

    /// <inheritdoc cref="KumikoDataGrid.CellsClearing"/>
    public event EventHandler<KumikoCellsClearingEventArgs>? CellsClearing;

    /// <inheritdoc cref="KumikoDataGrid.CellsCleared"/>
    public event EventHandler<KumikoCellsClearedEventArgs>? CellsCleared;

    /// <inheritdoc cref="KumikoDataGrid.FilterPanelClearRequested"/>
    public event EventHandler<System.ComponentModel.CancelEventArgs>? FilterPanelClearRequested;

    /// <inheritdoc cref="KumikoDataGrid.HeaderTapped"/>
    public event EventHandler<KumikoHeaderTappedEventArgs>? HeaderTapped;

    /// <inheritdoc cref="KumikoDataGrid.ColumnFreezeChanged"/>
    public event EventHandler<KumikoColumnFreezeChangedEventArgs>? ColumnFreezeChanged;

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsExpanding"/>
    public event EventHandler<KumikoRowDetailsExpandingEventArgs>? RowDetailsExpanding;

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsExpandedChanged"/>
    public event EventHandler<KumikoRowDetailsChangedEventArgs>? RowDetailsExpandedChanged;

    /// <inheritdoc cref="KumikoDataGrid.RowResized"/>
    public event EventHandler<KumikoRowResizedEventArgs>? RowResized;

    /// <inheritdoc cref="KumikoDataGrid.TooltipOpening"/>
    public event EventHandler<KumikoTooltipOpeningEventArgs>? TooltipOpening;

    /// <inheritdoc cref="KumikoDataGrid.CellPointerEntered"/>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerEntered;

    /// <inheritdoc cref="KumikoDataGrid.CellPointerExited"/>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerExited;

    /// <inheritdoc cref="KumikoDataGrid.HyperlinkTapped"/>
    public event EventHandler<KumikoHyperlinkTappedEventArgs>? HyperlinkTapped;

    /// <inheritdoc cref="KumikoDataGrid.PreviewKeyDown"/>
    public event EventHandler<KumikoPreviewKeyEventArgs>? PreviewKeyDown;

    /// <inheritdoc cref="KumikoDataGrid.ZoomChanged"/>
    public event EventHandler? ZoomChanged;

    // The grid is the control's own and lives as long as it does, so these are never removed
    private void InitializeEvents()
    {
        _grid.SelectionChanged += (_, e) => SelectionChanged?.Invoke(this, e);
        _grid.RowTapped += (_, e) => RowTapped?.Invoke(this, e);
        _grid.RowDoubleTapped += (_, e) => RowDoubleTapped?.Invoke(this, e);
        _grid.CellTapped += (_, e) => CellTapped?.Invoke(this, e);
        _grid.ContextMenuRequested += (_, e) => ContextMenuRequested?.Invoke(this, e);
        _grid.CellBeginEdit += (_, e) => CellBeginEdit?.Invoke(this, e);
        _grid.CellEndEdit += (_, e) => CellEndEdit?.Invoke(this, e);
        _grid.CellValueChanged += (_, e) => CellValueChanged?.Invoke(this, e);
        _grid.RowValidating += (_, e) => RowValidating?.Invoke(this, e);
        _grid.RowEditEnded += (_, e) => RowEditEnded?.Invoke(this, e);
        _grid.CellsPasting += (_, e) => CellsPasting?.Invoke(this, e);
        _grid.CellsPasted += (_, e) => CellsPasted?.Invoke(this, e);
        _grid.CellsClearing += (_, e) => CellsClearing?.Invoke(this, e);
        _grid.CellsCleared += (_, e) => CellsCleared?.Invoke(this, e);
        _grid.FilterPanelClearRequested += (_, e) => FilterPanelClearRequested?.Invoke(this, e);
        _grid.HeaderTapped += (_, e) => HeaderTapped?.Invoke(this, e);
        _grid.ColumnFreezeChanged += (_, e) => ColumnFreezeChanged?.Invoke(this, e);
        _grid.RowDetailsExpanding += (_, e) => RowDetailsExpanding?.Invoke(this, e);
        _grid.RowDetailsExpandedChanged += (_, e) => RowDetailsExpandedChanged?.Invoke(this, e);
        _grid.RowResized += (_, e) => RowResized?.Invoke(this, e);
        _grid.TooltipOpening += (_, e) => TooltipOpening?.Invoke(this, e);
        _grid.CellPointerEntered += (_, e) => CellPointerEntered?.Invoke(this, e);
        _grid.CellPointerExited += (_, e) => CellPointerExited?.Invoke(this, e);
        _grid.HyperlinkTapped += (_, e) => HyperlinkTapped?.Invoke(this, e);
        _grid.PreviewKeyDown += (_, e) => PreviewKeyDown?.Invoke(this, e);
        _grid.ZoomChanged += (_, e) => ZoomChanged?.Invoke(this, e);
    }
}
