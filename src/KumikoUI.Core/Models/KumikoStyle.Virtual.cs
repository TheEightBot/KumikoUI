using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The look of the rows a virtual source has not loaded yet (#360).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Color of the bar each cell shows while its row is being loaded from a <see cref="KumikoSource.VirtualSource"/>.
    /// Themes take it from <see cref="KumikoThemeTokens.Border"/>.
    /// </summary>
    public KumikoColor PlaceholderRowColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Border;
}
