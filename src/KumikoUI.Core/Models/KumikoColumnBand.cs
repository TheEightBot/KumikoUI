using KumikoUI.Core.Layout;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// A labeled header over a set of columns (#346). Bands nest through <see cref="ParentKey"/>; a column joins a band
/// through <see cref="KumikoColumn.BandKey"/> (its innermost band). Pass the bands to
/// <see cref="KumikoSource.SetColumnBands"/>, or add them to the <c>ColumnBands</c> collection of the grid control.
/// </summary>
/// <remarks>
/// A band is a plain object that raises no change notification. After changing one that is already in a source, pass
/// the bands to <see cref="KumikoSource.SetColumnBands"/> again (which also checks the keys), or repaint the grid when
/// only <see cref="Header"/>, <see cref="HeaderCellStyle"/> or <see cref="HeaderTextAlignment"/> changed.
/// </remarks>
public sealed class KumikoColumnBand
{
    /// <summary>Identifies the band; required, and unique within the source.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The text shown in the band's header cell.</summary>
    public string Header { get; set; } = string.Empty;

    /// <summary>The <see cref="Key"/> of the enclosing band, or null for a top-level band.</summary>
    public string? ParentKey { get; set; }

    /// <summary>
    /// Overrides for this band's header cell (background, text color, font, padding, text alignment), like
    /// <see cref="KumikoColumn.HeaderCellStyle"/>; null uses the grid's band header style.
    /// </summary>
    public KumikoCellStyle? HeaderCellStyle { get; set; }

    /// <summary>
    /// Alignment of the band's text within its cell, unless <see cref="HeaderCellStyle"/> sets one. Default:
    /// <see cref="KumikoTextAlignment.Center"/>.
    /// </summary>
    public KumikoTextAlignment HeaderTextAlignment { get; set; } = KumikoTextAlignment.Center;

    /// <summary>Whether the user can drag the band, with its columns, to another place within its parent. Default: true.</summary>
    public bool AllowReorder { get; set; } = true;

    /// <summary>Whether dragging the band's right edge resizes its columns. Default: true.</summary>
    public bool AllowResize { get; set; } = true;

    // The text width last measured, with the text and font it was measured for.
    internal readonly HeaderMeasurement HeaderMeasure = new();
}

/// <summary>
/// A band as its source placed it: the bands from the outermost (index 0) to this one. One per band; columns refer to
/// the node of their innermost band.
/// </summary>
internal sealed class KumikoBandNode(KumikoColumnBand band, KumikoBandNode? parent)
{
    public KumikoColumnBand Band { get; } = band;

    /// <summary>The outermost band first, this band last; its length is the number of band rows above a column.</summary>
    public KumikoColumnBand[] Path { get; } = parent == null ? [band] : [.. parent.Path, band];
}
