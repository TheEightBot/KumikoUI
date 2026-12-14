using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of pasting into cells (#350).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement after a paste: "Cell pasted" for one cell, "{0} cells pasted" for any other number.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="cellCount">The number of cells that took a value.</param>
    /// <param name="culture">Formats the count; null uses the current culture.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CellsPasted(KumikoStrings strings, int cellCount, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return cellCount == 1
            ? strings.AnnounceCellPasted
            : string.Format(culture ?? CultureInfo.CurrentCulture, strings.AnnounceCellsPasted, cellCount);
    }
}
