namespace KumikoUI.Core.Models;

/// <summary>The texts of pasting into cells (#350).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement after a paste wrote several cells. <c>{0}</c> is the number of cells. Default: "{0} cells pasted".</summary>
    public string AnnounceCellsPasted { get; init; } = "{0} cells pasted";

    /// <summary>The announcement after a paste wrote one cell. Default: "Cell pasted".</summary>
    public string AnnounceCellPasted { get; init; } = "Cell pasted";

    /// <summary>Why a block of cells is not pasted while several ranges are selected. Default: "Several cells can't be pasted into more than one range".</summary>
    public string PasteSeveralRanges { get; init; } = "Several cells can't be pasted into more than one range";

    /// <summary>Why a change of very many cells is refused. Default: "Too many cells to change at once".</summary>
    public string TooManyCells { get; init; } = "Too many cells to change at once";
}
