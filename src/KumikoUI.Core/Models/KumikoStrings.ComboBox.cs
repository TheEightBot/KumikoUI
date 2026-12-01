namespace KumikoUI.Core.Models;

/// <summary>The texts of the combo box editor's drop-down (#377): its search rows and what a screen reader hears.</summary>
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The row a combo box drop-down shows while its <see cref="Components.DrawnComboBox.ItemsProvider"/> is looking up
    /// the typed text. Default: "Searching...".
    /// </summary>
    public string ComboBoxSearching { get; init; } = "Searching...";

    /// <summary>
    /// The row a searchable combo box drop-down shows when no item matches the typed text (or its items provider
    /// failed). Default: "No matches".
    /// </summary>
    public string ComboBoxNoMatches { get; init; } = "No matches";

    /// <summary>
    /// How a screen reader hears one column of a multi-column combo box item. <c>{0}</c> is the column's header,
    /// <c>{1}</c> the item's text in it; the columns are joined with ", ". Default: "{0}: {1}".
    /// </summary>
    public string ComboBoxColumnText { get; init; } = "{0}: {1}";
}
