using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The filter row, a band of filter cells under the column headers (#343).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Whether a filter row is shown under the column headers: one cell per column, in which the user types (or picks)
    /// a value to filter the rows by, with the operator on its left and a clear button on its right while the column is
    /// filtered. The row is part of the header band: it does not scroll vertically, and frozen columns keep their
    /// filter cells in their pane. Default: false.
    /// </summary>
    public bool ShowFilterRow { get; set => Set(ref field, value); }

    /// <summary>Height of the filter row in pixels, while <see cref="ShowFilterRow"/> is on. Default: 36.</summary>
    public float FilterRowHeight { get; set => Set(ref field, value); } = 36f;

    /// <summary>Background color of the filter row. Default: the theme's surface color.</summary>
    public KumikoColor FilterRowBackgroundColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Surface;

    /// <summary>Color of the filter values in the filter row. Default: the theme's text color.</summary>
    public KumikoColor FilterRowTextColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Text;

    /// <summary>
    /// Color of the filter row's operator symbols, and of the placeholder in a cell without a filter. Default: the
    /// theme's secondary text color.
    /// </summary>
    public KumikoColor FilterRowPlaceholderColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.TextSecondary;
}
