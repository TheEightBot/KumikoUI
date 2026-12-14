namespace KumikoUI.Core.Models;

/// <summary>The texts of row edits (#351).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement after a row edit was committed. Default: "Row saved".</summary>
    public string AnnounceRowSaved { get; init; } = "Row saved";

    /// <summary>The announcement after a row edit was canceled and its values restored. Default: "Row changes discarded".</summary>
    public string AnnounceRowRestored { get; init; } = "Row changes discarded";
}
