using System.Globalization;
using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of the pager (#345).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>
    /// The announcement for <see cref="KumikoPager.PageChanged"/>: the page, the number of pages when it is known and the
    /// rows shown. Null when paging is off.
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="pager">The pager whose page changed.</param>
    /// <param name="culture">Formats the numbers; null uses the current culture.</param>
    /// <returns>The message, or null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> or <paramref name="pager"/> is <c>null</c>.</exception>
    public static string? PageChanged(KumikoStrings strings, KumikoPager pager, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(pager);
        if (pager.Mode == KumikoPagingMode.None) return null;
        var format = culture ?? CultureInfo.CurrentCulture;
        string page = (pager.PageIndex + 1).ToString("N0", format);
        string first = pager.FirstRowNumber.ToString("N0", format);
        string last = pager.LastRowNumber.ToString("N0", format);
        return pager.PageCount >= 0
            ? string.Format(format, strings.AnnouncePageChanged, page, pager.PageCount.ToString("N0", format), first, last)
            : string.Format(format, strings.AnnouncePageChangedUnknownTotal, page, first, last);
    }
}
