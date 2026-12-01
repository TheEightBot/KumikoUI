namespace KumikoUI.Core.Components;

/// <summary>
/// A column of a multi-column <see cref="DrawnComboBox"/> drop-down (<see cref="DrawnComboBox.DropdownColumns"/>): a
/// header and, for each item, a text read from the item. In a grid, add them to
/// <see cref="Models.KumikoColumn.EditorDropdownColumns"/>.
/// </summary>
/// <remarks>
/// The texts are read once, when the items are set (<see cref="DrawnComboBox.SetItemsFromSource"/> or when an
/// <see cref="DrawnComboBox.ItemsProvider"/> search completes), not while the drop-down draws.
/// </remarks>
public sealed class DrawnComboBoxColumn
{
    /// <summary>The text of the column's header in the drop-down. Default: empty.</summary>
    public string Header { get; set; } = string.Empty;

    /// <summary>
    /// The property path on a source item whose value the column shows (nested paths such as <c>"Address.City"</c>
    /// work), resolved through <see cref="Data.KumikoAccessorRegistry"/>. <see cref="Selector"/> takes precedence. With
    /// neither, the column shows the item's display text.
    /// </summary>
    public string? MemberPath { get; set; }

    /// <summary>Returns the text the column shows for a source item. Takes precedence over <see cref="MemberPath"/>; reflection-free.</summary>
    public Func<object, string?>? Selector { get; set; }

    /// <summary>
    /// The column's width in the drop-down. Zero or less shares the width the other columns leave (evenly among the
    /// columns that do). Default: 120.
    /// </summary>
    public float Width { get; set; } = 120f;

    /// <summary>
    /// Whether typing in a filterable combo box (<see cref="DrawnComboBox.IsFilterable"/>) matches the column's text.
    /// Default: true.
    /// </summary>
    public bool IsSearchable { get; set; } = true;
}
