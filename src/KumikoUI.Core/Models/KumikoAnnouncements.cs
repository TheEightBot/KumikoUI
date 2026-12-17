using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>
/// Builds the texts a host hands to its platform's screen reader: the grid's accessible hint and the
/// announcements for a moved current cell, a sort change and the start and end of an edit. The wording comes
/// from <see cref="KumikoStrings"/>, so it is localized with the rest of the grid's text. The class has no
/// platform dependency; MAUI and Uno hosts share it. Call it only when the state changes, never per frame.
/// </summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The accessible hint describing the grid's size and, when there is one, its current cell.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="rowCount">The number of visible rows.</param>
    /// <param name="columnCount">The number of columns.</param>
    /// <param name="currentCell">The current cell; an invalid position leaves it out.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string GridHint(KumikoStrings strings, int rowCount, int columnCount, CellPosition currentCell)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return currentCell.IsValid
            ? Format(strings.AccessibleGridHintWithCell, rowCount, columnCount, currentCell.Row + 1, currentCell.Column + 1)
            : Format(strings.AccessibleGridHint, rowCount, columnCount);
    }

    /// <summary>The announcement for a current cell that moved.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="columnIndex">The zero-based column index.</param>
    /// <param name="rowIndex">The zero-based visible row.</param>
    /// <param name="cellText">The cell's display text; null or empty is announced as empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CurrentCell(KumikoStrings strings, KumikoColumn column, int columnIndex, int rowIndex, string? cellText)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.AnnounceCurrentCell, ColumnName(strings, column, columnIndex),
            Text(strings, cellText), rowIndex + 1, columnIndex + 1);
    }

    /// <summary>The announcement for a column whose sort changed, or whose sort was removed.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The column; its <see cref="KumikoColumn.SortDirection"/> says what happened.</param>
    /// <param name="columnIndex">The zero-based column index, used when the header is empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string SortChanged(KumikoStrings strings, KumikoColumn column, int columnIndex)
    {
        ArgumentNullException.ThrowIfNull(strings);
        string name = ColumnName(strings, column, columnIndex);
        return column.SortDirection switch
        {
            KumikoSortDirection.Ascending => Format(strings.AnnounceSortedAscending, name),
            KumikoSortDirection.Descending => Format(strings.AnnounceSortedDescending, name),
            _ => Format(strings.AnnounceSortRemoved, name)
        };
    }

    /// <summary>The announcement for an edit that started.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The edited column.</param>
    /// <param name="columnIndex">The zero-based column index.</param>
    /// <param name="cellText">The cell's text before the edit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string EditStarted(KumikoStrings strings, KumikoColumn column, int columnIndex, string? cellText)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.AnnounceEditStarted, ColumnName(strings, column, columnIndex), Text(strings, cellText));
    }

    /// <summary>The announcement for an edit that ended.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The edited column.</param>
    /// <param name="columnIndex">The zero-based column index.</param>
    /// <param name="committed">Whether the value was written to the item.</param>
    /// <param name="newText">The new text; only used when <paramref name="committed"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string EditEnded(KumikoStrings strings, KumikoColumn column, int columnIndex, bool committed, string? newText)
    {
        ArgumentNullException.ThrowIfNull(strings);
        string name = ColumnName(strings, column, columnIndex);
        return committed
            ? Format(strings.AnnounceEditCommitted, name, Text(strings, newText))
            : Format(strings.AnnounceEditCanceled, name);
    }

    /// <summary>The announcement for an edit that failed validation.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The edited column.</param>
    /// <param name="columnIndex">The zero-based column index.</param>
    /// <param name="message">The validation message.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string ValidationFailed(KumikoStrings strings, KumikoColumn column, int columnIndex, string? message)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.AnnounceValidationFailed, ColumnName(strings, column, columnIndex), message ?? string.Empty);
    }

    /// <summary>The accessible name of a column's menu (<see cref="KumikoStrings.ColumnMenuName"/>).</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The column the menu is for.</param>
    /// <param name="columnIndex">The zero-based column index, used when the header is empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string ColumnMenuName(KumikoStrings strings, KumikoColumn column, int columnIndex)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.ColumnMenuName, ColumnName(strings, column, columnIndex));
    }

    /// <summary>The announcement for a menu that opened: its name and how many items it has.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="menuName">The menu's accessible name, for example from <see cref="ColumnMenuName"/>.</param>
    /// <param name="itemCount">The number of items that can be chosen.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string MenuOpened(KumikoStrings strings, string menuName, int itemCount)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.AnnounceMenuOpened, menuName ?? string.Empty, itemCount);
    }

    /// <summary>
    /// The announcement for the menu item the keyboard moved to: its text, and whether it is checked or unavailable.
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="item">The item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> or <paramref name="item"/> is <c>null</c>.</exception>
    public static string MenuItem(KumikoStrings strings, Components.DrawnMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(item);
        if (!item.IsEnabled) return Format(strings.AnnounceMenuItemDisabled, item.Text);
        return item.IsChecked == true ? Format(strings.AnnounceMenuItemChecked, item.Text) : item.Text;
    }

    /// <summary>
    /// The announcement for the number of cells a search matches (<see cref="KumikoStrings.SearchMatchTotal"/>, or
    /// <see cref="KumikoStrings.SearchNoMatches"/> for none).
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="matchCount">The number of matching cells.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string SearchMatchCount(KumikoStrings strings, int matchCount)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return matchCount <= 0 ? strings.SearchNoMatches : Format(strings.SearchMatchTotal, matchCount);
    }

    /// <summary>The announcement for a search that moved to a matching cell.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="columnIndex">The zero-based column index, used when the header is empty.</param>
    /// <param name="rowIndex">The zero-based visible row.</param>
    /// <param name="cellText">The cell's display text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string SearchMatch(KumikoStrings strings, KumikoColumn column, int columnIndex, int rowIndex, string? cellText)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return Format(strings.AnnounceSearchMatch, ColumnName(strings, column, columnIndex), Text(strings, cellText), rowIndex + 1);
    }

    internal static string ColumnName(KumikoStrings strings, KumikoColumn column, int columnIndex)
        => string.IsNullOrWhiteSpace(column.Header)
            ? Format(strings.AnnounceUnnamedColumn, columnIndex + 1)
            : column.Header;

    private static string Text(KumikoStrings strings, string? text)
        => string.IsNullOrEmpty(text) ? strings.AnnounceEmptyValue : text;

    private static string Format(string format, params object[] args)
        => string.Format(CultureInfo.CurrentCulture, format, args);
}
