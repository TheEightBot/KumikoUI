using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The header bands stacked over the column headers (#346).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Height in pixels of each row of header bands above the column headers, shown while the source has bands
    /// (<see cref="KumikoSource.SetColumnBands"/>) that its columns belong to. <see cref="HeaderHeight"/> stays the
    /// height of the column header row below them. Default: 32.
    /// </summary>
    public float BandHeaderHeight { get; set => Set(ref field, value); } = 32f;

    /// <summary>Background color of a band's header cell. Default: the column header's.</summary>
    public KumikoColor BandHeaderBackgroundColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.SurfaceVariant;

    /// <summary>Text color of a band's header cell. Default: the column header's.</summary>
    public KumikoColor BandHeaderTextColor { get; set => Set(ref field, value); } = KumikoColor.Black;

    /// <summary>Font of a band's header cell. Default: the column header's.</summary>
    public KumikoFont BandHeaderFont { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.HeadingFont;

    /// <summary>Color of the lines beside and below a band's header cell. Default: the column header's border.</summary>
    public KumikoColor BandHeaderBorderColor { get; set => Set(ref field, value); } = new(200, 200, 200);
}
