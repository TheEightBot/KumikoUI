namespace KumikoUI.Core.Models;

// Hiding the columns the rows are grouped by (#382).
public sealed partial class KumikoSource
{
    private bool _showGroupedColumns = true;

    // Columns whose IsShown changed and that were not reported yet; null when there are none
    private List<KumikoColumn>? _groupedColumnsChanged;

    /// <summary>
    /// Whether a column stays in the grid while the rows are grouped by it. When false, grouping by a column hides it,
    /// since its value is in the group headers, and ungrouping shows it again. A column is grouped by when a
    /// <see cref="GroupDescription.PropertyName"/> is its <see cref="KumikoColumn.PropertyName"/>.
    /// <see cref="KumikoColumn.IsVisible"/> is not changed, so a saved layout keeps what the user chose;
    /// <see cref="KumikoColumn.IsShown"/> tells what the grid shows. Copying leaves the hidden column out, as on screen,
    /// and an export still writes it. Default: true.
    /// </summary>
    public bool ShowGroupedColumns
    {
        get => _showGroupedColumns;
        set
        {
            VerifyAccess();
            if (_showGroupedColumns == value) return;
            _showGroupedColumns = value;
            MarkGroupedColumns();
            if (_groupedColumnsChanged == null) return;
            if (_searchFiltersRows && _searchText.Length > 0) RequestRebuild(); // the search reads the shown columns
            ReportGroupedColumns();
        }
    }

    /// <summary>Whether the rows can be grouped at all: not those of a hierarchy (#469) or of a virtual source (#360).</summary>
    internal bool CanGroup => !IsTree && !IsVirtualActive;

    /// <summary>
    /// The grouping, or a column, changed: decide again which columns it hides. Called before the view is rebuilt, so
    /// the rebuild and whoever follows it see the new columns; <see cref="ReportGroupedColumns"/> raises the events.
    /// </summary>
    private void MarkGroupedColumns()
    {
        if (_groupDescriptionsBatch > 0) return; // SetGroupDescriptions marks them once, at its end
        foreach (var column in _columns)
        {
            bool hidden = !_showGroupedColumns && CanGroup && IsGroupingKey(column);
            if (column.HiddenByGrouping == hidden) continue;
            column.HiddenByGrouping = hidden;
            if (column.IsVisible) (_groupedColumnsChanged ??= new()).Add(column);
        }
    }

    /// <summary>Raises the events for the columns <see cref="MarkGroupedColumns"/> hid or showed, and repaints.</summary>
    private void ReportGroupedColumns()
    {
        if (_groupedColumnsChanged is not { } changed) return;
        _groupedColumnsChanged = null;
        BeginUpdate(); // one ColumnsChanged, and one repaint
        try
        {
            foreach (var column in changed)
            {
                column.RaiseIsShownChanged();
                RaiseColumnsChanged(new KumikoColumnsChangedEventArgs(KumikoColumnsChangeKind.Visibility, column));
            }
            NotifyRedraw();
        }
        finally
        {
            EndUpdate();
        }
    }

    /// <summary><see cref="SetColumns"/> replaced the columns: the old ones are free again, the new ones follow the grouping.</summary>
    private void OnGroupedColumnsReplaced(List<KumikoColumn> old)
    {
        foreach (var column in old)
            if (column.HiddenByGrouping && IndexOfColumnReference(column) < 0) column.HiddenByGrouping = false;
        MarkGroupedColumns();
        _groupedColumnsChanged = null; // SetColumns raises no ColumnsChanged
    }

    private bool IsGroupingKey(KumikoColumn column)
    {
        if (string.IsNullOrEmpty(column.PropertyName)) return false;
        foreach (var group in _groupDescriptions)
            if (string.Equals(group.PropertyName, column.PropertyName, StringComparison.Ordinal)) return true;
        return false;
    }
}
