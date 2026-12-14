namespace KumikoUI.Core.Models;

// The column that shows the hierarchy (#463): which one it is and how far it indents.
public partial class KumikoSource
{
    internal const int DefaultTreeMaxIndentLevel = 10;

    private KumikoColumn? _treeExpanderColumn;
    private float? _treeIndentWidth;
    private int _treeMaxIndentLevel = DefaultTreeMaxIndentLevel;

    /// <summary>The column the app chose to show the chevrons; null (the default) for the first one on screen.</summary>
    internal KumikoColumn? RequestedTreeExpanderColumn
    {
        get => _treeExpanderColumn;
        set
        {
            if (ReferenceEquals(_treeExpanderColumn, value)) return;
            _treeExpanderColumn = value;
            OnTreeIndentChanged();
        }
    }

    /// <summary>
    /// The column that shows the chevrons now: the requested one while it is visible, else the first one on screen that is
    /// not a selection column, so a tree always has them. Null for a flat source.
    /// </summary>
    internal KumikoColumn? TreeExpanderColumn
    {
        get
        {
            if (_tree == null) return null;
            KumikoColumn? middle = null, right = null;
            bool requestedShown = false;
            for (int i = 0; i < _columns.Count; i++)
            {
                var column = _columns[i];
                if (!column.IsVisible) continue;
                if (ReferenceEquals(column, _treeExpanderColumn)) { requestedShown = true; break; }
                if (column.ColumnType == KumikoColumnType.Selection) continue;
                if (column.FreezeMode == ColumnFreezeMode.Left)
                {
                    if (middle is not { FreezeMode: ColumnFreezeMode.Left }) middle = column;
                }
                else if (column.FreezeMode == ColumnFreezeMode.Right) right ??= column;
                else middle ??= column;
            }
            return requestedShown ? _treeExpanderColumn : middle ?? right;
        }
    }

    /// <summary>The indentation of one level; null (the default) for <see cref="KumikoStyle.GroupIndentWidth"/>.</summary>
    internal float? TreeIndentWidth
    {
        get => _treeIndentWidth;
        set
        {
            if (_treeIndentWidth == value) return;
            _treeIndentWidth = value;
            OnTreeIndentChanged();
        }
    }

    /// <summary>The deepest level that is indented further than its parent; rows below it line up with it.</summary>
    internal int TreeMaxIndentLevel
    {
        get => _treeMaxIndentLevel;
        set
        {
            value = Math.Max(0, value);
            if (_treeMaxIndentLevel == value) return;
            _treeMaxIndentLevel = value;
            OnTreeIndentChanged();
        }
    }

    // Wrapped text in the expander column has another width, and so has the widest cell
    private void OnTreeIndentChanged()
    {
        VerifyAccess();
        if (_tree == null) return;
        ContentVersion++;
        InvalidateRowHeights();
    }
}
