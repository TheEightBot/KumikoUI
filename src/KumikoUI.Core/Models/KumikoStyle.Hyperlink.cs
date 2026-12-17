using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The look of <see cref="KumikoColumnType.Hyperlink"/> cells (#375).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>Text and underline color of a hyperlink. Default: a blue (0, 102, 204); the Dark and High Contrast themes set their own.</summary>
    public KumikoColor HyperlinkColor { get; set => Set(ref field, value); } = new KumikoColor(0, 102, 204);

    /// <summary>The color of a hyperlink under the pointer. Null (the default) keeps <see cref="HyperlinkColor"/>.</summary>
    public KumikoColor? HyperlinkHoverColor { get; set => Set(ref field, value); }

    /// <summary>Whether a hyperlink is underlined. Default true.</summary>
    public bool HyperlinkUnderline { get; set => Set(ref field, value); } = true;
}
