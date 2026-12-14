namespace KumikoUI.Core.Models;

// The filter row's announcements (#343).
public static partial class KumikoAnnouncements
{
    /// <summary>The text announced when the keyboard moves to a column's filter row cell.</summary>
    internal static string FilterRowCell(KumikoStrings strings, KumikoColumn column, int columnIndex, string? filterText)
        => Format(strings.AnnounceFilterRowCell, ColumnName(strings, column, columnIndex), Text(strings, filterText));

    /// <summary>The text announced after a column's filter changed; <paramref name="filterText"/> null when it was removed.</summary>
    internal static string FilterChanged(KumikoStrings strings, KumikoColumn column, int columnIndex, string? filterText, int rowCount)
        => filterText == null
            ? Format(strings.AnnounceFilterRemoved, ColumnName(strings, column, columnIndex), rowCount)
            : Format(strings.AnnounceFilterApplied, ColumnName(strings, column, columnIndex), filterText, rowCount);

    /// <summary>The name of a column's filter operator menu.</summary>
    internal static string FilterOperatorMenuName(KumikoStrings strings, KumikoColumn column, int columnIndex)
        => Format(strings.FilterRowOperatorMenuName, ColumnName(strings, column, columnIndex));
}
