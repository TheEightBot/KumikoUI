namespace KumikoUI.Core.Models;

/// <summary>The texts of conditional formatting (#369).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>Announced after a cell's text when its icon set shows the lowest level. Default: "Low".</summary>
    public string IconSetLow { get; init; } = "Low";

    /// <summary>Announced after a cell's text when its icon set shows the middle level. Default: "Medium".</summary>
    public string IconSetMedium { get; init; } = "Medium";

    /// <summary>Announced after a cell's text when its icon set shows the highest level. Default: "High".</summary>
    public string IconSetHigh { get; init; } = "High";

    /// <summary>A cell's text followed by its icon level. <c>{0}</c> is the text and <c>{1}</c> the level. Default: "{0}, {1}".</summary>
    public string AnnounceCellWithLevel { get; init; } = "{0}, {1}";
}
