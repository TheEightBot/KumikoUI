using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// A tooltip is about to show (<see cref="KumikoInputController.TooltipOpening"/>). Change <see cref="Text"/> to show other
/// text, or set <see cref="Cancel"/> to show nothing.
/// </summary>
public sealed class KumikoTooltipOpeningEventArgs : EventArgs
{
    internal KumikoTooltipOpeningEventArgs(
        HitRegion region, int rowIndex, KumikoColumn? column, object? dataItem, string? text)
    {
        Region = region;
        RowIndex = rowIndex;
        Column = column;
        DataItem = dataItem;
        Text = text;
    }

    /// <summary>What the pointer rests on: <see cref="HitRegion.Cell"/> or <see cref="HitRegion.HeaderCell"/>.</summary>
    public HitRegion Region { get; }

    /// <summary>The visible row of a cell; -1 for a header.</summary>
    public int RowIndex { get; }

    /// <summary>The column.</summary>
    public KumikoColumn? Column { get; }

    /// <summary>The row's data item for a cell; null for a header.</summary>
    public object? DataItem { get; }

    /// <summary>The text the tooltip will show. Set it to show other text; null or empty shows no tooltip.</summary>
    public string? Text { get; set; }

    /// <summary>Set to true to show no tooltip.</summary>
    public bool Cancel { get; set; }
}
