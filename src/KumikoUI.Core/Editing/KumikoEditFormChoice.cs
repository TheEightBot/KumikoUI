namespace KumikoUI.Core.Editing;

/// <summary>
/// One item of a <see cref="KumikoEditFormFieldKind.Choice"/> field: the text shown for it and the value written when
/// it is chosen, taken from the column's <c>EditorItems</c> with its display and value selectors or member paths (#364).
/// </summary>
public sealed class KumikoEditFormChoice
{
    /// <summary>Initializes a choice.</summary>
    /// <param name="label">The text shown for the item.</param>
    /// <param name="value">The value written when the item is chosen.</param>
    public KumikoEditFormChoice(string label, object? value)
    {
        Label = label ?? string.Empty;
        Value = value;
    }

    /// <summary>The text shown for the item.</summary>
    public string Label { get; }

    /// <summary>The value written to the property when the item is chosen.</summary>
    public object? Value { get; }

    /// <summary>Returns <see cref="Label"/>, so a host list shows the choice without a display path.</summary>
    /// <returns>The label.</returns>
    public override string ToString() => Label;
}
