namespace KumikoUI.Core.Models;

/// <summary>The texts of read-only cells (#358).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The announcement of a current cell that a per-cell rule makes read-only. <c>{0}</c> is the announcement of the
    /// cell (<see cref="AnnounceCurrentCell"/>). Default: "{0}, read only".
    /// </summary>
    public string AnnounceReadOnlyCell { get; init; } = "{0}, read only";
}
