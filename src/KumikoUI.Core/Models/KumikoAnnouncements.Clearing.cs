using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of cutting and clearing cells (#387).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement after cells were cleared or cut: "Cell cleared" for one, "{0} cells cleared" for any other number.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="cellCount">The number of cells cleared.</param>
    /// <param name="culture">Formats the count; null uses the current culture.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string CellsCleared(KumikoStrings strings, int cellCount, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return cellCount == 1
            ? strings.AnnounceCellCleared
            : string.Format(culture ?? CultureInfo.CurrentCulture, strings.AnnounceCellsCleared, cellCount);
    }
}
