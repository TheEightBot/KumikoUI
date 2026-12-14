namespace KumikoUI.Core.Models;

/// <summary>The texts of cell selection (#336).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement when several cells are selected. <c>{0}</c> is the number of cells. Default: "{0} cells selected".</summary>
    public string AnnounceCellsSelected { get; init; } = "{0} cells selected";

    /// <summary>The announcement after several cells were copied from the row menu. <c>{0}</c> is the number of cells. Default: "{0} cells copied".</summary>
    public string AnnounceCellsCopied { get; init; } = "{0} cells copied";

    /// <summary>The announcement after one cell was copied from the row menu. Default: "Cell copied".</summary>
    public string AnnounceCellCopied { get; init; } = "Cell copied";
}
