using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The look of skeleton rows (#390).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Color of the bars of skeleton rows (<see cref="KumikoSource.ShowSkeletonRows"/>). Themes take it from
    /// <see cref="KumikoThemeTokens.Border"/>.
    /// </summary>
    public KumikoColor SkeletonColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Border;

    /// <summary>
    /// Color the bars of skeleton rows pulse to and back from; with <see cref="EnableAnimations"/> false or reduced motion they
    /// keep <see cref="SkeletonColor"/>. Themes take the middle between that color and <see cref="KumikoThemeTokens.Surface"/>.
    /// </summary>
    public KumikoColor SkeletonHighlightColor { get; set => Set(ref field, value); } =
        Mix(KumikoThemeTokens.Light.Border, KumikoThemeTokens.Light.Surface, 1, 2);

    /// <summary>Corner radius of the bars of skeleton rows, in logical units. 0 draws square corners. Default 4.</summary>
    public float SkeletonCornerRadius { get; set => Set(ref field, value); } = 4f;

    /// <summary>The color <paramref name="step"/> steps of <paramref name="steps"/> on the way from one color to another.</summary>
    internal static KumikoColor Mix(KumikoColor from, KumikoColor to, int step, int steps)
    {
        byte Channel(int a, int b) => (byte)(a + (b - a) * step / steps);
        return new KumikoColor(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B), Channel(from.A, to.A));
    }
}
