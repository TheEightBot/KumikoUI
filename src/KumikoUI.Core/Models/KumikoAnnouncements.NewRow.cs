namespace KumikoUI.Core.Models;

public static partial class KumikoAnnouncements
{
    /// <summary>The announcement for a cell of the item being added (#348) that became current without an editor: it has no row number.</summary>
    internal static string NewRowCell(KumikoStrings strings, KumikoColumn column, int columnIndex, string? cellText) =>
        ColumnName(strings, column, columnIndex) + ": " + Text(strings, cellText);
}
