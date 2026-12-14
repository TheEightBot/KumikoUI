using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;
using static KumikoUI.Core.Tests.Tree.TreeInput;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>
/// The keyboard contract of the tree grid (#465), one test per row of the table in the README, plus the keys that stay what
/// they are in a flat grid. Rows: a(a1(a11 a12) a2) b(b1) c.
/// </summary>
public class TreeKeyboardTests
{
    private static string Current(InputGrid grid) =>
        $"{grid.Source.GetItem(grid.Selection.CurrentCell.Row)}/{grid.Selection.CurrentCell.Column}";

    private static string Press(InputGrid grid, KumikoKey key, InputModifiers modifiers = InputModifiers.None)
    {
        Assert.True(grid.Key(key, modifiers).Handled);
        return Current(grid);
    }

    [Fact]
    public void Right_ExpandsACollapsedRow_ThenMovesToTheNextCell()
    {
        var grid = Create(expanded: false);
        grid.Select(0, 0);
        Assert.Equal("a/0", Press(grid, KumikoKey.Right));
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b- 0:c", grid.Rows());
        Assert.Equal("a/1", Press(grid, KumikoKey.Right));
        Assert.Equal("a/1", Press(grid, KumikoKey.Right));
    }

    [Fact]
    public void Right_OnALeaf_Moves()
    {
        var grid = Create();
        grid.Select(7, 0);
        Assert.Equal("c/1", Press(grid, KumikoKey.Right));
    }

    [Fact]
    public void Left_CollapsesAnExpandedRow_ThenMovesToTheParent()
    {
        var grid = Create();
        grid.Select(2, 0); // a11, a leaf
        Assert.Equal("a1/0", Press(grid, KumikoKey.Left));
        Assert.Equal("a1", Assert.Single(grid.Selection.SelectedItems).ToString()); // as Up selects
        Assert.Equal("a1/0", Press(grid, KumikoKey.Left));
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b+ 1:b1 0:c", grid.Rows());
        Assert.Equal("a/0", Press(grid, KumikoKey.Left));
        Assert.Equal("a/0", Press(grid, KumikoKey.Left));
        Assert.Equal("a/0", Press(grid, KumikoKey.Left)); // a root has no parent
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", grid.Rows());
    }

    [Fact]
    public void OtherColumns_MoveBetweenCells_AndTheFirstCellStillLeadsToTheParent()
    {
        var grid = Create();
        grid.Select(1, 1);
        Assert.Equal("a1/0", Press(grid, KumikoKey.Left)); // moved, not collapsed
        Assert.Equal(8, grid.Source.RowCount);

        // The expander column is the last one: the columns before it stay reachable
        grid.Source.RequestedTreeExpanderColumn = grid.Source.Columns[1];
        grid.Select(1, 1);
        Assert.Equal("a1/1", Press(grid, KumikoKey.Left));
        Assert.False(grid.Source.GetTreeNode(1)!.IsExpanded);
        Assert.Equal("a1/0", Press(grid, KumikoKey.Left));
        Assert.Equal("a/0", Press(grid, KumikoKey.Left));
        Assert.Equal("a/1", Press(grid, KumikoKey.Right));
    }

    [Fact]
    public void Modifiers_KeepTheMeaningOfTheFlatGrid()
    {
        var grid = Create();
        grid.Select(0, 0);
        grid.Key(KumikoKey.Left, InputModifiers.Shift);
        grid.Key(KumikoKey.Left, InputModifiers.Alt);
        Assert.Equal(8, grid.Source.RowCount);
    }

    [Fact]
    public void ACanceledExpansion_KeepsTheCellWhereItIs()
    {
        var grid = Create(expanded: false);
        grid.Source.TreeNodeExpanding += (_, e) => e.Cancel = true;
        grid.Select(0, 0);
        Assert.Equal("a/0", Press(grid, KumikoKey.Right));
        Assert.Equal(3, grid.Source.RowCount);
    }

    [Fact]
    public void HomeAndEnd_WithCtrl_UpDown_AndPages()
    {
        var grid = Create();
        grid.Select(2, 0);
        Assert.Equal("a11/1", Press(grid, KumikoKey.End));
        Assert.Equal("a11/0", Press(grid, KumikoKey.Home));
        Assert.Equal("c/1", Press(grid, KumikoKey.End, InputModifiers.Control));
        Assert.Equal("a/0", Press(grid, KumikoKey.Home, InputModifiers.Control));
        Assert.Equal("a1/0", Press(grid, KumikoKey.Down));
        Assert.Equal("a/0", Press(grid, KumikoKey.Up));
        Assert.Equal("c/0", Press(grid, KumikoKey.PageDown));
        Assert.Equal("a/0", Press(grid, KumikoKey.PageUp));
    }

    [Fact]
    public void SpaceEnterF2Tab_ActOnTheCell()
    {
        var grid = Create();
        grid.Select(0, 0);
        Press(grid, KumikoKey.Space);
        Assert.Single(grid.Selection.SelectedItems);
        Press(grid, KumikoKey.F2);
        Assert.True(grid.Edit.IsEditing);
        grid.Key(KumikoKey.Escape);
        Press(grid, KumikoKey.Enter);
        Assert.True(grid.Edit.IsEditing);
        grid.Key(KumikoKey.Escape);
        Assert.Equal("a/1", Press(grid, KumikoKey.Tab));
        Assert.Equal(8, grid.Source.RowCount);
    }

    [Fact]
    public void AnArrowTheEditorLeaves_CommitsBeforeItCollapses()
    {
        var grid = Create();
        grid.Select(2, 0);
        grid.Key(KumikoKey.F2);
        Press(grid, KumikoKey.Down); // commits and moves
        Assert.False(grid.Edit.IsEditing);
        Assert.Equal("a12/0", Current(grid));
    }

    [Fact]
    public void TheParentRow_IsScrolledIntoView()
    {
        var root = new Node("root", Enumerable.Range(0, 100).Select(i => new Node($"n{i}")).ToArray());
        var grid = Create(new[] { root });
        grid.Select(60, 0);
        grid.Scroll.OffsetY = 60 * 36;
        Assert.Equal("root/0", Press(grid, KumikoKey.Left));
        Assert.Equal(0, grid.Scroll.OffsetY);
    }
}
