namespace KumikoUI.Core.Models;

/// <summary>Event data for <see cref="KumikoSource.FilterExpressionChanged"/>.</summary>
public sealed class KumikoFilterExpressionChangedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="oldExpression">The expression before the change, or null.</param>
    /// <param name="newExpression">The expression after the change, or null.</param>
    public KumikoFilterExpressionChangedEventArgs(KumikoFilterExpression? oldExpression, KumikoFilterExpression? newExpression)
    {
        OldExpression = oldExpression;
        NewExpression = newExpression;
    }

    /// <summary>The source's (read-only) expression before the change, or null when there was none.</summary>
    public KumikoFilterExpression? OldExpression { get; }

    /// <summary>The source's (read-only) expression after the change (<see cref="KumikoSource.FilterExpression"/>), or null when it was cleared.</summary>
    public KumikoFilterExpression? NewExpression { get; }
}
