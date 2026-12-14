namespace KumikoUI.Core.Models;

/// <summary>The texts of cutting and clearing cells (#387).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement after several cells were cleared or cut. <c>{0}</c> is the number of cells. Default: "{0} cells cleared".</summary>
    public string AnnounceCellsCleared { get; init; } = "{0} cells cleared";

    /// <summary>The announcement after one cell was cleared or cut. Default: "Cell cleared".</summary>
    public string AnnounceCellCleared { get; init; } = "Cell cleared";

    /// <summary>The row menu's cut item, shown while cells are selected. Default: "Cut".</summary>
    public string RowMenuCut { get; init; } = "Cut";

    /// <summary>The row menu's item that empties the selected cells. Default: "Clear contents".</summary>
    public string RowMenuClear { get; init; } = "Clear contents";
}
