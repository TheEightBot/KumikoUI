using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>One changed cell: whose, which column, and the value before and after.</summary>
public readonly record struct KumikoCellChange
{
    /// <summary>Creates the change of a cell.</summary>
    /// <param name="dataItem">The row's item.</param>
    /// <param name="column">The cell's column.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public KumikoCellChange(object dataItem, KumikoColumn column)
    {
        DataItem = dataItem ?? throw new ArgumentNullException(nameof(dataItem));
        Column = column ?? throw new ArgumentNullException(nameof(column));
    }

    /// <summary>The row's item.</summary>
    public object DataItem { get; init; }

    /// <summary>The cell's column.</summary>
    public KumikoColumn Column { get; init; }

    /// <summary>The value before the change.</summary>
    public object? OldValue { get; init; }

    /// <summary>The value after the change.</summary>
    public object? NewValue { get; init; }
}
