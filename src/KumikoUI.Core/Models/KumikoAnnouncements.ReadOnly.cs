namespace KumikoUI.Core.Models;

/// <summary>The announcement of read-only cells (#358).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement for a current cell that moved, saying when the cell is read-only.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="columnIndex">The zero-based column index.</param>
    /// <param name="rowIndex">The zero-based visible row.</param>
    /// <param name="cellText">The cell's display text; null or empty is announced as empty.</param>
    /// <param name="isReadOnly">Whether to add that the cell is read-only (<see cref="KumikoStrings.AnnounceReadOnlyCell"/>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CurrentCell(KumikoStrings strings, KumikoColumn column, int columnIndex, int rowIndex, string? cellText, bool isReadOnly)
    {
        string cell = CurrentCell(strings, column, columnIndex, rowIndex, cellText);
        return isReadOnly ? Format(strings.AnnounceReadOnlyCell, cell) : cell;
    }
}
