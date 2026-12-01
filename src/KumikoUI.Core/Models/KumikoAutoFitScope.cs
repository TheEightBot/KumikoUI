namespace KumikoUI.Core.Models;

/// <summary>Which rows an auto-fit of several columns measures (see <see cref="KumikoRenderer.AutoFitColumns"/>).</summary>
public enum KumikoAutoFitScope
{
    /// <summary>
    /// The rows on screen in the last frame plus the first and last
    /// <see cref="Layout.KumikoLayoutEngine.AutoFitSampleRows"/> rows of the view: the same cells, and so the same
    /// widths, as a double-click on a resize grip. Costs the same on any number of rows.
    /// </summary>
    Sampled,

    /// <summary>
    /// Every data row of the current view (group header and group summary rows are skipped). One text measurement
    /// per cell, so the cost is rows times columns; 100,000 rows in 20 columns is two million measurements.
    /// </summary>
    AllRows,
}
