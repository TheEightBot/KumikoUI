namespace KumikoUI.Core.Models;

// Texts of keyboard access to the column headers (#370).
public sealed partial record KumikoStrings
{
    /// <summary>The announcement when the keyboard reaches a column header. <c>{0}</c> is the column. Default: "{0} column header".</summary>
    public string AnnounceColumnHeader { get; init; } = "{0} column header";

    /// <summary>
    /// The announcement when the keyboard reaches the header of a column sorted in ascending order. <c>{0}</c> is the
    /// column. Default: "{0} column header, sorted ascending".
    /// </summary>
    public string AnnounceColumnHeaderAscending { get; init; } = "{0} column header, sorted ascending";

    /// <summary>
    /// The announcement when the keyboard reaches the header of a column sorted in descending order. <c>{0}</c> is the
    /// column. Default: "{0} column header, sorted descending".
    /// </summary>
    public string AnnounceColumnHeaderDescending { get; init; } = "{0} column header, sorted descending";

    /// <summary>Added when that column is filtered. <c>{0}</c> is what comes before. Default: "{0}, filtered".</summary>
    public string AnnounceColumnHeaderFiltered { get; init; } = "{0}, filtered";
}
