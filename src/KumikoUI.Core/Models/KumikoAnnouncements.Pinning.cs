namespace KumikoUI.Core.Models;

/// <summary>The announcements of pinning rows (#356).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement after a row was pinned or unpinned.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="position">Where the row is pinned now; <see cref="KumikoPinPosition.None"/> when it was unpinned.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string RowPinned(KumikoStrings strings, KumikoPinPosition position)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return position switch
        {
            KumikoPinPosition.Top => strings.AnnounceRowPinnedToTop,
            KumikoPinPosition.Bottom => strings.AnnounceRowPinnedToBottom,
            _ => strings.AnnounceRowUnpinned
        };
    }
}
