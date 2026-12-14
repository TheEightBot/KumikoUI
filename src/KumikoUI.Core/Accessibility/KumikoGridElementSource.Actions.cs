using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Accessibility;

/// <summary>Runs the actions, through the input controller's entry points, so gates and events are those of the pointer and keys.</summary>
public sealed partial class KumikoGridElementSource
{
    /// <inheritdoc/>
    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        var element = Resolve(id);
        if (element.Kind == ElementKind.None || !Input.IsEnabled) return false;

        var outer = _grid.BeginInput(args.Origin == KumikoChangeOrigin.Data ? KumikoChangeOrigin.AssistiveTechnology : args.Origin);
        bool done;
        try
        {
            done = element.Kind switch
            {
                ElementKind.Root => PerformOnGrid(action),
                ElementKind.Header => PerformOnHeader(element.Column, action),
                ElementKind.Chip => action is KumikoSemanticActions.Activate or KumikoSemanticActions.Remove &&
                                    Input.ActivateChip(_grid, element.Index, action == KumikoSemanticActions.Remove),
                ElementKind.LoadMore => action == KumikoSemanticActions.Activate && Input.ActivateLoadMore(_grid),
                ElementKind.Row => PerformOnRow(element.Row, action),
                ElementKind.Cell when element.Column < 0 => PerformOnRow(element.Row, action),
                ElementKind.Cell => PerformOnCell(element.Row, element.Column, action, args),
                ElementKind.CellButton when action == KumikoSemanticActions.Activate =>
                    Input.ActivateCellButton(_grid, element.Row, element.Column, element.Index),
                ElementKind.SummaryCell or ElementKind.CellButton =>
                    action == KumikoSemanticActions.ScrollIntoView && ScrollTo(element.Kind == ElementKind.CellButton ? element.Row : -1, element.Column),
                ElementKind.Editor => PerformOnEditor(element, action, args),
                ElementKind.FilterCell => PerformOnFilterCell(element.Column, action, args),
                ElementKind.NewRowButton => action == KumikoSemanticActions.Activate
                    ? Input.ActivateNewRow(_grid) : PerformOnNewRow(-1, action, args),
                ElementKind.NewRow => PerformOnNewRow(-1, action, args),
                ElementKind.NewRowCell => PerformOnNewRow(element.Column, action, args),
                ElementKind.ClearFilters => action == KumikoSemanticActions.Activate && Input.ClearFilters(_grid),
                ElementKind.Link => action == KumikoSemanticActions.Activate
                    ? Input.ActivateCell(_grid, element.Row, element.Column)
                    : action == KumikoSemanticActions.ScrollIntoView && ScrollTo(element.Row, element.Column),
                ElementKind.Popup when element.Component is DrawnPager => false,
                ElementKind.Popup => action == KumikoSemanticActions.CancelEdit && ClosePopup(element.Component!),
                ElementKind.PopupItem => ((IDrawnSemantics)element.Component!).PerformSemanticItem(element.Index, action, args),
                _ => false,
            };
        }
        finally
        {
            _grid.InputOrigin = outer;
        }
        _grid.AfterWork();
        return done;
    }

    private bool PerformOnGrid(KumikoSemanticActions action) => action switch
    {
        KumikoSemanticActions.ScrollForward => Input.ScrollPage(_grid, 1),
        KumikoSemanticActions.ScrollBackward => Input.ScrollPage(_grid, -1),
        _ => false,
    };

    private bool PerformOnHeader(int column, KumikoSemanticActions action) => action switch
    {
        KumikoSemanticActions.Activate or KumikoSemanticActions.Toggle => Input.ActivateHeader(_grid, column),
        KumikoSemanticActions.Sort => Input.SortByHeader(_grid, column),
        KumikoSemanticActions.Focus => Input.AllowHeaderKeyboardNavigation && Input.FocusColumnHeader(Source.Columns[column], Scroll, Style, Source),
        KumikoSemanticActions.OpenFilter => Input.OpenColumnFilter(_grid, column),
        KumikoSemanticActions.ShowMenu => Input.ShowMenuFor(_grid, -1, column),
        KumikoSemanticActions.MoveBackward => Input.MoveColumn(_grid, column, -1),
        KumikoSemanticActions.MoveForward => Input.MoveColumn(_grid, column, 1),
        KumikoSemanticActions.Grow => Input.ResizeColumn(_grid, column, 1),
        KumikoSemanticActions.Shrink => Input.ResizeColumn(_grid, column, -1),
        KumikoSemanticActions.ScrollIntoView => ScrollTo(-1, column),
        _ => false,
    };

    private bool PerformOnRow(int row, KumikoSemanticActions action)
    {
        switch (action)
        {
            case KumikoSemanticActions.Activate when Source.GetGroupHeaderInfo(row) is { } group:
                return Input.SetGroupExpanded(_grid, row, !group.IsExpanded);
            case KumikoSemanticActions.Expand or KumikoSemanticActions.Collapse when Source.IsTree:
                return Input.SetTreeRowExpanded(_grid, row, action == KumikoSemanticActions.Expand);
            case KumikoSemanticActions.Expand or KumikoSemanticActions.Collapse:
                return Input.SetGroupExpanded(_grid, row, action == KumikoSemanticActions.Expand);
            case KumikoSemanticActions.Focus:
                return FocusColumn() is var column and >= 0 && Input.FocusCell(_grid, row, column);
            case KumikoSemanticActions.Select or KumikoSemanticActions.AddToSelection or KumikoSemanticActions.RemoveFromSelection:
                return Input.SelectRow(_grid, row, action);
            case KumikoSemanticActions.MoveBackward or KumikoSemanticActions.MoveForward:
                return Input.MoveRow(_grid, row, action == KumikoSemanticActions.MoveForward ? 1 : -1);
            case KumikoSemanticActions.ShowMenu:
                return FocusColumn() is var menuColumn and >= 0 && Input.ShowMenuFor(_grid, row, menuColumn);
            case KumikoSemanticActions.ScrollIntoView:
                return ScrollTo(row, -1);
            default:
                return false;
        }
    }

    /// <summary>The column the focus keeps when a row gets it: the current one, or the first on screen.</summary>
    private int FocusColumn()
    {
        int current = Selection.CurrentCell.IsValid ? Selection.CurrentCell.Column : -1;
        if (current >= 0 && current < Source.Columns.Count && Source.Columns[current].IsShown) return current;
        return Source.DisplayColumns.Count > 0 ? Source.ToColumnIndex(0) : -1;
    }

    private bool PerformOnCell(int row, int column, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        bool selectionBox = Source.Columns[column].ColumnType == KumikoColumnType.Selection;
        return action switch
        {
            KumikoSemanticActions.Activate => Input.ActivateCell(_grid, row, column),
            KumikoSemanticActions.Focus => Input.FocusCell(_grid, row, column),
            KumikoSemanticActions.Expand or KumikoSemanticActions.Collapse => PerformOnRow(row, action),
            KumikoSemanticActions.Toggle when selectionBox => Input.ToggleSelectionBox(_grid, row, column),
            KumikoSemanticActions.Toggle => Input.ToggleCell(_grid, row, column),
            KumikoSemanticActions.BeginEdit => Input.BeginEditCell(_grid, row, column),
            KumikoSemanticActions.SetValue => Input.SetCellText(_grid, row, column, args.Text, args.Number),
            KumikoSemanticActions.CommitEdit => Input.CommitCellEdit(_grid),
            KumikoSemanticActions.CancelEdit => Input.CancelCellEdit(_grid),
            KumikoSemanticActions.ShowMenu => Input.ShowMenuFor(_grid, row, column),
            KumikoSemanticActions.ScrollIntoView => ScrollTo(row, column),
            _ => false,
        };
    }

    private bool PerformOnEditor(in Element element, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        var editor = element.Component!;
        switch (action)
        {
            case KumikoSemanticActions.SetValue or KumikoSemanticActions.CommitEdit when element.Row == NewRowLayout.RowIndex:
                return PerformOnNewRow(element.Column, action, args);
            case KumikoSemanticActions.SetValue:
                return Input.SetCellText(_grid, element.Row, element.Column, args.Text, args.Number);
            case KumikoSemanticActions.CommitEdit:
                return Input.CommitCellEdit(_grid);
            case KumikoSemanticActions.CancelEdit:
                return Input.CancelCellEdit(_grid);
            case KumikoSemanticActions.Increment or KumikoSemanticActions.Decrement:
                int step = action == KumikoSemanticActions.Increment ? 1 : -1;
                switch (editor)
                {
                    case DrawnNumericUpDown numeric when !numeric.IsReadOnly:
                        if (step > 0) numeric.Increment();
                        else numeric.Decrement();
                        return true;
                    case DrawnTimePicker time:
                        if (step > 0) time.StepUp();
                        else time.StepDown();
                        return true;
                    case DrawnScrollPicker picker when picker.SelectedIndex + step >= 0 && picker.SelectedIndex + step < picker.Items.Count:
                        picker.SelectedIndex += step;
                        return true;
                    default:
                        return false;
                }
            case KumikoSemanticActions.Expand or KumikoSemanticActions.Collapse:
                switch (editor)
                {
                    case DrawnComboBox combo when action == KumikoSemanticActions.Expand: combo.OpenDropdown(); return true;
                    case DrawnComboBox combo: combo.CloseDropdown(); return true;
                    case DrawnDatePicker picker when action == KumikoSemanticActions.Expand: picker.OpenCalendar(); return true;
                    case DrawnDatePicker picker: picker.CloseCalendar(); return true;
                    default: return false;
                }
            default:
                return false;
        }
    }

    /// <summary>Scrolls a row (unless -1) and a column (unless -1) into view. True when they are in view afterwards.</summary>
    private bool ScrollTo(int row, int column)
    {
        bool moved = row >= 0 && KumikoScroller.ScrollToRow(Scroll, Source, Style, row);
        moved |= column >= 0 && KumikoScroller.ScrollToColumn(Scroll, Source, Style, column);
        if (moved) Input.RequestRedraw();
        return true;
    }

    private bool ClosePopup(DrawnComponent popup)
    {
        Input.PopupManager.Close(popup);
        Input.RequestRedraw();
        return true;
    }
}
