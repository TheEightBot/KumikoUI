using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>What a details panel renderer is told about the panel. Valid only during the call.</summary>
public readonly struct KumikoRowDetailsContext
{
    /// <summary>Creates the context of one panel, for a test of a renderer or for drawing a panel outside a grid.</summary>
    /// <param name="dataItem">The row's item.</param>
    /// <param name="rowIndex">The row in the current view.</param>
    /// <param name="bounds">The panel's rectangle.</param>
    /// <param name="isSelected">Whether the row is selected.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="source">The grid's source.</param>
    public KumikoRowDetailsContext(object dataItem, int rowIndex, KumikoRect bounds, bool isSelected, KumikoStyle style,
        KumikoSource source)
    {
        DataItem = dataItem;
        RowIndex = rowIndex;
        Bounds = bounds;
        IsSelected = isSelected;
        Style = style;
        Source = source;
    }

    /// <summary>The row's item.</summary>
    public object DataItem { get; }

    /// <summary>The row in the current view.</summary>
    public int RowIndex { get; }

    /// <summary>The panel's rectangle in the grid's viewport, whole even when a part of it is scrolled out.</summary>
    public KumikoRect Bounds { get; }

    /// <summary>Whether the row is selected. Always <c>false</c> while measuring.</summary>
    public bool IsSelected { get; }

    /// <summary>The grid's style: colors and fonts.</summary>
    public KumikoStyle Style { get; }

    /// <summary>The grid's source, for its columns and the display text of cells.</summary>
    public KumikoSource Source { get; }
}
