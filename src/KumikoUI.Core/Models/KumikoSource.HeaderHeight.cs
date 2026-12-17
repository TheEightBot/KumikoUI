namespace KumikoUI.Core.Models;

// The measured height of the column header row (#379). It depends on this source's columns and on the style only, and is
// kept here so that everything that computes KumikoGridGeometry from the two sees the same height.
public partial class KumikoSource
{
    private KumikoStyle? _headerHeightStyle;
    private float _headerHeight;

    /// <summary>
    /// The height of the column header row drawn with <paramref name="style"/>: <see cref="KumikoStyle.HeaderHeight"/>,
    /// or the height the last frame measured while <see cref="KumikoStyle.AutoHeaderHeight"/> is on.
    /// </summary>
    internal float GetHeaderRowHeight(KumikoStyle style) =>
        style.AutoHeaderHeight && ReferenceEquals(_headerHeightStyle, style)
            ? Math.Max(style.HeaderHeight, _headerHeight)
            : style.HeaderHeight;

    /// <summary>Stores what the tallest wrapped header needs in <paramref name="style"/>; returns whether the row's height changed.</summary>
    internal bool SetMeasuredHeaderHeight(KumikoStyle style, float height)
    {
        float before = GetHeaderRowHeight(style);
        (_headerHeightStyle, _headerHeight) = (style, height);
        return GetHeaderRowHeight(style) != before;
    }
}
