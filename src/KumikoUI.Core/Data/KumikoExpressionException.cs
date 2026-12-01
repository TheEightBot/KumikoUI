namespace KumikoUI.Core.Data;

/// <summary>
/// Thrown when a column expression (<see cref="Models.KumikoColumn.Expression"/>) cannot be parsed. It is thrown when
/// the expression is assigned, so a mistake in XAML surfaces when the page loads rather than when a cell is drawn.
/// Errors found while evaluating a parsed expression against an item are never thrown; they are reported through
/// <see cref="Models.KumikoSource.UnboundValueRequested"/>.
/// </summary>
public sealed class KumikoExpressionException : FormatException
{
    /// <summary>Creates the exception for <paramref name="expression"/> with an error at <paramref name="position"/>.</summary>
    /// <param name="message">What is wrong, without the position.</param>
    /// <param name="expression">The expression text.</param>
    /// <param name="position">The zero-based character offset of the error in <paramref name="expression"/>.</param>
    public KumikoExpressionException(string message, string expression, int position)
        : base($"{message} (at position {position} in \"{expression}\")")
    {
        Expression = expression;
        Position = position;
        Reason = message;
    }

    /// <summary>The expression text that failed to parse.</summary>
    public string Expression { get; }

    /// <summary>The zero-based character offset in <see cref="Expression"/> where the error was found.</summary>
    public int Position { get; }

    /// <summary>What is wrong, without the position (the <see cref="Exception.Message"/> includes both).</summary>
    public string Reason { get; }
}
