using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>An item in a combo box.</summary>
public sealed class DrawnComboBoxItem
{
    private static readonly string[] NoColumnTexts = Array.Empty<string>();

    /// <summary>Text shown in the dropdown list.</summary>
    public string DisplayText { get; }
    /// <summary>Underlying value associated with this item.</summary>
    public object? Value { get; }

    /// <summary>
    /// The item's text for each of the combo box's <see cref="DrawnComboBox.DropdownColumns"/>, in order; empty when the
    /// drop-down has a single column (the <see cref="DisplayText"/>). <see cref="DrawnComboBox.SetItemsFromSource"/> fills
    /// it; set it to build multi-column items yourself:
    /// <c>new DrawnComboBoxItem("Acme Corp", 1) { ColumnTexts = new[] { "ACME-001", "Acme Corp", "Seattle" } }</c>.
    /// </summary>
    public IReadOnlyList<string> ColumnTexts
    {
        get => Texts;
        init => Texts = value == null ? NoColumnTexts : value.Select(t => t ?? string.Empty).ToArray();
    }

    /// <summary>The column texts as an array, read while the drop-down draws and filters without an interface call.</summary>
    internal string[] Texts { get; private init; }

    /// <summary>Initializes a new <see cref="DrawnComboBoxItem"/>.</summary>
    /// <param name="displayText">Text displayed in the dropdown list.</param>
    /// <param name="value">The value associated with this item; defaults to <paramref name="displayText"/> when <see langword="null"/>.</param>
    public DrawnComboBoxItem(string displayText, object? value = null)
    {
        DisplayText = displayText;
        Value = value ?? displayText;
        Texts = NoColumnTexts;
    }

    /// <summary>Creates an item from column texts the combo box already built (no copy).</summary>
    internal DrawnComboBoxItem(string displayText, object? value, string[] columnTexts)
    {
        DisplayText = displayText;
        Value = value ?? displayText;
        Texts = columnTexts;
    }
}
