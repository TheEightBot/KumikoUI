using System.Collections;
using System.Collections.ObjectModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// The bindable properties that mean the same as on <see cref="KumikoDataGrid"/>: each is declared here under the same
/// name and default, and follows the property of the private grid the control draws through, in both directions.
/// </summary>
public partial class KumikoTreeGrid
{
    // Declared first: the property fields below fill it
    private static readonly List<(BindableProperty Own, BindableProperty Inner)> s_forwarded = new();

    private bool _pulling;

    /// <summary>
    /// Declares a property that forwards to <paramref name="inner"/> of the private grid. It forwards in the coercion
    /// callback because that runs on every assignment: some grid properties act on an assignment equal to their value.
    /// </summary>
    private static BindableProperty Forward(string name, BindableProperty inner)
    {
        var own = BindableProperty.Create(name, inner.ReturnType, typeof(KumikoTreeGrid), inner.DefaultValue, inner.DefaultBindingMode,
            coerceValue: (b, value) =>
            {
                var tree = (KumikoTreeGrid)b;
                if (tree._pulling) return value;
                tree._grid.SetValue(inner, value);
                return tree._grid.GetValue(inner); // what the grid made of it
            });
        s_forwarded.Add((own, inner));
        return own;
    }

    private void OnGridPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        foreach (var (own, inner) in s_forwarded)
        {
            if (inner.PropertyName != e.PropertyName) continue;
            Pull(own, inner);
            return;
        }
        if (e.PropertyName == nameof(EffectiveTextScale)) OnPropertyChanged(nameof(EffectiveTextScale));
    }

    /// <summary>Follow every property the grid gave a value of its own.</summary>
    private void PullAll()
    {
        foreach (var (own, inner) in s_forwarded) Pull(own, inner);
    }

    private void Pull(BindableProperty own, BindableProperty inner)
    {
        object? value = _grid.GetValue(inner);
        if (Equals(GetValue(own), value)) return;
        bool nested = _pulling;
        _pulling = true;
        try { SetValue(own, value); }
        finally { _pulling = nested; }
    }


    // ── Columns ──

    /// <summary>Identifies the <see cref="Columns"/> bindable property.</summary>
    public static readonly BindableProperty ColumnsProperty =
        Forward(nameof(Columns), KumikoDataGrid.ColumnsProperty);

    /// <summary>The columns. Never null: assigning null sets an empty collection.</summary>
    public ObservableCollection<KumikoColumn> Columns
    {
        get => _grid.Columns;
        set => SetValue(ColumnsProperty, value);
    }

    // ── AutoGenerateColumns ──

    /// <summary>Identifies the <see cref="AutoGenerateColumns"/> bindable property.</summary>
    public static readonly BindableProperty AutoGenerateColumnsProperty =
        Forward(nameof(AutoGenerateColumns), KumikoDataGrid.AutoGenerateColumnsProperty);

    /// <summary>Whether, and when, columns are generated from the public properties of the items. A child collection gets no column.</summary>
    public KumikoAutoGenerateColumnsMode AutoGenerateColumns
    {
        get => (KumikoAutoGenerateColumnsMode)GetValue(AutoGenerateColumnsProperty);
        set => SetValue(AutoGenerateColumnsProperty, value);
    }

    // ── GridSelectionMode ──

    /// <summary>Identifies the <see cref="GridSelectionMode"/> bindable property.</summary>
    public static readonly BindableProperty GridSelectionModeProperty =
        Forward(nameof(GridSelectionMode), KumikoDataGrid.GridSelectionModeProperty);

    /// <summary>Which rows and cells the user can select.</summary>
    public KumikoSelectionMode GridSelectionMode
    {
        get => (KumikoSelectionMode)GetValue(GridSelectionModeProperty);
        set => SetValue(GridSelectionModeProperty, value);
    }

    // ── SelectedItem ──

    /// <summary>Identifies the <see cref="SelectedItem"/> bindable property.</summary>
    public static readonly BindableProperty SelectedItemProperty =
        Forward(nameof(SelectedItem), KumikoDataGrid.SelectedItemProperty);

    /// <summary>The primary selected item, or null. Setting it selects only that item, if it has a row. Collapsing a node deselects the items below it.</summary>
    public object? SelectedItem
    {
        get => (object?)GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    // ── SelectedItems ──

    /// <summary>Identifies the <see cref="SelectedItems"/> bindable property.</summary>
    public static readonly BindableProperty SelectedItemsProperty =
        Forward(nameof(SelectedItems), KumikoDataGrid.SelectedItemsProperty);

    /// <summary>The selected items: a collection the control owns, or your own list to have the control select its items and keep it updated.</summary>
    public IList? SelectedItems
    {
        get => (IList?)GetValue(SelectedItemsProperty);
        set => SetValue(SelectedItemsProperty, value);
    }

    // ── ShowSelectionColumn ──

    /// <summary>Identifies the <see cref="ShowSelectionColumn"/> bindable property.</summary>
    public static readonly BindableProperty ShowSelectionColumnProperty =
        Forward(nameof(ShowSelectionColumn), KumikoDataGrid.ShowSelectionColumnProperty);

    /// <summary>Whether a column of row check boxes, with a check-all box in its header, is shown first. It never holds the chevrons.</summary>
    public bool ShowSelectionColumn
    {
        get => (bool)GetValue(ShowSelectionColumnProperty);
        set => SetValue(ShowSelectionColumnProperty, value);
    }

    // ── IsReadOnly ──

    /// <summary>Identifies the <see cref="IsReadOnly"/> bindable property.</summary>
    public static readonly BindableProperty IsReadOnlyProperty =
        Forward(nameof(IsReadOnly), KumikoDataGrid.IsReadOnlyProperty);

    /// <summary>Whether no cell can be edited.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    // ── EditTriggers ──

    /// <summary>Identifies the <see cref="EditTriggers"/> bindable property.</summary>
    public static readonly BindableProperty EditTriggersProperty =
        Forward(nameof(EditTriggers), KumikoDataGrid.EditTriggersProperty);

    /// <summary>What starts the edit of a cell.</summary>
    public EditTrigger EditTriggers
    {
        get => (EditTrigger)GetValue(EditTriggersProperty);
        set => SetValue(EditTriggersProperty, value);
    }

    // ── AllowSorting ──

    /// <summary>Identifies the <see cref="AllowSorting"/> bindable property.</summary>
    public static readonly BindableProperty AllowSortingProperty =
        Forward(nameof(AllowSorting), KumikoDataGrid.AllowSortingProperty);

    /// <summary>Whether a tap on a header sorts. A tree sorts the children of each node among themselves.</summary>
    public bool AllowSorting
    {
        get => (bool)GetValue(AllowSortingProperty);
        set => SetValue(AllowSortingProperty, value);
    }

    // ── AllowFiltering ──

    /// <summary>Identifies the <see cref="AllowFiltering"/> bindable property.</summary>
    public static readonly BindableProperty AllowFilteringProperty =
        Forward(nameof(AllowFiltering), KumikoDataGrid.AllowFilteringProperty);

    /// <summary>Whether headers show filter icons. A filter keeps the ancestors of every match.</summary>
    public bool AllowFiltering
    {
        get => (bool)GetValue(AllowFilteringProperty);
        set => SetValue(AllowFilteringProperty, value);
    }

    // ── RowHeight ──

    /// <summary>Identifies the <see cref="RowHeight"/> bindable property.</summary>
    public static readonly BindableProperty RowHeightProperty =
        Forward(nameof(RowHeight), KumikoDataGrid.RowHeightProperty);

    /// <summary>The height of a row.</summary>
    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    // ── HeaderHeight ──

    /// <summary>Identifies the <see cref="HeaderHeight"/> bindable property.</summary>
    public static readonly BindableProperty HeaderHeightProperty =
        Forward(nameof(HeaderHeight), KumikoDataGrid.HeaderHeightProperty);

    /// <summary>The height of the column headers.</summary>
    public double HeaderHeight
    {
        get => (double)GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    // ── FrozenRowCount ──

    /// <summary>Identifies the <see cref="FrozenRowCount"/> bindable property.</summary>
    public static readonly BindableProperty FrozenRowCountProperty =
        Forward(nameof(FrozenRowCount), KumikoDataGrid.FrozenRowCountProperty);

    /// <summary>The number of rows that stay at the top while the others scroll.</summary>
    public int FrozenRowCount
    {
        get => (int)GetValue(FrozenRowCountProperty);
        set => SetValue(FrozenRowCountProperty, value);
    }

    // ── ShowHorizontalGridLines ──

    /// <summary>Identifies the <see cref="ShowHorizontalGridLines"/> bindable property.</summary>
    public static readonly BindableProperty ShowHorizontalGridLinesProperty =
        Forward(nameof(ShowHorizontalGridLines), KumikoDataGrid.ShowHorizontalGridLinesProperty);

    /// <summary>Whether lines are drawn between rows. Null (the default) keeps the value of the style.</summary>
    public bool? ShowHorizontalGridLines
    {
        get => (bool?)GetValue(ShowHorizontalGridLinesProperty);
        set => SetValue(ShowHorizontalGridLinesProperty, value);
    }

    // ── ShowVerticalGridLines ──

    /// <summary>Identifies the <see cref="ShowVerticalGridLines"/> bindable property.</summary>
    public static readonly BindableProperty ShowVerticalGridLinesProperty =
        Forward(nameof(ShowVerticalGridLines), KumikoDataGrid.ShowVerticalGridLinesProperty);

    /// <summary>Whether lines are drawn between columns. Null (the default) keeps the value of the style.</summary>
    public bool? ShowVerticalGridLines
    {
        get => (bool?)GetValue(ShowVerticalGridLinesProperty);
        set => SetValue(ShowVerticalGridLinesProperty, value);
    }

    // ── SearchText ──

    /// <summary>Identifies the <see cref="SearchText"/> bindable property.</summary>
    public static readonly BindableProperty SearchTextProperty =
        Forward(nameof(SearchText), KumikoDataGrid.SearchTextProperty);

    /// <summary>The text the search looks for; empty (the default) for none. Matching cells are highlighted.</summary>
    public string SearchText
    {
        get => _grid.SearchText;
        set => SetValue(SearchTextProperty, value);
    }

    // ── SearchFiltersRows ──

    /// <summary>Identifies the <see cref="SearchFiltersRows"/> bindable property.</summary>
    public static readonly BindableProperty SearchFiltersRowsProperty =
        Forward(nameof(SearchFiltersRows), KumikoDataGrid.SearchFiltersRowsProperty);

    /// <summary>Whether the search also hides the rows without a match. The ancestors of a match stay.</summary>
    public bool SearchFiltersRows
    {
        get => (bool)GetValue(SearchFiltersRowsProperty);
        set => SetValue(SearchFiltersRowsProperty, value);
    }

    // ── AllowSearchPanel ──

    /// <summary>Identifies the <see cref="AllowSearchPanel"/> bindable property.</summary>
    public static readonly BindableProperty AllowSearchPanelProperty =
        Forward(nameof(AllowSearchPanel), KumikoDataGrid.AllowSearchPanelProperty);

    /// <summary>Whether Ctrl+F or Cmd+F opens the search panel.</summary>
    public bool AllowSearchPanel
    {
        get => (bool)GetValue(AllowSearchPanelProperty);
        set => SetValue(AllowSearchPanelProperty, value);
    }

    // ── TableSummaryRows ──

    /// <summary>Identifies the <see cref="TableSummaryRows"/> bindable property.</summary>
    public static readonly BindableProperty TableSummaryRowsProperty =
        Forward(nameof(TableSummaryRows), KumikoDataGrid.TableSummaryRowsProperty);

    /// <summary>The summary rows above and below the rows. Every node that matches the filter counts, whether or not its ancestors are expanded.</summary>
    public ObservableCollection<TableSummaryRow> TableSummaryRows
    {
        get => _grid.TableSummaryRows;
        set => SetValue(TableSummaryRowsProperty, value);
    }

    // ── BackgroundRebuildThreshold ──

    /// <summary>Identifies the <see cref="BackgroundRebuildThreshold"/> bindable property.</summary>
    public static readonly BindableProperty BackgroundRebuildThresholdProperty =
        Forward(nameof(BackgroundRebuildThreshold), KumikoDataGrid.BackgroundRebuildThresholdProperty);

    /// <summary>The number of items from which sorting and filtering run on a worker thread.</summary>
    public int BackgroundRebuildThreshold
    {
        get => (int)GetValue(BackgroundRebuildThresholdProperty);
        set => SetValue(BackgroundRebuildThresholdProperty, value);
    }

    // ── Theme ──

    /// <summary>Identifies the <see cref="Theme"/> bindable property.</summary>
    public static readonly BindableProperty ThemeProperty =
        Forward(nameof(Theme), KumikoDataGrid.ThemeProperty);

    /// <summary>The built-in theme. Assigning it replaces <see cref="GridStyle"/> and turns <see cref="FollowSystemTheme"/> off.</summary>
    public KumikoThemeMode Theme
    {
        get => _grid.Theme;
        set => SetValue(ThemeProperty, value);
    }

    // ── GridStyle ──

    /// <summary>Identifies the <see cref="GridStyle"/> bindable property.</summary>
    public static readonly BindableProperty GridStyleProperty =
        Forward(nameof(GridStyle), KumikoDataGrid.GridStyleProperty);

    /// <summary>The style: colors, fonts, padding and icons. Assigning it turns <see cref="FollowSystemTheme"/> off. Reading never returns null.</summary>
    public KumikoStyle GridStyle
    {
        get => _grid.GridStyle;
        set
        {
            _grid.GridStyle = value; // also when equal: it is still an explicit assignment
            SetValue(GridStyleProperty, value);
        }
    }

    // ── FollowSystemTheme ──

    /// <summary>Identifies the <see cref="FollowSystemTheme"/> bindable property.</summary>
    public static readonly BindableProperty FollowSystemThemeProperty =
        Forward(nameof(FollowSystemTheme), KumikoDataGrid.FollowSystemThemeProperty);

    /// <summary>Whether the control follows the light or dark theme of the system.</summary>
    public bool FollowSystemTheme
    {
        get => _grid.FollowSystemTheme;
        set => SetValue(FollowSystemThemeProperty, value);
    }

    // ── FollowSystemContrast ──

    /// <summary>Identifies the <see cref="FollowSystemContrast"/> bindable property.</summary>
    public static readonly BindableProperty FollowSystemContrastProperty =
        Forward(nameof(FollowSystemContrast), KumikoDataGrid.FollowSystemContrastProperty);

    /// <summary>
    /// Whether the control switches to the high contrast theme while the system asks for higher contrast and it follows the
    /// system theme (<see cref="KumikoDataGrid.FollowSystemContrast"/>). True by default.
    /// </summary>
    public bool FollowSystemContrast
    {
        get => (bool)GetValue(FollowSystemContrastProperty);
        set => SetValue(FollowSystemContrastProperty, value);
    }

    // ── TextScaling ──

    /// <summary>Identifies the <see cref="TextScaling"/> bindable property.</summary>
    public static readonly BindableProperty TextScalingProperty =
        Forward(nameof(TextScaling), KumikoDataGrid.TextScalingProperty);

    /// <summary>Whether the text follows the system's text size (<see cref="KumikoDataGrid.TextScaling"/>). Off by default.</summary>
    public KumikoTextScaling TextScaling
    {
        get => (KumikoTextScaling)GetValue(TextScalingProperty);
        set => SetValue(TextScalingProperty, value);
    }

    // ── TextScale ──

    /// <summary>Identifies the <see cref="TextScale"/> bindable property.</summary>
    public static readonly BindableProperty TextScaleProperty =
        Forward(nameof(TextScale), KumikoDataGrid.TextScaleProperty);

    /// <summary>A factor for the size of the text and rows, on top of the system's (<see cref="KumikoDataGrid.TextScale"/>). 1 by default.</summary>
    public double TextScale
    {
        get => (double)GetValue(TextScaleProperty);
        set => SetValue(TextScaleProperty, value);
    }

    /// <summary>The factor the text is drawn at (<see cref="KumikoDataGrid.EffectiveTextScale"/>).</summary>
    public double EffectiveTextScale => _grid.EffectiveTextScale;

    // ── GridDescription ──

    /// <summary>Identifies the <see cref="GridDescription"/> bindable property.</summary>
    public static readonly BindableProperty GridDescriptionProperty =
        Forward(nameof(GridDescription), KumikoDataGrid.GridDescriptionProperty);

    /// <summary>The accessible name of the control. Null (the default) uses the localized name of a data grid.</summary>
    public string? GridDescription
    {
        get => (string?)GetValue(GridDescriptionProperty);
        set => SetValue(GridDescriptionProperty, value);
    }

    // ── AnnounceChanges ──

    /// <summary>Identifies the <see cref="AnnounceChanges"/> bindable property.</summary>
    public static readonly BindableProperty AnnounceChangesProperty =
        Forward(nameof(AnnounceChanges), KumikoDataGrid.AnnounceChangesProperty);

    /// <summary>Whether changes such as a new sort are announced to screen readers.</summary>
    public bool AnnounceChanges
    {
        get => (bool)GetValue(AnnounceChangesProperty);
        set => SetValue(AnnounceChangesProperty, value);
    }

    // ── LayoutStateKey ──

    /// <summary>Identifies the <see cref="LayoutStateKey"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateKeyProperty =
        Forward(nameof(LayoutStateKey), KumikoDataGrid.LayoutStateKeyProperty);

    /// <summary>The name the layout is saved and restored under by itself; null (the default) for neither. Set a key to turn it on.</summary>
    public string? LayoutStateKey
    {
        get => (string?)GetValue(LayoutStateKeyProperty);
        set => SetValue(LayoutStateKeyProperty, value);
    }

    // ── LayoutStateOptions ──

    /// <summary>Identifies the <see cref="LayoutStateOptions"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateOptionsProperty =
        Forward(nameof(LayoutStateOptions), KumikoDataGrid.LayoutStateOptionsProperty);

    /// <summary>The parts of the layout that are saved by themselves, and how items are named in it. Null saves the columns. The expansion of the nodes is the part <see cref="KumikoLayoutParts.GroupExpansion"/>; it needs an <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.</summary>
    public KumikoLayoutCaptureOptions? LayoutStateOptions
    {
        get => (KumikoLayoutCaptureOptions?)GetValue(LayoutStateOptionsProperty);
        set => SetValue(LayoutStateOptionsProperty, value);
    }

    // ── LayoutStateStore ──

    /// <summary>Identifies the <see cref="LayoutStateStore"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateStoreProperty =
        Forward(nameof(LayoutStateStore), KumikoDataGrid.LayoutStateStoreProperty);

    /// <summary>Where layouts are kept. Null (the default) uses the store of the platform.</summary>
    public IKumikoLayoutStore? LayoutStateStore
    {
        get => (IKumikoLayoutStore?)GetValue(LayoutStateStoreProperty);
        set => SetValue(LayoutStateStoreProperty, value);
    }

    // ── LayoutSaveDelay ──

    /// <summary>Identifies the <see cref="LayoutSaveDelay"/> bindable property.</summary>
    public static readonly BindableProperty LayoutSaveDelayProperty =
        Forward(nameof(LayoutSaveDelay), KumikoDataGrid.LayoutSaveDelayProperty);

    /// <summary>How long a change waits for a further one before the layout is saved.</summary>
    public TimeSpan LayoutSaveDelay
    {
        get => (TimeSpan)GetValue(LayoutSaveDelayProperty);
        set => SetValue(LayoutSaveDelayProperty, value);
    }
}
