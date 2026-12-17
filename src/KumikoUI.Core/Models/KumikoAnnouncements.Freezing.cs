namespace KumikoUI.Core.Models;

// Announcements of freezing columns (#381).
public static partial class KumikoAnnouncements
{
    /// <summary>The text announced after the user changed the pane of <paramref name="column"/>.</summary>
    internal static string ColumnFreezeChanged(KumikoStrings strings, KumikoColumn column, int columnIndex) =>
        Format(column.FreezeMode switch
        {
            ColumnFreezeMode.Left => strings.AnnounceColumnFrozenLeft,
            ColumnFreezeMode.Right => strings.AnnounceColumnFrozenRight,
            _ => strings.AnnounceColumnUnfrozen,
        }, ColumnName(strings, column, columnIndex));
}
