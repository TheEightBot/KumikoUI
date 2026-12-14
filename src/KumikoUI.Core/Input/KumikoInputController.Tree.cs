using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Expanding and collapsing the rows of a tree with the pointer (#463).</summary>
public partial class KumikoInputController
{
    /// <summary>
    /// A press and its release on the chevron of one row toggle it, like a group header: an open edit is committed first,
    /// and the rows below slide. The selection does not change.
    /// </summary>
    private bool TryHandleTreeExpanderRelease(KumikoPointerEventArgs e, KumikoHitTestResult hit, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (hit.Region != KumikoHitTester.TreeExpanderRegion) return false;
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
        if (!dataSource.SetTreeNodeExpanded(node.Item, wanted)) return false;
        int anchor = dataSource.IndexOfItem(node.Item);
        if (anchor >= 0 && CanAnimate(style)) _animations.StartGroupToggle(anchor, dataSource.RowCount - rowsBefore);
        Redraw();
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
