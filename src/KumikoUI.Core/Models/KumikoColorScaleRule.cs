using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Colors a numeric cell's background along a two- or three-color scale between the column's lowest and highest value
/// (#369): a heat map. Cells that are not numbers are left alone. The range is the column's range over the rows in the
/// view, computed when the view is built, unless <see cref="Minimum"/> and <see cref="Maximum"/> are set.
/// </summary>
public sealed class KumikoColorScaleRule : KumikoFormatRule
{
    private KumikoColor _minColor = new(248, 105, 107);
    private KumikoColor? _midColor;
    private KumikoColor _maxColor = new(99, 190, 123);
    private double? _minimum, _maximum;

    /// <summary>The color of the lowest value. Default a red (#F8696B).</summary>
    public KumikoColor MinColor
    {
        get => _minColor;
        set => Set(ref _minColor, value);
    }

    /// <summary>The color halfway between the lowest and the highest value; null (the default) blends the two ends directly.</summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? MidColor
    {
        get => _midColor;
        set => Set(ref _midColor, value);
    }

    /// <summary>The color of the highest value. Default a green (#63BE7B).</summary>
    public KumikoColor MaxColor
    {
        get => _maxColor;
        set => Set(ref _maxColor, value);
    }

    /// <summary>The value that gets <see cref="MinColor"/>; null (the default) uses the column's lowest value in the view.</summary>
    public double? Minimum
    {
        get => _minimum;
        set => Set(ref _minimum, value);
    }

    /// <summary>The value that gets <see cref="MaxColor"/>; null (the default) uses the column's highest value in the view.</summary>
    public double? Maximum
    {
        get => _maximum;
        set => Set(ref _maximum, value);
    }

    internal override bool NeedsRange => _minimum == null || _maximum == null;

    /// <summary>The color for a position between 0 (lowest) and 1 (highest) of the range.</summary>
    internal KumikoColor ColorAt(double t)
    {
        t = Math.Clamp(t, 0d, 1d);
        if (_midColor is not { } mid) return Lerp(_minColor, _maxColor, t);
        return t < 0.5 ? Lerp(_minColor, mid, t * 2d) : Lerp(mid, _maxColor, (t - 0.5) * 2d);
    }

    private static KumikoColor Lerp(KumikoColor a, KumikoColor b, double t) => new(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t), (byte)Math.Round(a.A + (b.A - a.A) * t));
}
