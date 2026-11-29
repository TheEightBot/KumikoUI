using System.Globalization;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data.Expressions;

/// <summary>
/// A node of a parsed column expression, evaluated against one item. Nodes are immutable after parsing (the property
/// nodes cache their resolved path in an immutable holder), so one tree is evaluated from several threads at once.
/// An evaluation error sets the <c>error</c> argument and returns null; callers stop at the first error.
/// </summary>
internal abstract class ExpressionNode
{
    /// <summary>The height of the subtree (a leaf is 1), set by the parser to bound evaluation recursion.</summary>
    public int Depth { get; set; } = 1;

    public abstract object? Evaluate(object item, ref string? error);
}

/// <summary>A literal: a number, string, Boolean or null, boxed once.</summary>
internal sealed class LiteralNode(object? value) : ExpressionNode
{
    public object? Value { get; } = value;

    public override object? Evaluate(object item, ref string? error) => Value;
}

/// <summary>A property path of the item, read through <see cref="KumikoAccessorRegistry"/> and resolved once per item type.</summary>
internal sealed class PropertyNode(string path) : ExpressionNode
{
    private sealed record Resolution(Type Type, KumikoValuePath Path, bool Known);

    private Resolution? _resolution; // the last item type seen; replaced, never mutated

    public string Path { get; } = path;

    public override object? Evaluate(object item, ref string? error)
    {
        var type = item.GetType();
        var resolution = Volatile.Read(ref _resolution);
        if (resolution == null || !resolution.Path.IsCurrentFor(type, Path))
        {
            var resolved = KumikoAccessorRegistry.GetPath(type, Path);
            int dot = Path.IndexOf('.');
            string first = dot < 0 ? Path : Path[..dot];
            resolution = new Resolution(type, resolved, KumikoAccessorRegistry.GetSegmentAccessor(type, first) != null);
            Volatile.Write(ref _resolution, resolution);
        }
        if (!resolution.Known)
        {
            error = $"'{type.Name}' has no readable property '{Path}'";
            return null;
        }
        return resolution.Path.GetValue(item);
    }
}

/// <summary>A unary operator: <c>-</c>, <c>+</c> or <c>!</c>.</summary>
internal sealed class UnaryNode(TokenKind op, ExpressionNode operand) : ExpressionNode
{
    public override object? Evaluate(object item, ref string? error)
    {
        var value = operand.Evaluate(item, ref error);
        if (error != null) return null;
        return op switch
        {
            TokenKind.Not => ExpressionOperations.Not(value, ref error),
            TokenKind.Minus => ExpressionOperations.Negate(value, ref error),
            _ => ExpressionOperations.Plus(value, ref error),
        };
    }
}

/// <summary>A binary operator other than the short-circuit ones.</summary>
internal sealed class BinaryNode(TokenKind op, string symbol, ExpressionNode left, ExpressionNode right) : ExpressionNode
{
    public override object? Evaluate(object item, ref string? error)
    {
        var a = left.Evaluate(item, ref error);
        if (error != null) return null;
        var b = right.Evaluate(item, ref error);
        if (error != null) return null;
        return ExpressionOperations.Binary(op, symbol, a, b, ref error);
    }
}

/// <summary><c>&amp;&amp;</c> and <c>||</c>, which evaluate their right operand only when it decides the result.</summary>
internal sealed class LogicalNode(bool isAnd, ExpressionNode left, ExpressionNode right) : ExpressionNode
{
    public override object? Evaluate(object item, ref string? error)
    {
        string symbol = isAnd ? "and" : "or";
        bool a = ExpressionOperations.Truth(left.Evaluate(item, ref error), symbol, ref error);
        if (error != null) return null;
        if (isAnd ? !a : a) return ExpressionOperations.Box(a);
        bool b = ExpressionOperations.Truth(right.Evaluate(item, ref error), symbol, ref error);
        return error != null ? null : ExpressionOperations.Box(b);
    }
}

/// <summary><c>a ?? b</c>: <c>a</c> unless it is null.</summary>
internal sealed class CoalesceNode(ExpressionNode left, ExpressionNode right) : ExpressionNode
{
    public override object? Evaluate(object item, ref string? error)
    {
        var a = left.Evaluate(item, ref error);
        if (error != null) return null;
        return a ?? right.Evaluate(item, ref error);
    }
}

/// <summary><c>condition ? whenTrue : whenFalse</c>; a null condition counts as false.</summary>
internal sealed class ConditionalNode(ExpressionNode condition, ExpressionNode whenTrue, ExpressionNode whenFalse) : ExpressionNode
{
    public override object? Evaluate(object item, ref string? error)
    {
        bool test = ExpressionOperations.Truth(condition.Evaluate(item, ref error), "?:", ref error);
        if (error != null) return null;
        return (test ? whenTrue : whenFalse).Evaluate(item, ref error);
    }
}

/// <summary>
/// The operator semantics of column expressions. Numbers of any type mix: arithmetic is exact in
/// <see cref="decimal"/> when both operands are integral or decimal (falling back to <see cref="double"/> on overflow)
/// and in <see cref="double"/> when either is floating-point, like the grid's summaries. Arithmetic with null is null.
/// <c>+</c> concatenates when either operand is a string (null and non-strings formatted in the invariant culture).
/// Comparisons always return a Boolean: <c>==</c> treats null as equal only to null, and an ordering comparison
/// with null is false. Logical operators and <c>?:</c> take Booleans, with null as false.
/// </summary>
internal static class ExpressionOperations
{
    private static readonly object s_true = true;
    private static readonly object s_false = false;

    public static object Box(bool value) => value ? s_true : s_false;

    public static bool Truth(object? value, string symbol, ref string? error)
    {
        switch (value)
        {
            case null: return false;
            case bool b: return b;
            default:
                error ??= $"'{symbol}' needs a Boolean, not {Describe(value)}";
                return false;
        }
    }

    public static object? Not(object? value, ref string? error)
    {
        bool truth = Truth(value, "not", ref error);
        return error != null ? null : Box(!truth);
    }

    public static object? Negate(object? value, ref string? error)
    {
        switch (value)
        {
            case null: return null;
            case TimeSpan t: return -t;
        }
        if (KumikoComparer.TryGetNumber(value, out var n))
            return n.IsDecimal ? -n.AsDecimal : -n.AsDouble;
        error = $"'-' cannot be applied to {Describe(value)}";
        return null;
    }

    public static object? Plus(object? value, ref string? error)
    {
        if (value is null or TimeSpan || KumikoComparer.TryGetNumber(value, out _)) return value;
        error = $"'+' cannot be applied to {Describe(value)}";
        return null;
    }

    public static object? Binary(TokenKind op, string symbol, object? a, object? b, ref string? error)
    {
        switch (op)
        {
            case TokenKind.Equal: return Box(AreEqual(a, b));
            case TokenKind.NotEqual: return Box(!AreEqual(a, b));
            case TokenKind.Less or TokenKind.LessOrEqual or TokenKind.Greater or TokenKind.GreaterOrEqual:
            {
                if (a is null || b is null) return s_false;
                int? order = Compare(a, b);
                if (order is not { } c)
                {
                    error = $"'{symbol}' cannot compare {Describe(a)} with {Describe(b)}";
                    return null;
                }
                return Box(op switch
                {
                    TokenKind.Less => c < 0,
                    TokenKind.LessOrEqual => c <= 0,
                    TokenKind.Greater => c > 0,
                    _ => c >= 0,
                });
            }
            case TokenKind.Plus when a is string || b is string || a is char || b is char:
                return string.Concat(ToText(a), ToText(b));
        }

        if (a is null || b is null) return null;
        if (KumikoComparer.TryGetNumber(a, out var x) && KumikoComparer.TryGetNumber(b, out var y))
            return Arithmetic(op, symbol, x, y, ref error);
        if (DateArithmetic(op, a, b) is { } dated) return dated;
        error = $"'{symbol}' cannot be applied to {Describe(a)} and {Describe(b)}";
        return null;
    }

    private static object? Arithmetic(TokenKind op, string symbol, KumikoComparer.NumericValue x, KumikoComparer.NumericValue y, ref string? error)
    {
        if (x.IsDecimal && y.IsDecimal)
        {
            decimal l = x.AsDecimal, r = y.AsDecimal;
            if (op is TokenKind.Slash or TokenKind.Percent && r == 0m)
            {
                error = "Division by zero";
                return null;
            }
            try
            {
                return op switch
                {
                    TokenKind.Plus => l + r,
                    TokenKind.Minus => l - r,
                    TokenKind.Star => l * r,
                    TokenKind.Slash => l / r,
                    _ => l % r,
                };
            }
            catch (OverflowException)
            {
                // Out of decimal's range: the result is approximate, in double.
            }
        }
        double dl = x.AsDouble, dr = y.AsDouble;
        return op switch
        {
            TokenKind.Plus => dl + dr,
            TokenKind.Minus => dl - dr,
            TokenKind.Star => dl * dr,
            TokenKind.Slash => dl / dr,
            TokenKind.Percent => dl % dr,
            _ => Unsupported(symbol, ref error),
        };
    }

    private static object? Unsupported(string symbol, ref string? error)
    {
        error = $"Unsupported operator '{symbol}'";
        return null;
    }

    /// <summary>Date and time arithmetic: date − date, date ± time span, time span ± time span.</summary>
    private static object? DateArithmetic(TokenKind op, object a, object b) => (op, a, b) switch
    {
        (TokenKind.Minus, DateTime l, DateTime r) => l - r,
        (TokenKind.Minus, DateTimeOffset l, DateTimeOffset r) => l - r,
        (TokenKind.Minus, DateOnly l, DateOnly r) => TimeSpan.FromDays(l.DayNumber - r.DayNumber),
        (TokenKind.Plus, DateTime l, TimeSpan r) => l + r,
        (TokenKind.Plus, TimeSpan l, DateTime r) => r + l,
        (TokenKind.Minus, DateTime l, TimeSpan r) => l - r,
        (TokenKind.Plus, DateTimeOffset l, TimeSpan r) => l + r,
        (TokenKind.Plus, TimeSpan l, DateTimeOffset r) => r + l,
        (TokenKind.Minus, DateTimeOffset l, TimeSpan r) => l - r,
        (TokenKind.Plus, TimeSpan l, TimeSpan r) => l + r,
        (TokenKind.Minus, TimeSpan l, TimeSpan r) => l - r,
        _ => null,
    };

    private static bool AreEqual(object? a, object? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (KumikoComparer.TryGetNumber(a, out var x) && KumikoComparer.TryGetNumber(b, out var y))
            return x.CompareTo(y) == 0;
        if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
        return a.Equals(b);
    }

    private static int? Compare(object a, object b)
    {
        if (KumikoComparer.TryGetNumber(a, out var x) && KumikoComparer.TryGetNumber(b, out var y))
            return x.CompareTo(y);
        if (a is string sa && b is string sb) return string.CompareOrdinal(sa, sb);
        if (a.GetType() == b.GetType() && a is IComparable comparable) return comparable.CompareTo(b);
        return null;
    }

    private static string ToText(object? value) => value switch
    {
        null => string.Empty,
        string s => s,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static string Describe(object value) => value switch
    {
        string s => $"the text \"{s}\"",
        _ => $"a {value.GetType().Name} ({ToText(value)})",
    };
}
