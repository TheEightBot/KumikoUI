using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

/// <summary>Row details (#341): the chevron, a tap on a row or on its panel, and the keys that open and close panels.</summary>
public sealed partial class KumikoInputController
{
    /// <summary>
    /// Raised after the user opened or closed the details of one row with a tap or a key, and not for changes made by code
    /// (<see cref="KumikoRowDetails.ExpandedChanged"/> has both). The MAUI and Uno grids use it to announce the change to a
    /// screen reader.
    /// </summary>
    internal event EventHandler<KumikoRowDetailsChangedEventArgs>? RowDetailsToggled;

    /// <summary>
    /// A release on a chevron toggles the row's details when the press was on it too; one on a panel goes to its renderer
    /// (<see cref="IKumikoInteractiveRowDetailsRenderer"/>). Neither selects the row. Returns whether the release was on one of them.
    /// </summary>
    private bool TryHandleRowDetailsRelease(KumikoPointerEventArgs e, KumikoHitTestResult hit, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (hit.Region is not (HitRegion.RowDetailsToggle or HitRegion.RowDetails)) return false;

        e.Handled = true;
        _lastTapToggledCell = CellPosition.Invalid;
        if (_pressRegion != hit.Region || _pressRowIndex != hit.RowIndex) return true;
        object item = dataSource.GetItem(hit.RowIndex);
        if (!CommitEditBeforeViewChange(dataSource, selection)) return true;
        // The commit may have moved the row (a sort on the edited column)
        int row = hit.RowIndex < dataSource.RowCount && !dataSource.IsNonDataRow(hit.RowIndex) &&
                  ReferenceEquals(dataSource.GetItem(hit.RowIndex), item)
            ? hit.RowIndex
            : dataSource.IndexOfItem(item);
        if (row < 0) return true;

        if (hit.Region == HitRegion.RowDetailsToggle)
        {
            SetDetailsExpanded(item, row, !dataSource.RowDetails.IsExpanded(item), dataSource);
        }
        else if (dataSource.RowDetails.Renderer is IKumikoInteractiveRowDetailsRenderer interactive)
        {
            var context = new KumikoRowDetailsContext(item, row, hit.DetailsBounds, selection.IsRowSelected(row), style, dataSource);
            interactive.OnTap(in context, e.X, e.Y);
            Redraw();
        }
        return true;
    }

    /// <summary>
    /// Whether this tap on a cell also toggles the row's details (<see cref="KumikoRowDetailsTriggers.RowTap"/>): a single
    /// tap without modifiers on a row that is selected already, or when nothing can be. Ask before the tap selects.
    /// </summary>
    private static bool IsRowDetailsTap(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection,
        KumikoSource dataSource) =>
        dataSource.RowDetailsOrNull is { IsEnabled: true } details && e.ClickCount == 1 &&
        (e.Modifiers & (InputModifiers.Shift | InputModifiers.Control)) == 0 &&
        !dataSource.IsNonDataRow(hit.RowIndex) && GetInteractiveRenderer(hit.Column) == null &&
        (selection.Mode == KumikoSelectionMode.None || selection.IsRowSelected(hit.RowIndex)) &&
        details.CanToggle(dataSource.GetItem(hit.RowIndex), KumikoRowDetailsTriggers.RowTap);

    /// <summary>Toggles the details after the tap did the rest, unless it opened an editor or toggled a check box.</summary>
    private void ToggleDetailsOfTappedRow(object item, int row, CellPosition tappedCell, KumikoSource dataSource)
    {
        if (_editSession is { IsEditing: true } || _lastTapToggledCell == tappedCell) return;
        // A tap handler may have changed the view
        if (row >= dataSource.RowCount || dataSource.IsNonDataRow(row) || !ReferenceEquals(dataSource.GetItem(row), item)) return;
        SetDetailsExpanded(item, row, !dataSource.RowDetails.IsExpanded(item), dataSource);
    }

    /// <summary>
    /// Alt+Down and Alt+Up open and close the details of the current row, with Ctrl (or Cmd) of every row; Enter and Space
    /// toggle them on the chevron. Only with <see cref="KumikoRowDetailsTriggers.Toggle"/>. Returns whether the key was one
    /// of them.
    /// </summary>
    private bool TryHandleRowDetailsKey(KumikoKeyCommand command, KumikoKeyEventArgs e, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (dataSource.RowDetailsOrNull is not { IsEnabled: true } details ||
            (details.Triggers & KumikoRowDetailsTriggers.Toggle) == 0)
            return false;
        var current = selection.CurrentCell;

        if (command is KumikoKeyCommand.ExpandRowDetails or KumikoKeyCommand.CollapseRowDetails or
            KumikoKeyCommand.ExpandAllRowDetails or KumikoKeyCommand.CollapseAllRowDetails)
        {
            bool expand = command is KumikoKeyCommand.ExpandRowDetails or KumikoKeyCommand.ExpandAllRowDetails;
            if (command is KumikoKeyCommand.ExpandAllRowDetails or KumikoKeyCommand.CollapseAllRowDetails)
            {
                if (expand) details.ExpandAll();
                else details.CollapseAll();
                Redraw();
                e.Handled = true;
                return true;
            }
            if (!IsDataRow(dataSource, current.Row)) return false;
            object item = dataSource.GetItem(current.Row);
            SetDetailsExpanded(item, current.Row, expand, dataSource);
            e.Handled = true; // also when they are that way already: it must not move the current cell
            return true;
        }

        if (command is KumikoKeyCommand.Activate or KumikoKeyCommand.ToggleSelection && !e.HasCommand && !e.HasAlt && !e.HasShift &&
            IsDataRow(dataSource, current.Row) &&
            ColumnAt(dataSource, current.Column)?.ColumnType == KumikoColumnType.RowDetailsToggle)
        {
            object item = dataSource.GetItem(current.Row);
            if (!details.CanExpand(item)) return false;
            SetDetailsExpanded(item, current.Row, !details.IsExpanded(item), dataSource);
            e.Handled = true;
            return true;
        }
        return false;
    }

    /// <summary>Whether the pointer is over a control of the panel of <paramref name="row"/>.</summary>
    private static bool IsOnDetailsControl(int row, float x, float y, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (dataSource.RowDetailsOrNull?.Renderer is not IKumikoInteractiveRowDetailsRenderer interactive ||
            !IsDataRow(dataSource, row) || !RowDetailsGeometry.TryGetBounds(row, scroll, style, dataSource, out var bounds))
            return false;
        var context = new KumikoRowDetailsContext(dataSource.GetItem(row), row, bounds, isSelected: false, style, dataSource);
        return interactive.HasControlAt(in context, x, y);
    }

    private void SetDetailsExpanded(object item, int row, bool expanded, KumikoSource dataSource)
    {
        var details = dataSource.RowDetails;
        if (details.IsExpanded(item) == expanded) return;
        if (details.SetExpandedCore(item, row, expanded) && details.IsExpanded(item) == expanded)
            RowDetailsToggled?.Invoke(this, new KumikoRowDetailsChangedEventArgs(item, expanded));
        Redraw();
    }
}
