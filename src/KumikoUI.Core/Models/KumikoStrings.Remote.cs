namespace KumikoUI.Core.Models;

/// <summary>The texts of the remote view (#359): its loading and failure announcements.</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement when a remote source starts loading rows. Default: "Loading rows.".</summary>
    public string AnnounceRemoteLoading { get; init; } = "Loading rows.";

    /// <summary>
    /// The announcement when a remote source's rows arrived. <c>{0}</c> is the number of rows the query matches (the
    /// server's total, or the rows loaded). Default: "{0} rows.".
    /// </summary>
    public string AnnounceRemoteLoaded { get; init; } = "{0} rows.";

    /// <summary>The error text when a remote request failed and no message was given. Default: "Could not load rows.".</summary>
    public string RemoteLoadFailed { get; init; } = "Could not load rows.";

    /// <summary>The announcement when a remote request failed. <c>{0}</c> is the error text. Default: "Could not load rows. {0}".</summary>
    public string AnnounceRemoteLoadFailed { get; init; } = "Could not load rows. {0}";
}
