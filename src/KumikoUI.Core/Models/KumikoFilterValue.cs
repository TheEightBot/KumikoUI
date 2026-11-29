namespace KumikoUI.Core.Models;

/// <summary>
/// One entry of the filter popup's value list: the <see cref="Value"/> that goes into
/// <see cref="FilterDescription.SelectedValues"/> and the <see cref="DisplayText"/> the popup shows, searches and
/// announces. A handler of <see cref="KumikoSource.FilterValuesLoading"/> can relabel an entry by changing its
/// display text.
/// </summary>
public sealed class KumikoFilterValue
{
    private string _displayText;

    /// <summary>Initializes a new instance of the <see cref="KumikoFilterValue"/> class.</summary>
    /// <param name="value">The value that is selected and filtered on: a cell's display text, as the filter reads it.</param>
    /// <param name="displayText">The text the popup shows for it, or null to show <paramref name="value"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public KumikoFilterValue(string value, string? displayText = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
        _displayText = displayText ?? value;
    }

    /// <summary>
    /// What goes into <see cref="FilterDescription.SelectedValues"/> when the entry is checked. It is compared
    /// under the source's text rules (culture and case), like every filter value.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// The text the popup shows, searches and announces for the entry. An empty text shows the blanks label
    /// (<see cref="KumikoStrings.FilterBlanks"/>). Setting null sets the empty text.
    /// </summary>
    public string DisplayText
    {
        get => _displayText;
        set => _displayText = value ?? string.Empty;
    }

    /// <inheritdoc />
    public override string ToString() => _displayText;
}
