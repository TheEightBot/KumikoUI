namespace KumikoUI.Core.Models;

// What a row edit needs of the source (#351).
public sealed partial class KumikoSource
{
    /// <summary>Raised before other items replace the bound ones, while the current rows are still shown.</summary>
    internal event Action? ItemsReplacing;

    /// <summary>The column's value on <paramref name="item"/>, wherever (or whether) its row is shown.</summary>
    internal static object? ReadItemValue(object item, KumikoColumn column) => ReadColumnValue(item, column);

    /// <summary>Whether <paramref name="item"/> is in the bound collection, shown or not. Scans the collection.</summary>
    internal bool ContainsSourceItem(object item)
    {
        for (int i = 0; i < _sourceItems.Count; i++)
        {
            if (ReferenceEquals(_sourceItems[i], item)) return true;
        }
        return false;
    }

    /// <summary>
    /// Shows <paramref name="item"/>'s values again after something other than a cell write changed them
    /// (<see cref="System.ComponentModel.IEditableObject.CancelEdit"/> on an item that raises no change).
    /// </summary>
    internal void NotifyItemEdited(object item)
    {
        InvalidateCellText(item, null);
        NotifyRedraw();
    }
}
