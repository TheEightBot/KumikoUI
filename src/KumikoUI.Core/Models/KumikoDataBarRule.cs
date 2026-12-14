using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Draws a bar behind a numeric cell's text whose length shows where the value lies between the column's lowest and
/// highest value (#369). Cells that are not numbers get no bar. The range is the column's range over the rows in the
/// view, computed when the view is built, unless <see cref="Minimum"/> and <see cref="Maximum"/> are set.
/// </summary>
public sealed class KumikoDataBarRule : KumikoFormatRule
{
    private KumikoColor _fillColor = new(99, 142, 198, 160);
    private double? _minimum, _maximum;

    /// <summary>The bar's color; a partly transparent one lets the text and the row show through. Default a translucent blue.</summary>
    public KumikoColor FillColor
    {
        get => _fillColor;
        set => Set(ref _fillColor, value);
    }

    /// <summary>The value drawn with an empty bar; null (the default) uses the column's lowest value in the view.</summary>
    public double? Minimum
    {
        get => _minimum;
        set => Set(ref _minimum, value);
    }

    /// <summary>The value drawn with a full bar; null (the default) uses the column's highest value in the view.</summary>
    public double? Maximum
    {
        get => _maximum;
        set => Set(ref _maximum, value);
    }

    internal override bool NeedsRange => _minimum == null || _maximum == null;
}
