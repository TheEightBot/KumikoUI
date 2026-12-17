using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Provides data for the <c>CellPointerEntered</c> and <c>CellPointerExited</c> events (#397): the cell, header, group
/// row or summary row a mouse or pen pointer moved onto or off.
/// </summary>
public sealed class KumikoCellPointerEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoCellPointerEventArgs"/> class.</summary>
    /// <param name="region">What the pointer entered or left.</param>
    /// <param name="rowIndex">The visible row, or -1 for a header.</param>
    /// <param name="columnIndex">The column's index in <see cref="KumikoSource.Columns"/>, or -1 for a full-width row.</param>
    /// <param name="column">The column, or null for a full-width row.</param>
    /// <param name="dataItem">The row's data item, or null for a header or a row that is not a data row.</param>
    /// <param name="x">The pointer's x in viewport coordinates.</param>
    /// <param name="y">The pointer's y in viewport coordinates.</param>
    /// <param name="deviceType">The pointer device.</param>
    public KumikoCellPointerEventArgs(
        HitRegion region, int rowIndex, int columnIndex, KumikoColumn? column, object? dataItem,
        float x, float y, KumikoPointerDeviceType deviceType)
    {
        Region = region;
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        Column = column;
        DataItem = dataItem;
        X = x;
        Y = y;
        DeviceType = deviceType;
    }

    /// <summary>
    /// Gets what the pointer entered or left: <see cref="HitRegion.Cell"/>, <see cref="HitRegion.HeaderCell"/> (also
    /// for its filter icon, menu button and resize grip), <see cref="HitRegion.GroupHeaderRow"/>,
    /// <see cref="HitRegion.GroupSummaryRow"/> or <see cref="HitRegion.TableSummaryRow"/>.
    /// </summary>
    public HitRegion Region { get; }

    /// <summary>Gets the visible row index, or -1 for a header.</summary>
    public int RowIndex { get; }

    /// <summary>Gets the column's index, or -1 for a row that spans the grid.</summary>
    public int ColumnIndex { get; }

    /// <summary>Gets the column, or null for a row that spans the grid.</summary>
    public KumikoColumn? Column { get; }

    /// <summary>Gets the row's data item, or null for a header or a row that is not a data row.</summary>
    public object? DataItem { get; }

    /// <summary>Gets the pointer's x in viewport coordinates, like <see cref="KumikoCellTappedEventArgs.X"/>.</summary>
    public float X { get; }

    /// <summary>Gets the pointer's y in viewport coordinates.</summary>
    public float Y { get; }

    /// <summary>Gets the pointer device: a mouse or a pen (a finger never hovers).</summary>
    public KumikoPointerDeviceType DeviceType { get; }
}
