namespace KumikoUI.Core.Models;

/// <summary>The look of the cells a per-cell read-only rule locks (#358).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Style of the cells <see cref="Editing.EditSession.CellReadOnlyResolver"/> marks read-only, for example a muted
    /// text color. <c>null</c> (the default) draws them like any other cell. Cells that are read-only because the grid
    /// or the column is do not get it.
    /// </summary>
    /// <remarks>
    /// Each value applies only where nothing more specific sets it: <see cref="CellStyleResolver"/> comes first, then
    /// the column's <see cref="KumikoColumn.CellStyle"/>, then this style, then <see cref="RowStyleResolver"/>, then the
    /// grid-level values.
    /// </remarks>
    public KumikoCellStyle? ReadOnlyCellStyle { get; set => Set(ref field, value); }
}
