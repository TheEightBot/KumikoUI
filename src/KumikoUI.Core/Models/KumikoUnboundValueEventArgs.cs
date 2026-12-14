namespace KumikoUI.Core.Models;

/// <summary>
/// Data for <see cref="KumikoSource.UnboundValueRequested"/>: a computed or unbound column needs a value for an item
/// that the grid cannot produce itself. Set <see cref="Value"/> to supply it.
/// </summary>
public sealed class KumikoUnboundValueEventArgs : EventArgs
{
    private object? _value;

    /// <summary>Creates the event data.</summary>
    /// <param name="column">The column being read.</param>
    /// <param name="dataItem">The row item.</param>
    /// <param name="error">Why the value could not be computed, or null when an unbound column simply has no value yet.</param>
    public KumikoUnboundValueEventArgs(KumikoColumn column, object dataItem, string? error)
    {
        Column = column;
        DataItem = dataItem;
        Error = error;
    }

    /// <summary>The column being read.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The row item.</summary>
    public object DataItem { get; }

    /// <summary>
    /// Why the value could not be computed: the evaluation error of an <see cref="KumikoColumn.Expression"/> (an
    /// unknown property, a type mismatch, a division by zero) or the message of an exception a
    /// <see cref="KumikoColumn.ValueComputer"/> threw. Null when an <see cref="KumikoColumn.IsUnbound"/> column has no
    /// stored value for the item yet.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// The value to use for the cell. Setting it (even to null) marks the request handled
    /// (<see cref="HasValue"/>). For an unbound column the value is then stored, so the event is raised once per item;
    /// for an expression or computer error it is used for this read only.
    /// </summary>
    public object? Value
    {
        get => _value;
        set
        {
            _value = value;
            HasValue = true;
        }
    }

    /// <summary>Whether a handler set <see cref="Value"/>.</summary>
    public bool HasValue { get; private set; }
}
