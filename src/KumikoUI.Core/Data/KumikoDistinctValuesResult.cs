namespace KumikoUI.Core.Data;

/// <summary>The distinct values of a column an <see cref="IKumikoDistinctValuesSource"/> lists for its filter.</summary>
public sealed class KumikoDistinctValuesResult
{
    /// <summary>Creates a result.</summary>
    /// <param name="values">The values, in the order the filter shows them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
    public KumikoDistinctValuesResult(IReadOnlyList<KumikoDistinctValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Values = values;
    }

    /// <summary>A result of raw values: the grid shows each in the column's format.</summary>
    /// <param name="values">The values; null is the blank one.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
    public static KumikoDistinctValuesResult FromValues(IEnumerable<object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new KumikoDistinctValuesResult(values.Select(v => new KumikoDistinctValue(v)).ToArray());
    }

    /// <summary>The values, in the order the filter shows them.</summary>
    public IReadOnlyList<KumikoDistinctValue> Values { get; }

    /// <summary>
    /// Whether there are more values than <see cref="Values"/> holds: the source stopped at a limit. The filter says so
    /// below its list. Default <c>false</c>.
    /// </summary>
    public bool IsTruncated { get; init; }
}

/// <summary>One distinct value of a column: the value, and the text of the cells that hold it.</summary>
/// <param name="Value">The value as the rows hold it; null is the blank one.</param>
/// <param name="Text">
/// The text the grid shows for the value, which the filter lists and compares; null to let the grid format
/// <paramref name="Value"/> as the column does.
/// </param>
public readonly record struct KumikoDistinctValue(object? Value, string? Text = null);
