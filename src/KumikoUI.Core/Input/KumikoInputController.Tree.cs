using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Expanding and collapsing the rows of a tree with the pointer (#463) and the keyboard (#465).</summary>
public partial class KumikoInputController
{
    /// <summary>
    /// A press and its release on the chevron of one row toggle it, like a group header: an open edit is committed first,
    /// and the rows below slide. The selection does not change.
    /// </summary>
    private bool TryHandleTreeExpanderRelease(KumikoPointerEventArgs e, KumikoHitTestResult hit, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (hit.Region != HitRegion.TreeExpander) return false;
        if (_pressRegion == hit.Region && _pressRowIndex == hit.RowIndex && _pressColumnIndex == hit.ColumnIndex)
            SetTreeRowExpanded(hit.RowIndex, null, selection, style, dataSource);
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Expand or collapse the node of a row (null toggles it) after committing an open edit. Returns whether it changed:
    /// false when the edit was refused or a handler canceled.
    /// </summary>
    private bool SetTreeRowExpanded(int row, bool? expanded, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (dataSource.GetTreeNode(row) is not { HasChildren: true } node) return false;
        bool wanted = expanded ?? !node.IsExpanded;
        if (wanted == node.IsExpanded || !CommitEditBeforeViewChange(dataSource, selection)) return false;

        // The commit can have moved the row (a sort by the edited value)
        int rowsBefore = dataSource.RowCount;
        if (!dataSource.SetTreeNodeExpanded(node.DataItem, wanted)) return false;
        int anchor = dataSource.IndexOfItem(node.DataItem);
        if (anchor >= 0 && CanAnimate(style)) _animations.StartGroupToggle(anchor, dataSource.RowCount - rowsBefore);
        Redraw();
        return true;
    }

    /// <summary>
    /// The two keys of the treegrid pattern that mean something else in a flat grid. In the expander column, Right expands
    /// a collapsed row and Left collapses an expanded one; then they move between cells as everywhere. Left in the first
    /// cell of a row, where a flat grid stays put, goes to the parent row. With a modifier they keep their meaning.
    /// </summary>
    private bool TryHandleTreeKey(KumikoKeyCommand command, KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (command is not (KumikoKeyCommand.MoveLeft or KumikoKeyCommand.MoveRight)) return false;
        if (e.Key is KumikoKey.Left or KumikoKey.Right && e.Modifiers != InputModifiers.None) return false;
        var cell = selection.CurrentCell;
        if (!cell.IsValid || dataSource.GetTreeNode(cell.Row) is not { } node) return false;

        bool expand = command == KumikoKeyCommand.MoveRight;
        if (node.HasChildren && node.IsExpanded != expand && cell.Column < dataSource.Columns.Count &&
            ReferenceEquals(dataSource.Columns[cell.Column], dataSource.TreeExpanderColumn))
        {
            // Handled also when a handler canceled: the key meant the row, not the next cell
            SetTreeRowExpanded(cell.Row, expand, selection, style, dataSource);
            EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
            e.Handled = true;
            return true;
        }

        if (expand || dataSource.ToDisplayIndex(cell.Column) != 0 || node.Parent is not { RowIndex: >= 0 } parent) return false;
        selection.NavigateToRow(parent.RowIndex, dataSource.RowCount);
        EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        Redraw();
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Expand or collapse the node of an item for the host. Collapsing can take the edited row away, so it commits an open
    /// edit first, as the chevron does. Returns whether the node has the state asked for.
    /// </summary>
    internal bool SetTreeItemExpanded(object item, bool expanded, KumikoSource dataSource, KumikoSelectionModel selection)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (dataSource.FindTreeNode(item) is not { } node) return false;
        if (node.IsExpanded == expanded) return true;
        return (expanded || CommitEditBeforeViewChange(dataSource, selection)) && dataSource.SetTreeNodeExpanded(item, expanded);
    }

    /// <summary>Collapse every node after committing an open edit; false when the edit was refused.</summary>
    internal bool CollapseAllTreeNodes(KumikoSource dataSource, KumikoSelectionModel selection)
    {
        if (!CommitEditBeforeViewChange(dataSource, selection)) return false;
        dataSource.SetAllTreeNodesExpanded(false);
        return true;
    }
}
