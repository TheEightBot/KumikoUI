namespace KumikoUI.Core.Models;

/// <summary>
/// Draws one of three icons in front of a numeric cell's text, by where the value lies between the column's lowest and
/// highest value (#369): arrows for a trend, discs or flags for a status. The icon is also announced to screen readers
/// ("Low", "Medium" or "High", in the grid's language) after the cell's text. Cells that are not numbers get no icon.
/// </summary>
public sealed class KumikoIconSetRule : KumikoFormatRule
{
    private KumikoIconSet _iconSet = KumikoIconSet.Arrows3;
    private bool _showValue = true;
    private double? _minimum, _maximum;

    /// <summary>The icons: <see cref="KumikoIconSet.Arrows3"/> (the default), <see cref="KumikoIconSet.Circles3"/> or <see cref="KumikoIconSet.Flags3"/>.</summary>
    public KumikoIconSet IconSet
    {
        get => _iconSet;
        set => Set(ref _iconSet, value);
    }

    /// <summary>
    /// The two boundaries between the low, medium and high icon, as a percent of the range (0 the lowest value, 100 the
    /// highest), ascending. Default 33 and 67: the lowest third gets the low icon, the highest third the high one. A list
    /// that does not hold exactly two values is ignored in favor of the defaults. Edit it in place or replace it.
    /// </summary>
    public IList<double> Thresholds { get; } = new List<double> { 33d, 67d };

    /// <summary>Whether the cell's text is drawn next to the icon (the default), or only the icon.</summary>
    public bool ShowValue
    {
        get => _showValue;
        set => Set(ref _showValue, value);
    }

    /// <summary>The value at 0 percent; null (the default) uses the column's lowest value in the view.</summary>
    public double? Minimum
    {
        get => _minimum;
        set => Set(ref _minimum, value);
    }

    /// <summary>The value at 100 percent; null (the default) uses the column's highest value in the view.</summary>
    public double? Maximum
    {
        get => _maximum;
        set => Set(ref _maximum, value);
    }

    internal override bool NeedsRange => _minimum == null || _maximum == null;

    /// <summary>The icon level of a number in the column (see <see cref="LevelAt"/>); false when the range is unknown.</summary>
    internal bool TryGetLevel(double value, KumikoColumn column, out int level)
    {
        level = 0;
        if (!TryGetFraction(value, _minimum, _maximum, column, out double t)) return false;
        level = LevelAt(t);
        return true;
    }

    /// <summary>The icon level, 0 (low), 1 (medium) or 2 (high), for a position between 0 and 1 of the range.</summary>
    internal int LevelAt(double t)
    {
        double low = 33d, high = 67d;
        if (Thresholds.Count == 2) { low = Thresholds[0]; high = Thresholds[1]; }
        double percent = Math.Clamp(t, 0d, 1d) * 100d;
        return percent < low ? 0 : percent < high ? 1 : 2;
    }
}
