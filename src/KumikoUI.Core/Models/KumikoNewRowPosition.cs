namespace KumikoUI.Core.Models;

/// <summary>Where the grid shows the row that adds an item (see <see cref="KumikoSource.NewRowPosition"/>).</summary>
public enum KumikoNewRowPosition
{
    /// <summary>There is no such row. The default.</summary>
    None,

    /// <summary>Below the header and the top summary rows, above the first row. It does not scroll with the rows.</summary>
    Top,

    /// <summary>After the last row. It scrolls with the rows.</summary>
    Bottom
}
