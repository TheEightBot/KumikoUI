namespace KumikoUI.Core.Models;

/// <summary>
/// A declarative conditional formatting rule of a column (#369): a <see cref="KumikoValueRule"/>, a
/// <see cref="KumikoColorScaleRule"/>, a <see cref="KumikoDataBarRule"/> or a <see cref="KumikoIconSetRule"/>. They are
/// kept in <see cref="KumikoColumn.FormatRules"/>, evaluated in order for each cell, and can be declared in XAML. The
/// first rule that sets a style member wins that member. The class cannot be derived from outside the library.
/// </summary>
public abstract class KumikoFormatRule
{
    private bool _stopIfTrue;

    /// <summary>Raised when a member changed, so the column can repaint and recompute what it prepared.</summary>
    internal event Action? Changed;

    internal KumikoFormatRule() { }

    /// <summary>
    /// When true and this rule applies to a cell, the rules after it are not evaluated for that cell. A rule that does
    /// not apply (a value rule that does not match) never stops anything. Default false.
    /// </summary>
    public bool StopIfTrue
    {
        get => _stopIfTrue;
        set => Set(ref _stopIfTrue, value);
    }

    /// <summary>Whether the rule needs the column's lowest and highest value (a scale, bar or icon set without both bounds).</summary>
    internal virtual bool NeedsRange => false;

    /// <summary>
    /// Where <paramref name="value"/> lies between the rule's bounds (or, for a bound that is null, the column's range),
    /// 0 for the lowest and 1 for the highest, cut to that interval. Half when the range is a single value. False when no
    /// range is known (the column has no number).
    /// </summary>
    internal static bool TryGetFraction(double value, double? minimum, double? maximum, KumikoColumn column, out double t)
    {
        t = 0d;
        double lo, hi;
        if (minimum is { } min) lo = min;
        else if (column.HasRange) lo = column.RangeMin;
        else return false;
        if (maximum is { } max) hi = max;
        else if (column.HasRange) hi = column.RangeMax;
        else return false;

        t = hi > lo ? Math.Clamp((value - lo) / (hi - lo), 0d, 1d) : 0.5d;
        return true;
    }

    /// <summary>Sets a field and raises <see cref="Changed"/> when the value is another one.</summary>
    private protected bool Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Tells the column the rule changed in a way a field setter did not see (an edited list).</summary>
    private protected void RaiseChanged() => Changed?.Invoke();
}
