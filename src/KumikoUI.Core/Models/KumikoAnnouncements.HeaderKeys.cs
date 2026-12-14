namespace KumikoUI.Core.Models;

// Announcements of keyboard access to the column headers (#370).
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement when the keyboard reaches a column header: its name, sort and whether it is filtered.</summary>
    internal static string ColumnHeader(KumikoStrings strings, KumikoColumn column, int columnIndex)
    {
        string text = Format(column.SortDirection switch
        {
            KumikoSortDirection.Ascending => strings.AnnounceColumnHeaderAscending,
            KumikoSortDirection.Descending => strings.AnnounceColumnHeaderDescending,
            _ => strings.AnnounceColumnHeader,
        }, ColumnName(strings, column, columnIndex));
        return column.ActiveFilter is { IsActive: true } ? Format(strings.AnnounceColumnHeaderFiltered, text) : text;
    }
}
