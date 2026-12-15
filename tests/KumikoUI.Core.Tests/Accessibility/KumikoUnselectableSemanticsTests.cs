using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Tree;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>Rows that <see cref="KumikoSelectionModel.CanSelectItem"/> rejects are not offered to assistive technology as selectable (#357).</summary>
public class KumikoUnselectableSemanticsTests
{
    private const KumikoSemanticActions SelectActions =
        KumikoSemanticActions.Select | KumikoSemanticActions.AddToSelection | KumikoSemanticActions.RemoveFromSelection;

    private const KumikoSemanticStates SelectStates = KumikoSemanticStates.Selectable | KumikoSemanticStates.Selected;

    /// <summary>Rejects every row with an odd index.</summary>
    private static bool IsEven(object item) => ((SemanticGrid.Person)item).City == "Oslo";

    private static SemanticGrid Grid(KumikoSelectionMode mode = KumikoSelectionMode.Extended, KumikoSelectionUnit unit = KumikoSelectionUnit.Row,
        int rows = 6, Func<object, bool>? rule = null) => new(rows, g =>
    {
        g.AddColumn(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        g.Engine.Selection.Mode = mode;
        g.Engine.Selection.Unit = unit;
        g.Engine.Selection.CanSelectItem = rule ?? IsEven;
    });

    [Theory]
    [InlineData(KumikoSelectionMode.Single, KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionMode.Multiple, KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionMode.Extended, KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionMode.Extended, KumikoSelectionUnit.Cell)]
    [InlineData(KumikoSelectionMode.Extended, KumikoSelectionUnit.RowOrCell)]
    public void ARejectedRow_AndItsCells_AreNotSelectable(KumikoSelectionMode mode, KumikoSelectionUnit unit)
    {
        var g = Grid(mode, unit);

        var accepted = g.Node(g.At(0, -1));
        Assert.True(accepted.States.HasFlag(KumikoSemanticStates.Selectable));
        Assert.True(accepted.Actions.HasFlag(KumikoSemanticActions.Select));

        var row = g.Node(g.At(1, -1));
        Assert.Equal(KumikoSemanticStates.None, row.States & SelectStates);
        Assert.Equal(KumikoSemanticActions.None, row.Actions & SelectActions);
        Assert.True(row.Actions.HasFlag(KumikoSemanticActions.Focus)); // the current cell can still go there
        for (int column = 0; column < 5; column++)
        {
            var cell = g.Node(g.At(1, column));
            Assert.Equal(KumikoSemanticStates.None, cell.States & SelectStates);
            Assert.Equal(KumikoSemanticActions.None, cell.Actions & SelectActions);
        }
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionUnit.Cell)]
    public void SelectingARejectedRow_IsRefused_AndLeavesTheSelection(KumikoSelectionUnit unit)
    {
        var g = Grid(unit: unit);
        Assert.True(g.Do(g.At(0, -1), KumikoSemanticActions.Select));

        foreach (var action in new[] { KumikoSemanticActions.Select, KumikoSemanticActions.AddToSelection, KumikoSemanticActions.RemoveFromSelection })
            Assert.False(g.Do(g.At(1, -1), action));

        Assert.Equal([0], g.Engine.Selection.SelectedRows);
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionUnit.Cell)]
    public void TheBoxOfARejectedRow_IsDisabled_AsItIsDrawn(KumikoSelectionUnit unit)
    {
        var g = Grid(unit: unit);
        const KumikoSemanticActions Press = KumikoSemanticActions.Toggle | KumikoSemanticActions.Activate;

        var accepted = g.Node(g.At(0, 4));
        Assert.Equal(Press, accepted.Actions & Press);
        Assert.False(accepted.States.HasFlag(KumikoSemanticStates.Disabled));

        var box = g.Node(g.At(1, 4));
        Assert.True(box.States.HasFlag(KumikoSemanticStates.Disabled));
        Assert.True(box.States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.Equal(KumikoSemanticActions.None, box.Actions & Press);
        Assert.False(g.Do(g.At(1, 4), KumikoSemanticActions.Toggle));
        Assert.Empty(g.Engine.Selection.SelectedRows);

        Assert.False(g.Node(g.At(1, 0)).States.HasFlag(KumikoSemanticStates.Disabled)); // its other cells can be read and edited
    }

    [Fact]
    public void SelectAll_IsCheckedWhenEverySelectableRowIs()
    {
        var g = Grid();
        var all = g.Header(4);
        Assert.True(g.Node(all).States.HasFlag(KumikoSemanticStates.Unchecked));

        Assert.True(g.Do(g.At(0, 4), KumikoSemanticActions.Toggle));
        g.Frame();
        Assert.True(g.Node(all).States.HasFlag(KumikoSemanticStates.Indeterminate));

        Assert.True(g.Do(all, KumikoSemanticActions.Toggle));
        g.Frame();
        Assert.Equal([0, 2, 4], g.Engine.Selection.SelectedRows.Order());
        Assert.True(g.Node(all).States.HasFlag(KumikoSemanticStates.Checked));
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionUnit.Cell)]
    public void AChangedRule_IsPublished_AndReadAnew(KumikoSelectionUnit unit)
    {
        var g = Grid(unit: unit).Listen();
        Assert.Empty(g.Frame());

        g.Engine.Selection.CanSelectItem = null;

        Assert.Contains(g.Frame(), c => c.Node == g.Tree.Root && c.Kind.HasFlag(KumikoSemanticsChangeKind.State));
        Assert.True(g.Node(g.At(1, -1)).States.HasFlag(KumikoSemanticStates.Selectable));
        Assert.True(g.Node(g.At(1, 4)).Actions.HasFlag(KumikoSemanticActions.Toggle));
        Assert.Empty(g.Frame()); // once

        g.Engine.Selection.CanSelectItem = IsEven;

        Assert.Contains(g.Frame(), c => c.Node == g.Tree.Root && c.Kind.HasFlag(KumikoSemanticsChangeKind.State));
        Assert.False(g.Node(g.At(1, -1)).States.HasFlag(KumikoSemanticStates.Selectable));
    }

    [Fact]
    public void AChangedResult_IsPublished_WhenTheSelectionIsRefreshed()
    {
        bool locked = false;
        var g = Grid(rule: item => !locked || IsEven(item)).Listen();
        Assert.True(g.Do(g.At(1, -1), KumikoSemanticActions.Select));
        g.Frame();

        // Until the refresh the row stays selected and can only be taken out, as with its box
        locked = true;
        var stale = g.Node(g.At(1, -1));
        Assert.True(stale.States.HasFlag(SelectStates));
        Assert.Equal(KumikoSemanticActions.RemoveFromSelection, stale.Actions & SelectActions);
        Assert.False(g.Node(g.At(1, 4)).States.HasFlag(KumikoSemanticStates.Disabled));
        Assert.Equal(KumikoSemanticStates.None, g.Node(g.At(3, -1)).States & SelectStates);

        g.Engine.Selection.RefreshSelectability();

        Assert.Contains(g.Frame(), c => c.Node == g.Tree.Root && c.Kind.HasFlag(KumikoSemanticsChangeKind.State));
        Assert.Equal(KumikoSemanticStates.None, g.Node(g.At(1, -1)).States & SelectStates);

        locked = false;
        g.Engine.Selection.RefreshSelectability(); // nothing is dropped, so the selection raises no event
        Assert.Contains(g.Frame(), c => c.Node == g.Tree.Root && c.Kind.HasFlag(KumikoSemanticsChangeKind.State));
        Assert.True(g.Node(g.At(1, -1)).States.HasFlag(KumikoSemanticStates.Selectable));
    }

    [Fact]
    public void TheRows_OfATree_FollowTheRule()
    {
        var g = new SemanticGrid(configure: g =>
        {
            g.Source.SetColumns([new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 200 }]);
            g.Source.TreeExpandedByDefault = true;
            g.Source.HierarchyBinding = KumikoHierarchyBinding.FromChildrenProperty("Children");
            g.Source.SetItems(TreeTestSource.Roots());
            g.Engine.Selection.CanSelectItem = item => g.Source.GetItem(1) != item;
        });

        Assert.Equal(KumikoSemanticRole.TreeGrid, g.Node(g.Tree.Root).Role);
        Assert.True(g.Node(g.At(0, -1)).Actions.HasFlag(KumikoSemanticActions.Select));
        var row = g.Node(g.At(1, -1));
        Assert.Equal(KumikoSemanticStates.None, row.States & SelectStates);
        Assert.Equal(KumikoSemanticActions.None, row.Actions & SelectActions);
        Assert.True(row.Actions.HasFlag(KumikoSemanticActions.Collapse));
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionUnit.Cell)]
    public void TheRule_IsAskedOnlyForTheRealizedRows(KumikoSelectionUnit unit)
    {
        var asked = new HashSet<object>();
        var g = Grid(unit: unit, rows: 5000, rule: item => { asked.Add(item); return IsEven(item); });
        g.Engine.Selection.Select(g.People[0]);
        g.Listen();
        asked.Clear();

        int rows = g.Realized().Select(id => g.Node(id)).Count(node => node.Role == KumikoSemanticRole.Row);
        Assert.InRange(asked.Count, 1, rows);

        // The check-all state of a view that no frame has counted yet, with some rows selected
        if (unit == KumikoSelectionUnit.Row)
        {
            g.Source.SetSort(g.Column("Age"), KumikoSortDirection.Descending);
            asked.Clear();
            Assert.True(g.Node(g.Header(4)).States.HasFlag(KumikoSemanticStates.Indeterminate));
            Assert.Empty(asked);
        }
    }

    [Fact]
    public void ARuleThatThrows_Throws_AsInTheSelection_AndLeavesTheTreeUsable()
    {
        bool broken = false;
        var g = new SemanticGrid(4, g => g.Engine.Selection.CanSelectItem = item => broken ? throw new FormatException() : IsEven(item)).Listen();
        broken = true;

        Assert.Throws<FormatException>(() => g.Engine.Selection.Select(g.People[0]));
        Assert.Throws<FormatException>(() => g.Tree.TryGetNode(g.At(0, -1), out _));
        Assert.Throws<FormatException>(() => g.Do(g.At(0, -1), KumikoSemanticActions.Select));
        Assert.Equal("P00", g.Node(g.At(0, 0)).Value); // a cell does not ask
        g.Frame();

        broken = false;
        Assert.True(g.Do(g.At(0, -1), KumikoSemanticActions.Select));
        Assert.Equal([0], g.Engine.Selection.SelectedRows);
    }
}
