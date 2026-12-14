using System.Globalization;
using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of rows that are loaded on demand (#360).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>
    /// The announcement for <see cref="KumikoSource.RangeLoadFailed"/>: that rows could not be loaded, with the handler's
    /// <see cref="KumikoRangeLoadFailedEventArgs.ErrorText"/> when it set one.
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="args">The event.</param>
    /// <param name="culture">Formats the message; null uses the current culture.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> or <paramref name="args"/> is <c>null</c>.</exception>
    public static string RangeLoadFailed(KumikoStrings strings, KumikoRangeLoadFailedEventArgs args, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(args);
        return string.IsNullOrEmpty(args.ErrorText)
            ? strings.RemoteLoadFailed
            : string.Format(culture ?? CultureInfo.CurrentCulture, strings.AnnounceRemoteLoadFailed, args.ErrorText);
    }

    /// <summary>
    /// The text of a cell as the grid announces it: its display text, or <see cref="KumikoStrings.RowLoading"/> while the row
    /// is not loaded (<see cref="KumikoSource.IsRowLoaded"/>).
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="visibleRow">The visible row.</param>
    /// <param name="column">The column.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="column"/> is <c>null</c>.</exception>
    public static string CellText(KumikoSource source, int visibleRow, KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(column);
        return source.IsRowLoaded(visibleRow) ? source.GetCellAnnouncementText(visibleRow, column) : source.Strings.RowLoading;
    }
}
