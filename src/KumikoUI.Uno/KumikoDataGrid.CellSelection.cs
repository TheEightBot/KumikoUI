using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Cell selection (#336): <see cref="GridSelectionUnit"/>, <see cref="CellSelection"/> and
/// <see cref="HeaderClickAction"/>. The ranges live in Core's <see cref="KumikoSelectionModel"/>; this file is the
/// bindable surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="GridSelectionUnit"/> dependency property.</summary>
    public static readonly DependencyProperty GridSelectionUnitProperty =
        DependencyProperty.Register(
            nameof(GridSelectionUnit), typeof(KumikoSelectionUnit), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoSelectionUnit.Row, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._selection.Unit = (KumikoSelectionUnit)e.NewValue;
                view.PushSelectionState();
                view.Invalidate();
            }));

    /// <summary>
    /// What the grid selects: whole rows (<see cref="KumikoSelectionUnit.Row"/>, the default), ranges of cells
    /// (<see cref="KumikoSelectionUnit.Cell"/>), or both (<see cref="KumikoSelectionUnit.RowOrCell"/>: cells, and whole
    /// rows from their drag handle). Changing it clears the selection. <see cref="GridSelectionMode"/> keeps its meaning.
    /// See <see cref="KumikoSelectionModel.Unit"/>.
    /// </summary>
    public KumikoSelectionUnit GridSelectionUnit
    {
        get => (KumikoSelectionUnit)GetValue(GridSelectionUnitProperty);
        set => SetValue(GridSelectionUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="CellSelection"/> dependency property, which the grid sets.</summary>
    public static readonly DependencyProperty CellSelectionProperty =
        DependencyProperty.Register(
            nameof(CellSelection), typeof(KumikoCellSelection), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoCellSelection.Empty));

    /// <summary>
    /// The selected cells: a new snapshot whenever they change, so it can be bound one-way. Empty while whole rows are
    /// selected. To select cells in code use <see cref="Selection"/>, for example
    /// <see cref="KumikoSelectionModel.SelectRange(CellPosition, CellPosition)"/>.
    /// </summary>
    public KumikoCellSelection CellSelection
    {
        get => (KumikoCellSelection)GetValue(CellSelectionProperty);
        private set => SetValue(CellSelectionProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderClickAction"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderClickActionProperty =
        DependencyProperty.Register(
            nameof(HeaderClickAction), typeof(KumikoHeaderClickAction), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoHeaderClickAction.Sort, (d, e) =>
                ((KumikoDataGrid)d)._selection.HeaderClickAction = (KumikoHeaderClickAction)e.NewValue));

    /// <summary>
    /// What a click on a column header does when <see cref="GridSelectionUnit"/> selects cells: sort the column (the
    /// default) or select it. While whole rows are selected a header always sorts.
    /// </summary>
    public KumikoHeaderClickAction HeaderClickAction
    {
        get => (KumikoHeaderClickAction)GetValue(HeaderClickActionProperty);
        set => SetValue(HeaderClickActionProperty, value);
    }
}
