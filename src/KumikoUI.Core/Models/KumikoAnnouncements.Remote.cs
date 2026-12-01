using System.Globalization;
using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

/// <summary>The announcements of the remote view (#359).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>
    /// The announcement for a change of <see cref="KumikoRemoteView.State"/>: "Loading rows." when a request starts, the
    /// row count when the rows arrived, the error when it failed, or null when there is nothing to say (no source). The
    /// hosts announce it from <see cref="KumikoRemoteView.StateChanged"/>.
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="remote">The remote view whose state changed.</param>
    /// <param name="loadedRowCount">The data rows now shown, used when the server gave no total.</param>
    /// <param name="culture">Formats the row count; null uses the current culture.</param>
    /// <returns>The message, or null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> or <paramref name="remote"/> is <c>null</c>.</exception>
    public static string? RemoteStateChanged(KumikoStrings strings, KumikoRemoteView remote, int loadedRowCount,
        CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(remote);
        if (!remote.IsActive) return null;
        var format = culture ?? CultureInfo.CurrentCulture;
        return remote.State switch
        {
            KumikoRemoteState.Loading => strings.AnnounceRemoteLoading,
            KumikoRemoteState.Failed => string.IsNullOrEmpty(remote.ErrorText)
                ? strings.RemoteLoadFailed
                : string.Format(format, strings.AnnounceRemoteLoadFailed, remote.ErrorText),
            _ => string.Format(format, strings.AnnounceRemoteLoaded,
                (remote.TotalCount ?? loadedRowCount).ToString("N0", format)),
        };
    }
}
