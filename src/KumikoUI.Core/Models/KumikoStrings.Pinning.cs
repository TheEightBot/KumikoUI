namespace KumikoUI.Core.Models;

/// <summary>The texts of pinning rows (#356).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement after a row was pinned to the top. Default: "Row pinned to top".</summary>
    public string AnnounceRowPinnedToTop { get; init; } = "Row pinned to top";

    /// <summary>The announcement after a row was pinned to the bottom. Default: "Row pinned to bottom".</summary>
    public string AnnounceRowPinnedToBottom { get; init; } = "Row pinned to bottom";

    /// <summary>The announcement after a row was unpinned. Default: "Row unpinned".</summary>
    public string AnnounceRowUnpinned { get; init; } = "Row unpinned";
}
