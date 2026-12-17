using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of cell selection (#336).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement of how many cells are selected: "{0} cells selected".</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="cellCount">The number of selected cells.</param>
    /// <param name="culture">Formats the count; null uses the current culture.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CellsSelected(KumikoStrings strings, long cellCount, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return string.Format(culture ?? CultureInfo.CurrentCulture, strings.AnnounceCellsSelected, cellCount);
    }

    /// <summary>The announcement after cells were copied from the row menu: "Cell copied" for one, "{0} cells copied" for more.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="cellCount">The number of cells copied.</param>
    /// <param name="culture">Formats the count; null uses the current culture.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CellsCopied(KumikoStrings strings, long cellCount, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return cellCount == 1
            ? strings.AnnounceCellCopied
            : string.Format(culture ?? CultureInfo.CurrentCulture, strings.AnnounceCellsCopied, cellCount);
    }

    /// <summary>
    /// The announcement of the current cell with the number of selected cells after it when there are several, so a range
    /// that grows with the current cell is heard as one message.
    /// </summary>
    internal static string WithSelectedCells(string currentCell, KumikoSelectionModel selection)
    {
        long count = selection.CellSelection.CellCount;
        return count <= 1 ? currentCell
            : Format("{0}, {1}", currentCell, CellsSelected(selection.Source.Strings, count, selection.Source.Culture));
    }
}
