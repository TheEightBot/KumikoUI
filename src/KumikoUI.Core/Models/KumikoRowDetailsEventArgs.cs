using System.ComponentModel;

namespace KumikoUI.Core.Models;

/// <summary>
/// Data for <see cref="KumikoRowDetails.Expanding"/>: set <see cref="CancelEventArgs.Cancel"/> to keep the row's details
/// as they are.
/// </summary>
public sealed class KumikoRowDetailsExpandingEventArgs : CancelEventArgs
{
    internal KumikoRowDetailsExpandingEventArgs(object dataItem, int rowIndex, bool isExpanding)
    {
        DataItem = dataItem;
        RowIndex = rowIndex;
        IsExpanding = isExpanding;
    }

    /// <summary>The row's item.</summary>
    public object DataItem { get; }

    /// <summary>The item's row in the current view, or -1 when it has none (a filter or a collapsed group hides it).</summary>
    public int RowIndex { get; }

    /// <summary>Whether the details are about to open (<c>true</c>) or close.</summary>
    public bool IsExpanding { get; }
}

/// <summary>Data for <see cref="KumikoRowDetails.ExpandedChanged"/>.</summary>
public sealed class KumikoRowDetailsChangedEventArgs : EventArgs
{
    internal KumikoRowDetailsChangedEventArgs(object dataItem, bool isExpanded)
    {
        DataItem = dataItem;
        IsExpanded = isExpanded;
    }

    /// <summary>The row's item.</summary>
    public object DataItem { get; }

    /// <summary>Whether its details are open now.</summary>
    public bool IsExpanded { get; }
}
