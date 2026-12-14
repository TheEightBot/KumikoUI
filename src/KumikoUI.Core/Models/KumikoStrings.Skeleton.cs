namespace KumikoUI.Core.Models;

/// <summary>The text of skeleton rows (#390).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement when skeleton rows fill the grid during the first load (<see cref="KumikoSource.ShowSkeletonRows"/>). Default: "Loading".</summary>
    public string AnnounceLoading { get; init; } = "Loading";
}
