namespace KumikoUI.Core.Models;

// Texts of freezing columns (#381).
public sealed partial record KumikoStrings
{
    /// <summary>The column menu item that freezes the column on the left. Default: "Freeze left".</summary>
    public string ColumnMenuFreezeLeft { get; init; } = "Freeze left";

    /// <summary>The column menu item that freezes the column on the right. Default: "Freeze right".</summary>
    public string ColumnMenuFreezeRight { get; init; } = "Freeze right";

    /// <summary>The column menu item that lets a frozen column scroll again. Default: "Unfreeze".</summary>
    public string ColumnMenuUnfreeze { get; init; } = "Unfreeze";

    /// <summary>The announcement after the user froze a column on the left. <c>{0}</c> is the column. Default: "{0} frozen on the left".</summary>
    public string AnnounceColumnFrozenLeft { get; init; } = "{0} frozen on the left";

    /// <summary>The announcement after the user froze a column on the right. <c>{0}</c> is the column. Default: "{0} frozen on the right".</summary>
    public string AnnounceColumnFrozenRight { get; init; } = "{0} frozen on the right";

    /// <summary>The announcement after the user unfroze a column. <c>{0}</c> is the column. Default: "{0} no longer frozen".</summary>
    public string AnnounceColumnUnfrozen { get; init; } = "{0} no longer frozen";
}
