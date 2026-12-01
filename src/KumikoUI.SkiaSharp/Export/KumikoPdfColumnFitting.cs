namespace KumikoUI.SkiaSharp.Export;

/// <summary>How the columns of a PDF export are fitted to the width of the page.</summary>
public enum KumikoPdfColumnFitting
{
    /// <summary>
    /// Every column on one page: when the columns are wider than the content area, the widths are scaled down (no
    /// column below its <c>MinWidth</c>) and the text with them, down to <see cref="KumikoPdfOptions.MinFontScale"/>.
    /// When that is not enough, the columns are split as with <see cref="SplitColumns"/>.
    /// </summary>
    ShrinkToFit,

    /// <summary>
    /// The columns keep their widths and are split into bands that each fit the page; every band is printed on its own
    /// page, and the first <see cref="KumikoPdfOptions.RepeatColumns"/> columns are repeated on every band so a row can
    /// be followed across pages.
    /// </summary>
    SplitColumns,

    /// <summary>The columns keep their widths; what does not fit the content area is cut off at the right margin.</summary>
    Fixed,
}
