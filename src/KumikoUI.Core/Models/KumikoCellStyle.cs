using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Defines visual properties for an individual cell.
/// All properties are nullable; a null value means "inherit from grid-level style".
/// </summary>
public sealed class KumikoCellStyle
{
    /// <summary>Background color of the cell.</summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? BackgroundColor { get; set; }

    /// <summary>Text color of the cell.</summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? TextColor { get; set; }

    /// <summary>Font for cell text.</summary>
    public KumikoFont? Font { get; set; }

    /// <summary>Cell content padding in pixels.</summary>
    public float? Padding { get; set; }

    /// <summary>Text alignment override.</summary>
    public KumikoTextAlignment? TextAlignment { get; set; }

    /// <summary>
    /// Color of a border drawn inside the cell's edges (#400); null (the default) draws none. Borders sit above the grid
    /// lines and under the current cell's border. <see cref="BorderWidth"/> and <see cref="BorderSides"/> do nothing
    /// without it. On a header style (<see cref="KumikoColumn.HeaderCellStyle"/>) it outlines the header cell.
    /// </summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? BorderColor { get; set; }

    /// <summary>
    /// Width of the border in pixels, drawn inside the cell; null means 1. Zero or less draws no border. A width larger
    /// than half the cell is cut to it.
    /// </summary>
    public float? BorderWidth { get; set; }

    /// <summary>The sides the border is drawn on; null means <see cref="KumikoBorderSides.All"/>.</summary>
    public KumikoBorderSides? BorderSides { get; set; }

    /// <summary>
    /// Returns true if any property is set (non-null), meaning this style has overrides.
    /// </summary>
    public bool HasOverrides =>
        BackgroundColor.HasValue || TextColor.HasValue || Font.HasValue ||
        Padding.HasValue || TextAlignment.HasValue ||
        BorderColor.HasValue || BorderWidth.HasValue || BorderSides.HasValue;

    /// <summary>
    /// Merge two KumikoCellStyle instances. Values from <paramref name="primary"/> take precedence;
    /// any null properties fall back to <paramref name="fallback"/>.
    /// Returns null when both inputs are null, and the other input itself (not a copy) when one is null.
    /// </summary>
    public static KumikoCellStyle? Merge(KumikoCellStyle? primary, KumikoCellStyle? fallback)
    {
        if (primary == null) return fallback;
        if (fallback == null) return primary;
        return new KumikoCellStyle
        {
            BackgroundColor = primary.BackgroundColor ?? fallback.BackgroundColor,
            TextColor = primary.TextColor ?? fallback.TextColor,
            Font = primary.Font ?? fallback.Font,
            Padding = primary.Padding ?? fallback.Padding,
            TextAlignment = primary.TextAlignment ?? fallback.TextAlignment,
            BorderColor = primary.BorderColor ?? fallback.BorderColor,
            BorderWidth = primary.BorderWidth ?? fallback.BorderWidth,
            BorderSides = primary.BorderSides ?? fallback.BorderSides,
        };
    }
}
