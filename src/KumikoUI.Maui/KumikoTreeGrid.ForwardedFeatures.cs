using System.Collections.ObjectModel;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// More of the properties that mean the same as on <see cref="KumikoDataGrid"/>: the filter row and panel, header bands,
/// cell selection and paste, read-only cells, row edits and undo, row heights and details, tooltips, skeleton rows and zoom.
/// </summary>
/// <remarks>
/// Left out because a hierarchy refuses them: grouping and its panel, the new-item row, pinned items, paging, virtual,
/// remote and incremental sources, and dragging rows.
/// </remarks>
public partial class KumikoTreeGrid
{
    // ── Filtering ──

    /// <summary>Identifies the <see cref="ShowFilterRow"/> bindable property.</summary>
    public static readonly BindableProperty ShowFilterRowProperty = Forward(nameof(ShowFilterRow), KumikoDataGrid.ShowFilterRowProperty);

    /// <inheritdoc cref="KumikoDataGrid.ShowFilterRow"/>
    public bool? ShowFilterRow
    {
        get => (bool?)GetValue(ShowFilterRowProperty);
        set => SetValue(ShowFilterRowProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterRowDelay"/> bindable property.</summary>
    public static readonly BindableProperty FilterRowDelayProperty = Forward(nameof(FilterRowDelay), KumikoDataGrid.FilterRowDelayProperty);

    /// <inheritdoc cref="KumikoDataGrid.FilterRowDelay"/>
    public TimeSpan FilterRowDelay
    {
        get => (TimeSpan)GetValue(FilterRowDelayProperty);
        set => SetValue(FilterRowDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterPanelVisibility"/> bindable property.</summary>
    public static readonly BindableProperty FilterPanelVisibilityProperty = Forward(nameof(FilterPanelVisibility), KumikoDataGrid.FilterPanelVisibilityProperty);

    /// <inheritdoc cref="KumikoDataGrid.FilterPanelVisibility"/>
    public KumikoFilterPanelVisibility? FilterPanelVisibility
    {
        get => (KumikoFilterPanelVisibility?)GetValue(FilterPanelVisibilityProperty);
        set => SetValue(FilterPanelVisibilityProperty, value);
    }

    // ── Columns and headers ──

    /// <summary>Identifies the <see cref="ColumnBands"/> bindable property.</summary>
    public static readonly BindableProperty ColumnBandsProperty = Forward(nameof(ColumnBands), KumikoDataGrid.ColumnBandsProperty);

    /// <inheritdoc cref="KumikoDataGrid.ColumnBands"/>
    public ObservableCollection<KumikoColumnBand> ColumnBands
    {
        get => _grid.ColumnBands;
        set => SetValue(ColumnBandsProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderTextWrap"/> bindable property.</summary>
    public static readonly BindableProperty HeaderTextWrapProperty = Forward(nameof(HeaderTextWrap), KumikoDataGrid.HeaderTextWrapProperty);

    /// <inheritdoc cref="KumikoDataGrid.HeaderTextWrap"/>
    public KumikoTextWrap? HeaderTextWrap
    {
        get => (KumikoTextWrap?)GetValue(HeaderTextWrapProperty);
        set => SetValue(HeaderTextWrapProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoHeaderHeight"/> bindable property.</summary>
    public static readonly BindableProperty AutoHeaderHeightProperty = Forward(nameof(AutoHeaderHeight), KumikoDataGrid.AutoHeaderHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.AutoHeaderHeight"/>
    public bool? AutoHeaderHeight
    {
        get => (bool?)GetValue(AutoHeaderHeightProperty);
        set => SetValue(AutoHeaderHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowColumnFreezing"/> bindable property.</summary>
    public static readonly BindableProperty AllowColumnFreezingProperty = Forward(nameof(AllowColumnFreezing), KumikoDataGrid.AllowColumnFreezingProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowColumnFreezing"/>
    public bool AllowColumnFreezing
    {
        get => (bool)GetValue(AllowColumnFreezingProperty);
        set => SetValue(AllowColumnFreezingProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowHeaderKeyboardNavigation"/> bindable property.</summary>
    public static readonly BindableProperty AllowHeaderKeyboardNavigationProperty = Forward(nameof(AllowHeaderKeyboardNavigation), KumikoDataGrid.AllowHeaderKeyboardNavigationProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowHeaderKeyboardNavigation"/>
    public bool AllowHeaderKeyboardNavigation
    {
        get => (bool)GetValue(AllowHeaderKeyboardNavigationProperty);
        set => SetValue(AllowHeaderKeyboardNavigationProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderClickAction"/> bindable property.</summary>
    public static readonly BindableProperty HeaderClickActionProperty = Forward(nameof(HeaderClickAction), KumikoDataGrid.HeaderClickActionProperty);

    /// <inheritdoc cref="KumikoDataGrid.HeaderClickAction"/>
    public KumikoHeaderClickAction HeaderClickAction
    {
        get => (KumikoHeaderClickAction)GetValue(HeaderClickActionProperty);
        set => SetValue(HeaderClickActionProperty, value);
    }

    // ── Selection and clipboard ──

    /// <summary>Identifies the <see cref="GridSelectionUnit"/> bindable property.</summary>
    public static readonly BindableProperty GridSelectionUnitProperty = Forward(nameof(GridSelectionUnit), KumikoDataGrid.GridSelectionUnitProperty);

    /// <inheritdoc cref="KumikoDataGrid.GridSelectionUnit"/>
    public KumikoSelectionUnit GridSelectionUnit
    {
        get => (KumikoSelectionUnit)GetValue(GridSelectionUnitProperty);
        set => SetValue(GridSelectionUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowPasting"/> bindable property.</summary>
    public static readonly BindableProperty AllowPastingProperty = Forward(nameof(AllowPasting), KumikoDataGrid.AllowPastingProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowPasting"/>
    public bool AllowPasting
    {
        get => (bool)GetValue(AllowPastingProperty);
        set => SetValue(AllowPastingProperty, value);
    }

    /// <summary>Identifies the <see cref="PasteErrorBehavior"/> bindable property.</summary>
    public static readonly BindableProperty PasteErrorBehaviorProperty = Forward(nameof(PasteErrorBehavior), KumikoDataGrid.PasteErrorBehaviorProperty);

    /// <inheritdoc cref="KumikoDataGrid.PasteErrorBehavior"/>
    public KumikoPasteErrorBehavior PasteErrorBehavior
    {
        get => (KumikoPasteErrorBehavior)GetValue(PasteErrorBehaviorProperty);
        set => SetValue(PasteErrorBehaviorProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowCellClearing"/> bindable property.</summary>
    public static readonly BindableProperty AllowCellClearingProperty = Forward(nameof(AllowCellClearing), KumikoDataGrid.AllowCellClearingProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowCellClearing"/>
    public bool AllowCellClearing
    {
        get => (bool)GetValue(AllowCellClearingProperty);
        set => SetValue(AllowCellClearingProperty, value);
    }

    // ── Editing ──

    /// <summary>Identifies the <see cref="CellReadOnlyResolver"/> bindable property.</summary>
    public static readonly BindableProperty CellReadOnlyResolverProperty = Forward(nameof(CellReadOnlyResolver), KumikoDataGrid.CellReadOnlyResolverProperty);

    /// <inheritdoc cref="KumikoDataGrid.CellReadOnlyResolver"/>
    public Func<object, KumikoColumn, bool>? CellReadOnlyResolver
    {
        get => (Func<object, KumikoColumn, bool>?)GetValue(CellReadOnlyResolverProperty);
        set => SetValue(CellReadOnlyResolverProperty, value);
    }

    /// <summary>Identifies the <see cref="EditCommitUnit"/> bindable property.</summary>
    public static readonly BindableProperty EditCommitUnitProperty = Forward(nameof(EditCommitUnit), KumikoDataGrid.EditCommitUnitProperty);

    /// <inheritdoc cref="KumikoDataGrid.EditCommitUnit"/>
    public KumikoEditCommitUnit EditCommitUnit
    {
        get => (KumikoEditCommitUnit)GetValue(EditCommitUnitProperty);
        set => SetValue(EditCommitUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="CommitRowEditOnFocusLoss"/> bindable property.</summary>
    public static readonly BindableProperty CommitRowEditOnFocusLossProperty = Forward(nameof(CommitRowEditOnFocusLoss), KumikoDataGrid.CommitRowEditOnFocusLossProperty);

    /// <inheritdoc cref="KumikoDataGrid.CommitRowEditOnFocusLoss"/>
    public bool CommitRowEditOnFocusLoss
    {
        get => (bool)GetValue(CommitRowEditOnFocusLossProperty);
        set => SetValue(CommitRowEditOnFocusLossProperty, value);
    }

    /// <summary>Identifies the <see cref="IsUndoEnabled"/> bindable property.</summary>
    public static readonly BindableProperty IsUndoEnabledProperty = Forward(nameof(IsUndoEnabled), KumikoDataGrid.IsUndoEnabledProperty);

    /// <inheritdoc cref="KumikoDataGrid.IsUndoEnabled"/>
    public bool IsUndoEnabled
    {
        get => (bool)GetValue(IsUndoEnabledProperty);
        set => SetValue(IsUndoEnabledProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxUndoDepth"/> bindable property.</summary>
    public static readonly BindableProperty MaxUndoDepthProperty = Forward(nameof(MaxUndoDepth), KumikoDataGrid.MaxUndoDepthProperty);

    /// <inheritdoc cref="KumikoDataGrid.MaxUndoDepth"/>
    public int MaxUndoDepth
    {
        get => (int)GetValue(MaxUndoDepthProperty);
        set => SetValue(MaxUndoDepthProperty, value);
    }

    // ── Row heights ──

    /// <summary>Identifies the <see cref="RowHeightMode"/> bindable property.</summary>
    public static readonly BindableProperty RowHeightModeProperty = Forward(nameof(RowHeightMode), KumikoDataGrid.RowHeightModeProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowHeightMode"/>
    public KumikoRowHeightMode RowHeightMode
    {
        get => (KumikoRowHeightMode)GetValue(RowHeightModeProperty);
        set => SetValue(RowHeightModeProperty, value);
    }

    /// <summary>Identifies the <see cref="MinRowHeight"/> bindable property.</summary>
    public static readonly BindableProperty MinRowHeightProperty = Forward(nameof(MinRowHeight), KumikoDataGrid.MinRowHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.MinRowHeight"/>
    public double MinRowHeight
    {
        get => (double)GetValue(MinRowHeightProperty);
        set => SetValue(MinRowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxRowHeight"/> bindable property.</summary>
    public static readonly BindableProperty MaxRowHeightProperty = Forward(nameof(MaxRowHeight), KumikoDataGrid.MaxRowHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.MaxRowHeight"/>
    public double MaxRowHeight
    {
        get => (double)GetValue(MaxRowHeightProperty);
        set => SetValue(MaxRowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="CellVerticalPadding"/> bindable property.</summary>
    public static readonly BindableProperty CellVerticalPaddingProperty = Forward(nameof(CellVerticalPadding), KumikoDataGrid.CellVerticalPaddingProperty);

    /// <inheritdoc cref="KumikoDataGrid.CellVerticalPadding"/>
    public double CellVerticalPadding
    {
        get => (double)GetValue(CellVerticalPaddingProperty);
        set => SetValue(CellVerticalPaddingProperty, value);
    }

    /// <summary>Identifies the <see cref="RowHeightResolver"/> bindable property.</summary>
    public static readonly BindableProperty RowHeightResolverProperty = Forward(nameof(RowHeightResolver), KumikoDataGrid.RowHeightResolverProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowHeightResolver"/>
    public KumikoRowHeightResolver? RowHeightResolver
    {
        get => (KumikoRowHeightResolver?)GetValue(RowHeightResolverProperty);
        set => SetValue(RowHeightResolverProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowRowResize"/> bindable property.</summary>
    public static readonly BindableProperty AllowRowResizeProperty = Forward(nameof(AllowRowResize), KumikoDataGrid.AllowRowResizeProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowRowResize"/>
    public bool? AllowRowResize
    {
        get => (bool?)GetValue(AllowRowResizeProperty);
        set => SetValue(AllowRowResizeProperty, value);
    }

    // ── Row details ──

    /// <summary>Identifies the <see cref="RowDetailsRenderer"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsRendererProperty = Forward(nameof(RowDetailsRenderer), KumikoDataGrid.RowDetailsRendererProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsRenderer"/>
    public IKumikoRowDetailsRenderer? RowDetailsRenderer
    {
        get => (IKumikoRowDetailsRenderer?)GetValue(RowDetailsRendererProperty);
        set => SetValue(RowDetailsRendererProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsTriggers"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsTriggersProperty = Forward(nameof(RowDetailsTriggers), KumikoDataGrid.RowDetailsTriggersProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsTriggers"/>
    public KumikoRowDetailsTriggers RowDetailsTriggers
    {
        get => (KumikoRowDetailsTriggers)GetValue(RowDetailsTriggersProperty);
        set => SetValue(RowDetailsTriggersProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeightMode"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsHeightModeProperty = Forward(nameof(RowDetailsHeightMode), KumikoDataGrid.RowDetailsHeightModeProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsHeightMode"/>
    public KumikoRowDetailsHeightMode RowDetailsHeightMode
    {
        get => (KumikoRowDetailsHeightMode)GetValue(RowDetailsHeightModeProperty);
        set => SetValue(RowDetailsHeightModeProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeight"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsHeightProperty = Forward(nameof(RowDetailsHeight), KumikoDataGrid.RowDetailsHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsHeight"/>
    public double RowDetailsHeight
    {
        get => (double)GetValue(RowDetailsHeightProperty);
        set => SetValue(RowDetailsHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMinHeight"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsMinHeightProperty = Forward(nameof(RowDetailsMinHeight), KumikoDataGrid.RowDetailsMinHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsMinHeight"/>
    public double RowDetailsMinHeight
    {
        get => (double)GetValue(RowDetailsMinHeightProperty);
        set => SetValue(RowDetailsMinHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMaxHeight"/> bindable property.</summary>
    public static readonly BindableProperty RowDetailsMaxHeightProperty = Forward(nameof(RowDetailsMaxHeight), KumikoDataGrid.RowDetailsMaxHeightProperty);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsMaxHeight"/>
    public double RowDetailsMaxHeight
    {
        get => (double)GetValue(RowDetailsMaxHeightProperty);
        set => SetValue(RowDetailsMaxHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowMultipleRowDetails"/> bindable property.</summary>
    public static readonly BindableProperty AllowMultipleRowDetailsProperty = Forward(nameof(AllowMultipleRowDetails), KumikoDataGrid.AllowMultipleRowDetailsProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowMultipleRowDetails"/>
    public bool AllowMultipleRowDetails
    {
        get => (bool)GetValue(AllowMultipleRowDetailsProperty);
        set => SetValue(AllowMultipleRowDetailsProperty, value);
    }

    /// <summary>Identifies the <see cref="HasRowDetailsPredicate"/> bindable property.</summary>
    public static readonly BindableProperty HasRowDetailsPredicateProperty = Forward(nameof(HasRowDetailsPredicate), KumikoDataGrid.HasRowDetailsPredicateProperty);

    /// <inheritdoc cref="KumikoDataGrid.HasRowDetailsPredicate"/>
    public Func<object, bool>? HasRowDetailsPredicate
    {
        get => (Func<object, bool>?)GetValue(HasRowDetailsPredicateProperty);
        set => SetValue(HasRowDetailsPredicateProperty, value);
    }

    // ── Tooltips ──

    /// <summary>Identifies the <see cref="CellTooltipMode"/> bindable property.</summary>
    public static readonly BindableProperty CellTooltipModeProperty = Forward(nameof(CellTooltipMode), KumikoDataGrid.CellTooltipModeProperty);

    /// <inheritdoc cref="KumikoDataGrid.CellTooltipMode"/>
    public KumikoTooltipMode CellTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(CellTooltipModeProperty);
        set => SetValue(CellTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderTooltipMode"/> bindable property.</summary>
    public static readonly BindableProperty HeaderTooltipModeProperty = Forward(nameof(HeaderTooltipMode), KumikoDataGrid.HeaderTooltipModeProperty);

    /// <inheritdoc cref="KumikoDataGrid.HeaderTooltipMode"/>
    public KumikoTooltipMode HeaderTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(HeaderTooltipModeProperty);
        set => SetValue(HeaderTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="TooltipDelay"/> bindable property.</summary>
    public static readonly BindableProperty TooltipDelayProperty = Forward(nameof(TooltipDelay), KumikoDataGrid.TooltipDelayProperty);

    /// <inheritdoc cref="KumikoDataGrid.TooltipDelay"/>
    public TimeSpan TooltipDelay
    {
        get => (TimeSpan)GetValue(TooltipDelayProperty);
        set => SetValue(TooltipDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowTooltipOnLongPress"/> bindable property.</summary>
    public static readonly BindableProperty ShowTooltipOnLongPressProperty = Forward(nameof(ShowTooltipOnLongPress), KumikoDataGrid.ShowTooltipOnLongPressProperty);

    /// <inheritdoc cref="KumikoDataGrid.ShowTooltipOnLongPress"/>
    public bool ShowTooltipOnLongPress
    {
        get => (bool)GetValue(ShowTooltipOnLongPressProperty);
        set => SetValue(ShowTooltipOnLongPressProperty, value);
    }

    // ── Loading ──

    /// <summary>Identifies the <see cref="IsLoading"/> bindable property.</summary>
    public static readonly BindableProperty IsLoadingProperty = Forward(nameof(IsLoading), KumikoDataGrid.IsLoadingProperty);

    /// <inheritdoc cref="KumikoDataGrid.IsLoading"/>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowSkeletonRows"/> bindable property.</summary>
    public static readonly BindableProperty ShowSkeletonRowsProperty = Forward(nameof(ShowSkeletonRows), KumikoDataGrid.ShowSkeletonRowsProperty);

    /// <inheritdoc cref="KumikoDataGrid.ShowSkeletonRows"/>
    public bool ShowSkeletonRows
    {
        get => (bool)GetValue(ShowSkeletonRowsProperty);
        set => SetValue(ShowSkeletonRowsProperty, value);
    }

    // ── Zoom and accessibility ──

    /// <summary>Identifies the <see cref="ZoomFactor"/> bindable property.</summary>
    public static readonly BindableProperty ZoomFactorProperty = Forward(nameof(ZoomFactor), KumikoDataGrid.ZoomFactorProperty);

    /// <inheritdoc cref="KumikoDataGrid.ZoomFactor"/>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Identifies the <see cref="MinZoom"/> bindable property.</summary>
    public static readonly BindableProperty MinZoomProperty = Forward(nameof(MinZoom), KumikoDataGrid.MinZoomProperty);

    /// <inheritdoc cref="KumikoDataGrid.MinZoom"/>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxZoom"/> bindable property.</summary>
    public static readonly BindableProperty MaxZoomProperty = Forward(nameof(MaxZoom), KumikoDataGrid.MaxZoomProperty);

    /// <inheritdoc cref="KumikoDataGrid.MaxZoom"/>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowZoomGestures"/> bindable property.</summary>
    public static readonly BindableProperty AllowZoomGesturesProperty = Forward(nameof(AllowZoomGestures), KumikoDataGrid.AllowZoomGesturesProperty);

    /// <inheritdoc cref="KumikoDataGrid.AllowZoomGestures"/>
    public bool AllowZoomGestures
    {
        get => (bool)GetValue(AllowZoomGesturesProperty);
        set => SetValue(AllowZoomGesturesProperty, value);
    }

    /// <summary>Identifies the <see cref="AccessibilityTreeMode"/> bindable property.</summary>
    public static readonly BindableProperty AccessibilityTreeModeProperty = Forward(nameof(AccessibilityTreeMode), KumikoDataGrid.AccessibilityTreeModeProperty);

    /// <inheritdoc cref="KumikoDataGrid.AccessibilityTreeMode"/>
    public KumikoAccessibilityTreeMode AccessibilityTreeMode
    {
        get => (KumikoAccessibilityTreeMode)GetValue(AccessibilityTreeModeProperty);
        set => SetValue(AccessibilityTreeModeProperty, value);
    }
}
