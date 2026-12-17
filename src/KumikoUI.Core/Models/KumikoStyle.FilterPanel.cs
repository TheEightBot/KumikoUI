using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The filter panel, a bar at the bottom of the grid that says what is filtered (#374).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// When the filter panel is shown: a bar at the bottom of the grid, below the pinned summary rows, with the active
    /// filters in words (<see cref="KumikoSource.GetFilterSummary"/>) and a button that clears them all. It takes its
    /// height from the rows. Default: <see cref="KumikoFilterPanelVisibility.Never"/>.
    /// </summary>
    public KumikoFilterPanelVisibility FilterPanelVisibility { get; set => Set(ref field, value); }

    /// <summary>Height of the filter panel in pixels, while it is shown. Default: 32.</summary>
    public float FilterPanelHeight { get; set => Set(ref field, value); } = 32f;

    /// <summary>Background color of the filter panel. Default: the theme's surface variant color.</summary>
    public KumikoColor FilterPanelBackgroundColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.SurfaceVariant;

    /// <summary>Color of the filter panel's text; its button uses <see cref="AccentColor"/>. Default: the theme's text color.</summary>
    public KumikoColor FilterPanelTextColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Text;

    /// <summary>Font of the filter panel's text and button. Default: 12.</summary>
    public KumikoFont FilterPanelFont { get; set => Set(ref field, value); } = new("Default", 12);
}
