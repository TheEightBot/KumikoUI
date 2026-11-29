namespace KumikoUI.Core.Models;

/// <summary>
/// A node of the cross-column filter expression in a <see cref="KumikoLayoutState"/> (a
/// <see cref="KumikoFilterExpression"/>): a group when <see cref="Condition"/> is null, else a condition on
/// <see cref="ColumnKey"/>. One class for both kinds, so the JSON needs no type information.
/// </summary>
public sealed class KumikoFilterExpressionLayoutState
{
    /// <summary>The <see cref="KumikoFilterExpression.Combination"/> of a group. Default: And.</summary>
    public FilterCombination Combination { get; set; } = FilterCombination.And;

    /// <summary>The <see cref="KumikoFilterExpression.IsNegated"/> flag.</summary>
    public bool IsNegated { get; set; }

    /// <summary>The <see cref="KumikoFilterExpression.Children"/> of a group, or null for none.</summary>
    public List<KumikoFilterExpressionLayoutState>? Children { get; set; }

    /// <summary>The <see cref="KumikoFilterExpression.ColumnKey"/> of a condition, or null.</summary>
    public string? ColumnKey { get; set; }

    /// <summary>The <see cref="KumikoFilterExpression.Condition"/>, or null for a group.</summary>
    public KumikoFilterConditionLayoutState? Condition { get; set; }

    /// <summary>
    /// The state of <paramref name="expression"/>; for null, an empty group (which applies as "no expression"), so
    /// applying a captured layout clears an expression the source has.
    /// </summary>
    internal static KumikoFilterExpressionLayoutState From(KumikoFilterExpression? expression)
    {
        if (expression == null) return new KumikoFilterExpressionLayoutState();
        var state = new KumikoFilterExpressionLayoutState
        {
            Combination = expression.Combination,
            IsNegated = expression.IsNegated,
        };
        if (expression.Condition != null)
        {
            state.ColumnKey = expression.ColumnKey;
            state.Condition = KumikoFilterConditionLayoutState.From(expression.Condition);
        }
        else if (expression.Children.Count > 0)
        {
            state.Children = new List<KumikoFilterExpressionLayoutState>(expression.Children.Count);
            foreach (var child in expression.Children)
                state.Children.Add(From(child));
        }
        return state;
    }

    /// <summary>
    /// A new expression with this state, or null when it is an empty group (no expression). Deeper levels than
    /// <see cref="KumikoFilterExpression.MaxDepth"/> and null children are left out.
    /// </summary>
    internal KumikoFilterExpression? ToExpression()
    {
        if (Condition == null && (Children == null || Children.Count == 0)) return null;
        return ToNode(this, 1);
    }

    private static KumikoFilterExpression ToNode(KumikoFilterExpressionLayoutState state, int depth)
    {
        var node = new KumikoFilterExpression
        {
            Combination = state.Combination,
            IsNegated = state.IsNegated,
        };
        if (state.Condition != null)
        {
            node.ColumnKey = state.ColumnKey;
            node.Condition = state.Condition.ToFilterCondition();
        }
        else if (state.Children != null && depth < KumikoFilterExpression.MaxDepth)
        {
            foreach (var child in state.Children)
                if (child != null) node.Children.Add(ToNode(child, depth + 1));
        }
        return node;
    }
}
