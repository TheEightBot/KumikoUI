namespace KumikoUI.Core.Models;

/// <summary>One level of the path of a <see cref="KumikoGroupExpansionLayoutState"/>: a group's property and key.</summary>
public sealed class KumikoGroupKeyLayoutState
{
    /// <summary>The <see cref="GroupDescription.PropertyName"/> of this level.</summary>
    public string PropertyName { get; set; } = string.Empty;

    /// <summary>The group key as invariant text (see <see cref="ValueKind"/>), or null for the blank group.</summary>
    public string? Value { get; set; }

    /// <summary>The type <see cref="Value"/> was saved from; keys are matched by this text, whatever their .NET type.</summary>
    public KumikoFilterValueKind ValueKind { get; set; }
}
