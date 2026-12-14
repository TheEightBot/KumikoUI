using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Defines visual properties for an entire row.
/// All properties are nullable; a null value means "inherit from grid-level style".
/// </summary>
public sealed class KumikoRowStyle
{
    /// <summary>Background color of the row.</summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? BackgroundColor { get; set; }

    /// <summary>Text color for all cells in the row.</summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? TextColor { get; set; }

    /// <summary>Font for all cells in the row.</summary>
    public KumikoFont? Font { get; set; }

    /// <summary>
    /// Color of a border drawn inside the row's edges (#400); null (the default) draws none. The border spans the row's
    /// cells; <see cref="KumikoBorderSides.Left"/> and <see cref="KumikoBorderSides.Right"/> are the row's outer ends.
    /// It sits above the grid lines and under the current cell's border.
    /// </summary>
    [System.ComponentModel.TypeConverter(typeof(KumikoUI.Core.Rendering.KumikoColorTypeConverter))]
    public KumikoColor? BorderColor { get; set; }

    /// <summary>Width of the border in pixels, drawn inside the row; null means 1. Zero or less draws no border.</summary>
    public float? BorderWidth { get; set; }

    /// <summary>The sides the border is drawn on; null means <see cref="KumikoBorderSides.All"/>.</summary>
    public KumikoBorderSides? BorderSides { get; set; }

    /// <summary>
    /// Returns true if any property is set (non-null).
    /// </summary>
    public bool HasOverrides =>
        BackgroundColor.HasValue || TextColor.HasValue || Font.HasValue ||
        BorderColor.HasValue || BorderWidth.HasValue || BorderSides.HasValue;
}
