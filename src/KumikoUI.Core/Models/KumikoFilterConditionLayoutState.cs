namespace KumikoUI.Core.Models;

/// <summary>A filter condition in a <see cref="KumikoLayoutState"/> (a <see cref="FilterCondition"/>).</summary>
public sealed class KumikoFilterConditionLayoutState
{
    /// <summary>The <see cref="FilterCondition.TextOperator"/>.</summary>
    public TextFilterOperator TextOperator { get; set; } = TextFilterOperator.Contains;

    /// <summary>The <see cref="FilterCondition.NumericOperator"/>.</summary>
    public NumericFilterOperator NumericOperator { get; set; } = NumericFilterOperator.Equals;

    /// <summary>The <see cref="FilterCondition.DateOperator"/>.</summary>
    public DateFilterOperator DateOperator { get; set; } = DateFilterOperator.Equals;

    /// <summary>The <see cref="FilterCondition.Value"/> as invariant text (see <see cref="ValueKind"/>), or null.</summary>
    public string? Value { get; set; }

    /// <summary>The type <see cref="Value"/> is read back as.</summary>
    public KumikoFilterValueKind ValueKind { get; set; }

    /// <summary>The state of <paramref name="condition"/>, or null when there is none.</summary>
    internal static KumikoFilterConditionLayoutState? From(FilterCondition? condition)
    {
        if (condition == null) return null;
        var state = new KumikoFilterConditionLayoutState
        {
            TextOperator = condition.TextOperator,
            NumericOperator = condition.NumericOperator,
            DateOperator = condition.DateOperator,
        };

        (state.ValueKind, state.Value) = KumikoLayoutValue.Encode(condition.Value);
        return state;
    }

    /// <summary>True when both conditions have the same operators, value text and value kind. Two nulls are equal.</summary>
    internal static bool ValueEquals(KumikoFilterConditionLayoutState? a, KumikoFilterConditionLayoutState? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        return a.TextOperator == b.TextOperator && a.NumericOperator == b.NumericOperator &&
               a.DateOperator == b.DateOperator && a.ValueKind == b.ValueKind &&
               string.Equals(a.Value, b.Value, StringComparison.Ordinal);
    }

    /// <summary>A new condition with this state.</summary>
    internal FilterCondition ToFilterCondition() => new()
    {
        TextOperator = TextOperator,
        NumericOperator = NumericOperator,
        DateOperator = DateOperator,
        Value = ReadValue(),
    };

    private object? ReadValue() => KumikoLayoutValue.Decode(ValueKind, Value);
}
