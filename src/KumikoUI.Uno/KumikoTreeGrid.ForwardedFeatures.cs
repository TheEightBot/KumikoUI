using System.Collections.ObjectModel;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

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

    /// <summary>Identifies the <see cref="ShowFilterRow"/> dependency property.</summary>
    public static readonly DependencyProperty ShowFilterRowProperty =
        Forward(nameof(ShowFilterRow), typeof(bool?), KumikoDataGrid.ShowFilterRowProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.ShowFilterRow"/>
    public bool? ShowFilterRow
    {
        get => (bool?)GetValue(ShowFilterRowProperty);
        set => SetValue(ShowFilterRowProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterRowDelay"/> dependency property.</summary>
    public static readonly DependencyProperty FilterRowDelayProperty =
        Forward(nameof(FilterRowDelay), typeof(TimeSpan), KumikoDataGrid.FilterRowDelayProperty, KumikoInputController.DefaultFilterRowDelay);

    /// <inheritdoc cref="KumikoDataGrid.FilterRowDelay"/>
    public TimeSpan FilterRowDelay
    {
        get => (TimeSpan)GetValue(FilterRowDelayProperty);
        set => SetValue(FilterRowDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterPanelVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty FilterPanelVisibilityProperty =
        Forward(nameof(FilterPanelVisibility), typeof(KumikoFilterPanelVisibility?), KumikoDataGrid.FilterPanelVisibilityProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.FilterPanelVisibility"/>
    public KumikoFilterPanelVisibility? FilterPanelVisibility
    {
        get => (KumikoFilterPanelVisibility?)GetValue(FilterPanelVisibilityProperty);
        set => SetValue(FilterPanelVisibilityProperty, value);
    }

    // ── Columns and headers ──

    /// <summary>Identifies the <see cref="ColumnBands"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnBandsProperty =
        Forward(nameof(ColumnBands), typeof(ObservableCollection<KumikoColumnBand>), KumikoDataGrid.ColumnBandsProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.ColumnBands"/>
    public ObservableCollection<KumikoColumnBand> ColumnBands
    {
        get => _grid.ColumnBands;
        set => SetValue(ColumnBandsProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderTextWrap"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderTextWrapProperty =
        Forward(nameof(HeaderTextWrap), typeof(KumikoTextWrap?), KumikoDataGrid.HeaderTextWrapProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.HeaderTextWrap"/>
    public KumikoTextWrap? HeaderTextWrap
    {
        get => (KumikoTextWrap?)GetValue(HeaderTextWrapProperty);
        set => SetValue(HeaderTextWrapProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoHeaderHeight"/> dependency property.</summary>
    public static readonly DependencyProperty AutoHeaderHeightProperty =
        Forward(nameof(AutoHeaderHeight), typeof(bool?), KumikoDataGrid.AutoHeaderHeightProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.AutoHeaderHeight"/>
    public bool? AutoHeaderHeight
    {
        get => (bool?)GetValue(AutoHeaderHeightProperty);
        set => SetValue(AutoHeaderHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowColumnFreezing"/> dependency property.</summary>
    public static readonly DependencyProperty AllowColumnFreezingProperty =
        Forward(nameof(AllowColumnFreezing), typeof(bool), KumikoDataGrid.AllowColumnFreezingProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.AllowColumnFreezing"/>
    public bool AllowColumnFreezing
    {
        get => (bool)GetValue(AllowColumnFreezingProperty);
        set => SetValue(AllowColumnFreezingProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowHeaderKeyboardNavigation"/> dependency property.</summary>
    public static readonly DependencyProperty AllowHeaderKeyboardNavigationProperty =
        Forward(nameof(AllowHeaderKeyboardNavigation), typeof(bool), KumikoDataGrid.AllowHeaderKeyboardNavigationProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.AllowHeaderKeyboardNavigation"/>
    public bool AllowHeaderKeyboardNavigation
    {
        get => (bool)GetValue(AllowHeaderKeyboardNavigationProperty);
        set => SetValue(AllowHeaderKeyboardNavigationProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderClickAction"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderClickActionProperty =
        Forward(nameof(HeaderClickAction), typeof(KumikoHeaderClickAction), KumikoDataGrid.HeaderClickActionProperty, KumikoHeaderClickAction.Sort);

    /// <inheritdoc cref="KumikoDataGrid.HeaderClickAction"/>
    public KumikoHeaderClickAction HeaderClickAction
    {
        get => (KumikoHeaderClickAction)GetValue(HeaderClickActionProperty);
        set => SetValue(HeaderClickActionProperty, value);
    }

    // ── Selection and clipboard ──

    /// <summary>Identifies the <see cref="GridSelectionUnit"/> dependency property.</summary>
    public static readonly DependencyProperty GridSelectionUnitProperty =
        Forward(nameof(GridSelectionUnit), typeof(KumikoSelectionUnit), KumikoDataGrid.GridSelectionUnitProperty, KumikoSelectionUnit.Row);

    /// <inheritdoc cref="KumikoDataGrid.GridSelectionUnit"/>
    public KumikoSelectionUnit GridSelectionUnit
    {
        get => (KumikoSelectionUnit)GetValue(GridSelectionUnitProperty);
        set => SetValue(GridSelectionUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowPasting"/> dependency property.</summary>
    public static readonly DependencyProperty AllowPastingProperty =
        Forward(nameof(AllowPasting), typeof(bool), KumikoDataGrid.AllowPastingProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.AllowPasting"/>
    public bool AllowPasting
    {
        get => (bool)GetValue(AllowPastingProperty);
        set => SetValue(AllowPastingProperty, value);
    }

    /// <summary>Identifies the <see cref="PasteErrorBehavior"/> dependency property.</summary>
    public static readonly DependencyProperty PasteErrorBehaviorProperty =
        Forward(nameof(PasteErrorBehavior), typeof(KumikoPasteErrorBehavior), KumikoDataGrid.PasteErrorBehaviorProperty, KumikoPasteErrorBehavior.AbortAll);

    /// <inheritdoc cref="KumikoDataGrid.PasteErrorBehavior"/>
    public KumikoPasteErrorBehavior PasteErrorBehavior
    {
        get => (KumikoPasteErrorBehavior)GetValue(PasteErrorBehaviorProperty);
        set => SetValue(PasteErrorBehaviorProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowCellClearing"/> dependency property.</summary>
    public static readonly DependencyProperty AllowCellClearingProperty =
        Forward(nameof(AllowCellClearing), typeof(bool), KumikoDataGrid.AllowCellClearingProperty, true);

    /// <inheritdoc cref="KumikoDataGrid.AllowCellClearing"/>
    public bool AllowCellClearing
    {
        get => (bool)GetValue(AllowCellClearingProperty);
        set => SetValue(AllowCellClearingProperty, value);
    }

    // ── Editing ──

    /// <summary>Identifies the <see cref="CellReadOnlyResolver"/> dependency property.</summary>
    public static readonly DependencyProperty CellReadOnlyResolverProperty =
        Forward(nameof(CellReadOnlyResolver), typeof(Func<object, KumikoColumn, bool>), KumikoDataGrid.CellReadOnlyResolverProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.CellReadOnlyResolver"/>
    public Func<object, KumikoColumn, bool>? CellReadOnlyResolver
    {
        get => (Func<object, KumikoColumn, bool>?)GetValue(CellReadOnlyResolverProperty);
        set => SetValue(CellReadOnlyResolverProperty, value);
    }

    /// <summary>Identifies the <see cref="EditCommitUnit"/> dependency property.</summary>
    public static readonly DependencyProperty EditCommitUnitProperty =
        Forward(nameof(EditCommitUnit), typeof(KumikoEditCommitUnit), KumikoDataGrid.EditCommitUnitProperty, KumikoEditCommitUnit.Cell);

    /// <inheritdoc cref="KumikoDataGrid.EditCommitUnit"/>
    public KumikoEditCommitUnit EditCommitUnit
    {
        get => (KumikoEditCommitUnit)GetValue(EditCommitUnitProperty);
        set => SetValue(EditCommitUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="CommitRowEditOnFocusLoss"/> dependency property.</summary>
    public static readonly DependencyProperty CommitRowEditOnFocusLossProperty =
        Forward(nameof(CommitRowEditOnFocusLoss), typeof(bool), KumikoDataGrid.CommitRowEditOnFocusLossProperty, true);

    /// <inheritdoc cref="KumikoDataGrid.CommitRowEditOnFocusLoss"/>
    public bool CommitRowEditOnFocusLoss
    {
        get => (bool)GetValue(CommitRowEditOnFocusLossProperty);
        set => SetValue(CommitRowEditOnFocusLossProperty, value);
    }

    /// <summary>Identifies the <see cref="IsUndoEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsUndoEnabledProperty =
        Forward(nameof(IsUndoEnabled), typeof(bool), KumikoDataGrid.IsUndoEnabledProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.IsUndoEnabled"/>
    public bool IsUndoEnabled
    {
        get => (bool)GetValue(IsUndoEnabledProperty);
        set => SetValue(IsUndoEnabledProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxUndoDepth"/> dependency property.</summary>
    public static readonly DependencyProperty MaxUndoDepthProperty =
        Forward(nameof(MaxUndoDepth), typeof(int), KumikoDataGrid.MaxUndoDepthProperty, 100);

    /// <inheritdoc cref="KumikoDataGrid.MaxUndoDepth"/>
    public int MaxUndoDepth
    {
        get => (int)GetValue(MaxUndoDepthProperty);
        set => SetValue(MaxUndoDepthProperty, value);
    }

    // ── Row heights ──

    /// <summary>Identifies the <see cref="RowHeightMode"/> dependency property.</summary>
    public static readonly DependencyProperty RowHeightModeProperty =
        Forward(nameof(RowHeightMode), typeof(KumikoRowHeightMode), KumikoDataGrid.RowHeightModeProperty, KumikoRowHeightMode.Fixed);

    /// <inheritdoc cref="KumikoDataGrid.RowHeightMode"/>
    public KumikoRowHeightMode RowHeightMode
    {
        get => (KumikoRowHeightMode)GetValue(RowHeightModeProperty);
        set => SetValue(RowHeightModeProperty, value);
    }

    /// <summary>Identifies the <see cref="MinRowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MinRowHeightProperty =
        Forward(nameof(MinRowHeight), typeof(double), KumikoDataGrid.MinRowHeightProperty, double.NaN);

    /// <inheritdoc cref="KumikoDataGrid.MinRowHeight"/>
    public double MinRowHeight
    {
        get => (double)GetValue(MinRowHeightProperty);
        set => SetValue(MinRowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxRowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MaxRowHeightProperty =
        Forward(nameof(MaxRowHeight), typeof(double), KumikoDataGrid.MaxRowHeightProperty, double.NaN);

    /// <inheritdoc cref="KumikoDataGrid.MaxRowHeight"/>
    public double MaxRowHeight
    {
        get => (double)GetValue(MaxRowHeightProperty);
        set => SetValue(MaxRowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="CellVerticalPadding"/> dependency property.</summary>
    public static readonly DependencyProperty CellVerticalPaddingProperty =
        Forward(nameof(CellVerticalPadding), typeof(double), KumikoDataGrid.CellVerticalPaddingProperty, 6d);

    /// <inheritdoc cref="KumikoDataGrid.CellVerticalPadding"/>
    public double CellVerticalPadding
    {
        get => (double)GetValue(CellVerticalPaddingProperty);
        set => SetValue(CellVerticalPaddingProperty, value);
    }

    /// <summary>Identifies the <see cref="RowHeightResolver"/> dependency property.</summary>
    public static readonly DependencyProperty RowHeightResolverProperty =
        Forward(nameof(RowHeightResolver), typeof(KumikoRowHeightResolver), KumikoDataGrid.RowHeightResolverProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.RowHeightResolver"/>
    public KumikoRowHeightResolver? RowHeightResolver
    {
        get => (KumikoRowHeightResolver?)GetValue(RowHeightResolverProperty);
        set => SetValue(RowHeightResolverProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowRowResize"/> dependency property.</summary>
    public static readonly DependencyProperty AllowRowResizeProperty =
        Forward(nameof(AllowRowResize), typeof(bool?), KumikoDataGrid.AllowRowResizeProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.AllowRowResize"/>
    public bool? AllowRowResize
    {
        get => (bool?)GetValue(AllowRowResizeProperty);
        set => SetValue(AllowRowResizeProperty, value);
    }

    // ── Row details ──

    /// <summary>Identifies the <see cref="RowDetailsRenderer"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsRendererProperty =
        Forward(nameof(RowDetailsRenderer), typeof(IKumikoRowDetailsRenderer), KumikoDataGrid.RowDetailsRendererProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsRenderer"/>
    public IKumikoRowDetailsRenderer? RowDetailsRenderer
    {
        get => (IKumikoRowDetailsRenderer?)GetValue(RowDetailsRendererProperty);
        set => SetValue(RowDetailsRendererProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsTriggers"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsTriggersProperty =
        Forward(nameof(RowDetailsTriggers), typeof(KumikoRowDetailsTriggers), KumikoDataGrid.RowDetailsTriggersProperty, KumikoRowDetailsTriggers.Toggle);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsTriggers"/>
    public KumikoRowDetailsTriggers RowDetailsTriggers
    {
        get => (KumikoRowDetailsTriggers)GetValue(RowDetailsTriggersProperty);
        set => SetValue(RowDetailsTriggersProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeightMode"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsHeightModeProperty =
        Forward(nameof(RowDetailsHeightMode), typeof(KumikoRowDetailsHeightMode), KumikoDataGrid.RowDetailsHeightModeProperty, KumikoRowDetailsHeightMode.Fixed);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsHeightMode"/>
    public KumikoRowDetailsHeightMode RowDetailsHeightMode
    {
        get => (KumikoRowDetailsHeightMode)GetValue(RowDetailsHeightModeProperty);
        set => SetValue(RowDetailsHeightModeProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsHeightProperty =
        Forward(nameof(RowDetailsHeight), typeof(double), KumikoDataGrid.RowDetailsHeightProperty, 120d);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsHeight"/>
    public double RowDetailsHeight
    {
        get => (double)GetValue(RowDetailsHeightProperty);
        set => SetValue(RowDetailsHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMinHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsMinHeightProperty =
        Forward(nameof(RowDetailsMinHeight), typeof(double), KumikoDataGrid.RowDetailsMinHeightProperty, double.NaN);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsMinHeight"/>
    public double RowDetailsMinHeight
    {
        get => (double)GetValue(RowDetailsMinHeightProperty);
        set => SetValue(RowDetailsMinHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMaxHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsMaxHeightProperty =
        Forward(nameof(RowDetailsMaxHeight), typeof(double), KumikoDataGrid.RowDetailsMaxHeightProperty, double.NaN);

    /// <inheritdoc cref="KumikoDataGrid.RowDetailsMaxHeight"/>
    public double RowDetailsMaxHeight
    {
        get => (double)GetValue(RowDetailsMaxHeightProperty);
        set => SetValue(RowDetailsMaxHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowMultipleRowDetails"/> dependency property.</summary>
    public static readonly DependencyProperty AllowMultipleRowDetailsProperty =
        Forward(nameof(AllowMultipleRowDetails), typeof(bool), KumikoDataGrid.AllowMultipleRowDetailsProperty, true);

    /// <inheritdoc cref="KumikoDataGrid.AllowMultipleRowDetails"/>
    public bool AllowMultipleRowDetails
    {
        get => (bool)GetValue(AllowMultipleRowDetailsProperty);
        set => SetValue(AllowMultipleRowDetailsProperty, value);
    }

    /// <summary>Identifies the <see cref="HasRowDetailsPredicate"/> dependency property.</summary>
    public static readonly DependencyProperty HasRowDetailsPredicateProperty =
        Forward(nameof(HasRowDetailsPredicate), typeof(Func<object, bool>), KumikoDataGrid.HasRowDetailsPredicateProperty, null);

    /// <inheritdoc cref="KumikoDataGrid.HasRowDetailsPredicate"/>
    public Func<object, bool>? HasRowDetailsPredicate
    {
        get => (Func<object, bool>?)GetValue(HasRowDetailsPredicateProperty);
        set => SetValue(HasRowDetailsPredicateProperty, value);
    }

    // ── Tooltips ──

    /// <summary>Identifies the <see cref="CellTooltipMode"/> dependency property.</summary>
    public static readonly DependencyProperty CellTooltipModeProperty =
        Forward(nameof(CellTooltipMode), typeof(KumikoTooltipMode), KumikoDataGrid.CellTooltipModeProperty, KumikoTooltipMode.Never);

    /// <inheritdoc cref="KumikoDataGrid.CellTooltipMode"/>
    public KumikoTooltipMode CellTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(CellTooltipModeProperty);
        set => SetValue(CellTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderTooltipMode"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderTooltipModeProperty =
        Forward(nameof(HeaderTooltipMode), typeof(KumikoTooltipMode), KumikoDataGrid.HeaderTooltipModeProperty, KumikoTooltipMode.Never);

    /// <inheritdoc cref="KumikoDataGrid.HeaderTooltipMode"/>
    public KumikoTooltipMode HeaderTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(HeaderTooltipModeProperty);
        set => SetValue(HeaderTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="TooltipDelay"/> dependency property.</summary>
    public static readonly DependencyProperty TooltipDelayProperty =
        Forward(nameof(TooltipDelay), typeof(TimeSpan), KumikoDataGrid.TooltipDelayProperty, KumikoInputController.DefaultTooltipDelay);

    /// <inheritdoc cref="KumikoDataGrid.TooltipDelay"/>
    public TimeSpan TooltipDelay
    {
        get => (TimeSpan)GetValue(TooltipDelayProperty);
        set => SetValue(TooltipDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowTooltipOnLongPress"/> dependency property.</summary>
    public static readonly DependencyProperty ShowTooltipOnLongPressProperty =
        Forward(nameof(ShowTooltipOnLongPress), typeof(bool), KumikoDataGrid.ShowTooltipOnLongPressProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.ShowTooltipOnLongPress"/>
    public bool ShowTooltipOnLongPress
    {
        get => (bool)GetValue(ShowTooltipOnLongPressProperty);
        set => SetValue(ShowTooltipOnLongPressProperty, value);
    }

    // ── Loading ──

    /// <summary>Identifies the <see cref="IsLoading"/> dependency property.</summary>
    public static readonly DependencyProperty IsLoadingProperty =
        Forward(nameof(IsLoading), typeof(bool), KumikoDataGrid.IsLoadingProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.IsLoading"/>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowSkeletonRows"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSkeletonRowsProperty =
        Forward(nameof(ShowSkeletonRows), typeof(bool), KumikoDataGrid.ShowSkeletonRowsProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.ShowSkeletonRows"/>
    public bool ShowSkeletonRows
    {
        get => (bool)GetValue(ShowSkeletonRowsProperty);
        set => SetValue(ShowSkeletonRowsProperty, value);
    }

    // ── Zoom and accessibility ──

    /// <summary>Identifies the <see cref="ZoomFactor"/> dependency property.</summary>
    public static readonly DependencyProperty ZoomFactorProperty =
        Forward(nameof(ZoomFactor), typeof(double), KumikoDataGrid.ZoomFactorProperty, 1d);

    /// <inheritdoc cref="KumikoDataGrid.ZoomFactor"/>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Identifies the <see cref="MinZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MinZoomProperty =
        Forward(nameof(MinZoom), typeof(double), KumikoDataGrid.MinZoomProperty, 0.5d);

    /// <inheritdoc cref="KumikoDataGrid.MinZoom"/>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MaxZoomProperty =
        Forward(nameof(MaxZoom), typeof(double), KumikoDataGrid.MaxZoomProperty, 3d);

    /// <inheritdoc cref="KumikoDataGrid.MaxZoom"/>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowZoomGestures"/> dependency property.</summary>
    public static readonly DependencyProperty AllowZoomGesturesProperty =
        Forward(nameof(AllowZoomGestures), typeof(bool), KumikoDataGrid.AllowZoomGesturesProperty, false);

    /// <inheritdoc cref="KumikoDataGrid.AllowZoomGestures"/>
    public bool AllowZoomGestures
    {
        get => (bool)GetValue(AllowZoomGesturesProperty);
        set => SetValue(AllowZoomGesturesProperty, value);
    }

    /// <summary>Identifies the <see cref="AccessibilityTreeMode"/> dependency property.</summary>
    public static readonly DependencyProperty AccessibilityTreeModeProperty =
        Forward(nameof(AccessibilityTreeMode), typeof(KumikoAccessibilityTreeMode), KumikoDataGrid.AccessibilityTreeModeProperty, KumikoAccessibilityTreeMode.Auto);

    /// <inheritdoc cref="KumikoDataGrid.AccessibilityTreeMode"/>
    public KumikoAccessibilityTreeMode AccessibilityTreeMode
    {
        get => (KumikoAccessibilityTreeMode)GetValue(AccessibilityTreeModeProperty);
        set => SetValue(AccessibilityTreeModeProperty, value);
    }
}
