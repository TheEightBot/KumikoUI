using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Cell selection (#336): <see cref="GridSelectionUnit"/>, <see cref="CellSelection"/> and
/// <see cref="HeaderClickAction"/>. The ranges live in Core's <see cref="KumikoSelectionModel"/>; this file is the
/// bindable surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="GridSelectionUnit"/> bindable property.</summary>
    public static readonly BindableProperty GridSelectionUnitProperty = BindableProperty.Create(
        nameof(GridSelectionUnit), typeof(KumikoSelectionUnit), typeof(KumikoDataGrid), KumikoSelectionUnit.Row,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._selection.Unit = (KumikoSelectionUnit)n;
            view.PushSelectionState();
            view.InvalidateSurface();
        });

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

    private static readonly BindablePropertyKey CellSelectionPropertyKey = BindableProperty.CreateReadOnly(
        nameof(CellSelection), typeof(KumikoCellSelection), typeof(KumikoDataGrid), KumikoCellSelection.Empty);

    /// <summary>Identifies the read-only <see cref="CellSelection"/> bindable property.</summary>
    public static readonly BindableProperty CellSelectionProperty = CellSelectionPropertyKey.BindableProperty;

    /// <summary>
    /// The selected cells: a new snapshot whenever they change, so it can be bound one-way. Empty while whole rows are
    /// selected. To select cells in code use <see cref="Selection"/>, for example
    /// <see cref="KumikoSelectionModel.SelectRange(CellPosition, CellPosition)"/>.
    /// </summary>
    public KumikoCellSelection CellSelection => (KumikoCellSelection)GetValue(CellSelectionProperty);

    /// <summary>Identifies the <see cref="HeaderClickAction"/> bindable property.</summary>
    public static readonly BindableProperty HeaderClickActionProperty = BindableProperty.Create(
        nameof(HeaderClickAction), typeof(KumikoHeaderClickAction), typeof(KumikoDataGrid), KumikoHeaderClickAction.Sort,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._selection.HeaderClickAction = (KumikoHeaderClickAction)n);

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
