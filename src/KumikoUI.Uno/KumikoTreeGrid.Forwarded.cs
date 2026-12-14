using System.Collections;
using System.Collections.ObjectModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The dependency properties that mean the same as on <see cref="KumikoDataGrid"/>: each is declared here under the same
/// name and default, and follows the property of the private grid the control draws through, in both directions.
/// </summary>
public partial class KumikoTreeGrid
{
    // Declared first: the property fields below fill it
    private static readonly List<(DependencyProperty Own, DependencyProperty Inner)> s_forwarded = new();

    private bool _pulling;

    /// <summary>Declares a property that forwards to <paramref name="inner"/> of the private grid.</summary>
    private static DependencyProperty Forward(string name, Type type, DependencyProperty inner, object? defaultValue)
    {
        DependencyProperty? own = null;
        own = DependencyProperty.Register(name, type, typeof(KumikoTreeGrid), new PropertyMetadata(defaultValue, (d, e) =>
        {
            var tree = (KumikoTreeGrid)d;
            if (tree._pulling) return;
            tree._grid.SetValue(inner, e.NewValue);
            tree.Pull(own!, inner); // what the grid made of it
        }));
        s_forwarded.Add((own, inner));
        return own;
    }

    /// <summary>Follow the grid's values, now and as they change.</summary>
    private void FollowGrid()
    {
        foreach (var (own, inner) in s_forwarded)
        {
            Pull(own, inner);
            _grid.RegisterPropertyChangedCallback(inner, (_, _) => Pull(own, inner));
        }
    }

    private void Pull(DependencyProperty own, DependencyProperty inner)
    {
        object? value = _grid.GetValue(inner);
        if (Equals(GetValue(own), value)) return;
        bool nested = _pulling;
        _pulling = true;
        try { SetValue(own, value); }
        finally { _pulling = nested; }
    }


    // ── Columns ──

    /// <summary>Identifies the <see cref="Columns"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnsProperty =
        Forward(nameof(Columns), typeof(ObservableCollection<KumikoColumn>), KumikoDataGrid.ColumnsProperty, null);

    /// <summary>The columns. Never null: assigning null sets an empty collection.</summary>
    public ObservableCollection<KumikoColumn> Columns
    {
        get => _grid.Columns;
        set => SetValue(ColumnsProperty, value);
    }

    // ── AutoGenerateColumns ──

    /// <summary>Identifies the <see cref="AutoGenerateColumns"/> dependency property.</summary>
    public static readonly DependencyProperty AutoGenerateColumnsProperty =
        Forward(nameof(AutoGenerateColumns), typeof(KumikoAutoGenerateColumnsMode), KumikoDataGrid.AutoGenerateColumnsProperty, KumikoAutoGenerateColumnsMode.None);

    /// <summary>Whether, and when, columns are generated from the public properties of the items. A child collection gets no column.</summary>
    public KumikoAutoGenerateColumnsMode AutoGenerateColumns
    {
        get => (KumikoAutoGenerateColumnsMode)GetValue(AutoGenerateColumnsProperty);
        set => SetValue(AutoGenerateColumnsProperty, value);
    }

    // ── GridSelectionMode ──

    /// <summary>Identifies the <see cref="GridSelectionMode"/> dependency property.</summary>
    public static readonly DependencyProperty GridSelectionModeProperty =
        Forward(nameof(GridSelectionMode), typeof(KumikoSelectionMode), KumikoDataGrid.GridSelectionModeProperty, KumikoSelectionMode.Extended);

    /// <summary>Which rows and cells the user can select.</summary>
    public KumikoSelectionMode GridSelectionMode
    {
        get => (KumikoSelectionMode)GetValue(GridSelectionModeProperty);
        set => SetValue(GridSelectionModeProperty, value);
    }

    // ── SelectedItem ──

    /// <summary>Identifies the <see cref="SelectedItem"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedItemProperty =
        Forward(nameof(SelectedItem), typeof(object), KumikoDataGrid.SelectedItemProperty, null);

    /// <summary>The primary selected item, or null. Setting it selects only that item, if it has a row. Collapsing a node deselects the items below it.</summary>
    public object? SelectedItem
    {
        get => (object?)GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    // ── SelectedItems ──

    /// <summary>Identifies the <see cref="SelectedItems"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedItemsProperty =
        Forward(nameof(SelectedItems), typeof(IList), KumikoDataGrid.SelectedItemsProperty, null);

    /// <summary>The selected items: a collection the control owns, or your own list to have the control select its items and keep it updated.</summary>
    public IList? SelectedItems
    {
        get => (IList?)GetValue(SelectedItemsProperty);
        set => SetValue(SelectedItemsProperty, value);
    }

    // ── ShowSelectionColumn ──

    /// <summary>Identifies the <see cref="ShowSelectionColumn"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSelectionColumnProperty =
        Forward(nameof(ShowSelectionColumn), typeof(bool), KumikoDataGrid.ShowSelectionColumnProperty, false);

    /// <summary>Whether a column of row check boxes, with a check-all box in its header, is shown first. It never holds the chevrons.</summary>
    public bool ShowSelectionColumn
    {
        get => (bool)GetValue(ShowSelectionColumnProperty);
        set => SetValue(ShowSelectionColumnProperty, value);
    }

    // ── IsReadOnly ──

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty =
        Forward(nameof(IsReadOnly), typeof(bool), KumikoDataGrid.IsReadOnlyProperty, false);

    /// <summary>Whether no cell can be edited.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    // ── EditTriggers ──

    /// <summary>Identifies the <see cref="EditTriggers"/> dependency property.</summary>
    public static readonly DependencyProperty EditTriggersProperty =
        Forward(nameof(EditTriggers), typeof(EditTrigger), KumikoDataGrid.EditTriggersProperty, EditTrigger.Default);

    /// <summary>What starts the edit of a cell.</summary>
    public EditTrigger EditTriggers
    {
        get => (EditTrigger)GetValue(EditTriggersProperty);
        set => SetValue(EditTriggersProperty, value);
    }

    // ── AllowSorting ──

    /// <summary>Identifies the <see cref="AllowSorting"/> dependency property.</summary>
    public static readonly DependencyProperty AllowSortingProperty =
        Forward(nameof(AllowSorting), typeof(bool), KumikoDataGrid.AllowSortingProperty, true);

    /// <summary>Whether a tap on a header sorts. A tree sorts the children of each node among themselves.</summary>
    public bool AllowSorting
    {
        get => (bool)GetValue(AllowSortingProperty);
        set => SetValue(AllowSortingProperty, value);
    }

    // ── AllowFiltering ──

    /// <summary>Identifies the <see cref="AllowFiltering"/> dependency property.</summary>
    public static readonly DependencyProperty AllowFilteringProperty =
        Forward(nameof(AllowFiltering), typeof(bool), KumikoDataGrid.AllowFilteringProperty, true);

    /// <summary>Whether headers show filter icons. A filter keeps the ancestors of every match.</summary>
    public bool AllowFiltering
    {
        get => (bool)GetValue(AllowFilteringProperty);
        set => SetValue(AllowFilteringProperty, value);
    }

    // ── RowHeight ──

    /// <summary>Identifies the <see cref="RowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowHeightProperty =
        Forward(nameof(RowHeight), typeof(double), KumikoDataGrid.RowHeightProperty, 36d);

    /// <summary>The height of a row.</summary>
    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    // ── HeaderHeight ──

    /// <summary>Identifies the <see cref="HeaderHeight"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderHeightProperty =
        Forward(nameof(HeaderHeight), typeof(double), KumikoDataGrid.HeaderHeightProperty, 40d);

    /// <summary>The height of the column headers.</summary>
    public double HeaderHeight
    {
        get => (double)GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    // ── FrozenRowCount ──

    /// <summary>Identifies the <see cref="FrozenRowCount"/> dependency property.</summary>
    public static readonly DependencyProperty FrozenRowCountProperty =
        Forward(nameof(FrozenRowCount), typeof(int), KumikoDataGrid.FrozenRowCountProperty, 0);

    /// <summary>The number of rows that stay at the top while the others scroll.</summary>
    public int FrozenRowCount
    {
        get => (int)GetValue(FrozenRowCountProperty);
        set => SetValue(FrozenRowCountProperty, value);
    }

    // ── ShowHorizontalGridLines ──

    /// <summary>Identifies the <see cref="ShowHorizontalGridLines"/> dependency property.</summary>
    public static readonly DependencyProperty ShowHorizontalGridLinesProperty =
        Forward(nameof(ShowHorizontalGridLines), typeof(bool?), KumikoDataGrid.ShowHorizontalGridLinesProperty, null);

    /// <summary>Whether lines are drawn between rows. Null (the default) keeps the value of the style.</summary>
    public bool? ShowHorizontalGridLines
    {
        get => (bool?)GetValue(ShowHorizontalGridLinesProperty);
        set => SetValue(ShowHorizontalGridLinesProperty, value);
    }

    // ── ShowVerticalGridLines ──

    /// <summary>Identifies the <see cref="ShowVerticalGridLines"/> dependency property.</summary>
    public static readonly DependencyProperty ShowVerticalGridLinesProperty =
        Forward(nameof(ShowVerticalGridLines), typeof(bool?), KumikoDataGrid.ShowVerticalGridLinesProperty, null);

    /// <summary>Whether lines are drawn between columns. Null (the default) keeps the value of the style.</summary>
    public bool? ShowVerticalGridLines
    {
        get => (bool?)GetValue(ShowVerticalGridLinesProperty);
        set => SetValue(ShowVerticalGridLinesProperty, value);
    }

    // ── SearchText ──

    /// <summary>Identifies the <see cref="SearchText"/> dependency property.</summary>
    public static readonly DependencyProperty SearchTextProperty =
        Forward(nameof(SearchText), typeof(string), KumikoDataGrid.SearchTextProperty, string.Empty);

    /// <summary>The text the search looks for; empty (the default) for none. Matching cells are highlighted.</summary>
    public string SearchText
    {
        get => _grid.SearchText;
        set => SetValue(SearchTextProperty, value);
    }

    // ── SearchFiltersRows ──

    /// <summary>Identifies the <see cref="SearchFiltersRows"/> dependency property.</summary>
    public static readonly DependencyProperty SearchFiltersRowsProperty =
        Forward(nameof(SearchFiltersRows), typeof(bool), KumikoDataGrid.SearchFiltersRowsProperty, false);

    /// <summary>Whether the search also hides the rows without a match. The ancestors of a match stay.</summary>
    public bool SearchFiltersRows
    {
        get => (bool)GetValue(SearchFiltersRowsProperty);
        set => SetValue(SearchFiltersRowsProperty, value);
    }

    // ── AllowSearchPanel ──

    /// <summary>Identifies the <see cref="AllowSearchPanel"/> dependency property.</summary>
    public static readonly DependencyProperty AllowSearchPanelProperty =
        Forward(nameof(AllowSearchPanel), typeof(bool), KumikoDataGrid.AllowSearchPanelProperty, false);

    /// <summary>Whether Ctrl+F or Cmd+F opens the search panel.</summary>
    public bool AllowSearchPanel
    {
        get => (bool)GetValue(AllowSearchPanelProperty);
        set => SetValue(AllowSearchPanelProperty, value);
    }

    // ── TableSummaryRows ──

    /// <summary>Identifies the <see cref="TableSummaryRows"/> dependency property.</summary>
    public static readonly DependencyProperty TableSummaryRowsProperty =
        Forward(nameof(TableSummaryRows), typeof(ObservableCollection<TableSummaryRow>), KumikoDataGrid.TableSummaryRowsProperty, null);

    /// <summary>The summary rows above and below the rows. Every node that matches the filter counts, whether or not its ancestors are expanded.</summary>
    public ObservableCollection<TableSummaryRow> TableSummaryRows
    {
        get => _grid.TableSummaryRows;
        set => SetValue(TableSummaryRowsProperty, value);
    }

    // ── BackgroundRebuildThreshold ──

    /// <summary>Identifies the <see cref="BackgroundRebuildThreshold"/> dependency property.</summary>
    public static readonly DependencyProperty BackgroundRebuildThresholdProperty =
        Forward(nameof(BackgroundRebuildThreshold), typeof(int), KumikoDataGrid.BackgroundRebuildThresholdProperty, KumikoSource.DefaultBackgroundRebuildThreshold);

    /// <summary>The number of items from which sorting and filtering run on a worker thread.</summary>
    public int BackgroundRebuildThreshold
    {
        get => (int)GetValue(BackgroundRebuildThresholdProperty);
        set => SetValue(BackgroundRebuildThresholdProperty, value);
    }

    // ── Theme ──

    /// <summary>Identifies the <see cref="Theme"/> dependency property.</summary>
    public static readonly DependencyProperty ThemeProperty =
        Forward(nameof(Theme), typeof(KumikoThemeMode), KumikoDataGrid.ThemeProperty, KumikoThemeMode.Light);

    /// <summary>The built-in theme. Assigning it replaces <see cref="GridStyle"/> and turns <see cref="FollowSystemTheme"/> off.</summary>
    public KumikoThemeMode Theme
    {
        get => _grid.Theme;
        set
        {
            _grid.Theme = value; // also when equal: it is still an explicit assignment
            SetValue(ThemeProperty, value);
        }
    }

    // ── GridStyle ──

    /// <summary>Identifies the <see cref="GridStyle"/> dependency property.</summary>
    public static readonly DependencyProperty GridStyleProperty =
        Forward(nameof(GridStyle), typeof(KumikoStyle), KumikoDataGrid.GridStyleProperty, null);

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

    /// <summary>Identifies the <see cref="FollowSystemTheme"/> dependency property.</summary>
    public static readonly DependencyProperty FollowSystemThemeProperty =
        Forward(nameof(FollowSystemTheme), typeof(bool), KumikoDataGrid.FollowSystemThemeProperty, true);

    /// <summary>Whether the control follows the light or dark theme of the system.</summary>
    public bool FollowSystemTheme
    {
        get => _grid.FollowSystemTheme;
        set
        {
            _grid.FollowSystemTheme = value; // also when equal: it is still an explicit assignment
            SetValue(FollowSystemThemeProperty, value);
        }
    }

    // ── FollowSystemContrast ──

    /// <summary>Identifies the <see cref="FollowSystemContrast"/> dependency property.</summary>
    public static readonly DependencyProperty FollowSystemContrastProperty =
        Forward(nameof(FollowSystemContrast), typeof(bool), KumikoDataGrid.FollowSystemContrastProperty, true);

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

    /// <summary>Identifies the <see cref="TextScaling"/> dependency property.</summary>
    public static readonly DependencyProperty TextScalingProperty =
        Forward(nameof(TextScaling), typeof(KumikoTextScaling), KumikoDataGrid.TextScalingProperty, KumikoTextScaling.None);

    /// <summary>Whether the text follows the system's text size (<see cref="KumikoDataGrid.TextScaling"/>). Off by default.</summary>
    public KumikoTextScaling TextScaling
    {
        get => (KumikoTextScaling)GetValue(TextScalingProperty);
        set => SetValue(TextScalingProperty, value);
    }

    // ── TextScale ──

    /// <summary>Identifies the <see cref="TextScale"/> dependency property.</summary>
    public static readonly DependencyProperty TextScaleProperty =
        Forward(nameof(TextScale), typeof(double), KumikoDataGrid.TextScaleProperty, 1d);

    /// <summary>A factor for the size of the text and rows, on top of the system's (<see cref="KumikoDataGrid.TextScale"/>). 1 by default.</summary>
    public double TextScale
    {
        get => (double)GetValue(TextScaleProperty);
        set => SetValue(TextScaleProperty, value);
    }

    /// <summary>The factor the text is drawn at (<see cref="KumikoDataGrid.EffectiveTextScale"/>).</summary>
    public double EffectiveTextScale => _grid.EffectiveTextScale;

    // ── GridDescription ──

    /// <summary>Identifies the <see cref="GridDescription"/> dependency property.</summary>
    public static readonly DependencyProperty GridDescriptionProperty =
        Forward(nameof(GridDescription), typeof(string), KumikoDataGrid.GridDescriptionProperty, null);

    /// <summary>The accessible name of the control. Null (the default) uses the localized name of a data grid.</summary>
    public string? GridDescription
    {
        get => (string?)GetValue(GridDescriptionProperty);
        set => SetValue(GridDescriptionProperty, value);
    }

    // ── AnnounceChanges ──

    /// <summary>Identifies the <see cref="AnnounceChanges"/> dependency property.</summary>
    public static readonly DependencyProperty AnnounceChangesProperty =
        Forward(nameof(AnnounceChanges), typeof(bool), KumikoDataGrid.AnnounceChangesProperty, true);

    /// <summary>Whether changes such as a new sort are announced to screen readers.</summary>
    public bool AnnounceChanges
    {
        get => (bool)GetValue(AnnounceChangesProperty);
        set => SetValue(AnnounceChangesProperty, value);
    }

    // ── LayoutStateKey ──

    /// <summary>Identifies the <see cref="LayoutStateKey"/> dependency property.</summary>
    public static readonly DependencyProperty LayoutStateKeyProperty =
        Forward(nameof(LayoutStateKey), typeof(string), KumikoDataGrid.LayoutStateKeyProperty, null);

    /// <summary>The name the layout is saved and restored under by itself; null (the default) for neither. Set a key to turn it on.</summary>
    public string? LayoutStateKey
    {
        get => (string?)GetValue(LayoutStateKeyProperty);
        set => SetValue(LayoutStateKeyProperty, value);
    }

    // ── LayoutStateOptions ──

    /// <summary>Identifies the <see cref="LayoutStateOptions"/> dependency property.</summary>
    public static readonly DependencyProperty LayoutStateOptionsProperty =
        Forward(nameof(LayoutStateOptions), typeof(KumikoLayoutCaptureOptions), KumikoDataGrid.LayoutStateOptionsProperty, null);

    /// <summary>The parts of the layout that are saved by themselves, and how items are named in it. Null saves the columns. The expansion of the nodes is the part <see cref="KumikoLayoutParts.GroupExpansion"/>; it needs an <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.</summary>
    public KumikoLayoutCaptureOptions? LayoutStateOptions
    {
        get => (KumikoLayoutCaptureOptions?)GetValue(LayoutStateOptionsProperty);
        set => SetValue(LayoutStateOptionsProperty, value);
    }

    // ── LayoutStateStore ──

    /// <summary>Identifies the <see cref="LayoutStateStore"/> dependency property.</summary>
    public static readonly DependencyProperty LayoutStateStoreProperty =
        Forward(nameof(LayoutStateStore), typeof(IKumikoLayoutStore), KumikoDataGrid.LayoutStateStoreProperty, null);

    /// <summary>Where layouts are kept. Null (the default) uses the store of the platform.</summary>
    public IKumikoLayoutStore? LayoutStateStore
    {
        get => (IKumikoLayoutStore?)GetValue(LayoutStateStoreProperty);
        set => SetValue(LayoutStateStoreProperty, value);
    }

    // ── LayoutSaveDelay ──

    /// <summary>Identifies the <see cref="LayoutSaveDelay"/> dependency property.</summary>
    public static readonly DependencyProperty LayoutSaveDelayProperty =
        Forward(nameof(LayoutSaveDelay), typeof(TimeSpan), KumikoDataGrid.LayoutSaveDelayProperty, TimeSpan.FromMilliseconds(500));

    /// <summary>How long a change waits for a further one before the layout is saved.</summary>
    public TimeSpan LayoutSaveDelay
    {
        get => (TimeSpan)GetValue(LayoutSaveDelayProperty);
        set => SetValue(LayoutSaveDelayProperty, value);
    }
}
