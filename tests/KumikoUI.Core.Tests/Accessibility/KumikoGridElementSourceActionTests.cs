using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>What an assistive technology can do (#456): each action has the effect and the events of the tap or key it stands for.</summary>
public class KumikoGridElementSourceActionTests
{
    [Fact]
    public void ActivatingAHeader_Sorts_AndRaisesHeaderTapped()
    {
        var grid = new SemanticGrid(rows: 5);
        var tapped = new List<int>();
        grid.Engine.InputController.HeaderTapped += (_, e) => tapped.Add(e.ColumnIndex);
        Assert.True(grid.Do(grid.Header(0), KumikoSemanticActions.Sort));
        Assert.Equal(KumikoSortDirection.Ascending, grid.Column("Name").SortDirection);
        Assert.True(grid.Do(grid.Header(0), KumikoSemanticActions.Activate));
        Assert.Equal(KumikoSortDirection.Descending, grid.Column("Name").SortDirection);
        Assert.Equal([0, 0], tapped);

        grid.Engine.InputController.AllowSorting = false;
        Assert.False(grid.Do(grid.Header(0), KumikoSemanticActions.Sort));
        Assert.Equal(KumikoSortDirection.Descending, grid.Column("Name").SortDirection);
    }

    [Fact]
    public void ActivatingACell_SelectsItsRow_AndRaisesTheTapEvents()
    {
        var grid = new SemanticGrid(rows: 5);
        var events = new List<string>();
        grid.Engine.InputController.RowTapped += (_, e) => events.Add($"row {e.RowIndex}");
        grid.Engine.InputController.CellTapped += (_, e) => events.Add($"cell {e.RowIndex},{e.ColumnIndex}");
        Assert.True(grid.Do(grid.At(2, 1), KumikoSemanticActions.Activate));
        Assert.Equal(["row 2", "cell 2,1"], events);
        Assert.True(grid.Engine.Selection.IsRowSelected(2));
        Assert.Equal(new CellPosition(2, 1), grid.Engine.Selection.CurrentCell);
    }

    [Fact]
    public void Focus_MovesTheCurrentCell_IntoView_AndNotTheSelection()
    {
        var grid = new SemanticGrid(rows: 100).Listen();
        var target = grid.At(80, 2);
        Assert.True(grid.Do(target, KumikoSemanticActions.Focus));
        var focus = Assert.Single(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus));
        Assert.Equal(KumikoChangeOrigin.AssistiveTechnology, focus.Origin);
        Assert.True(grid.Tree.IdComparer.Equals(target, grid.Tree.Focused));
        Assert.False(grid.Node(target).States.HasFlag(KumikoSemanticStates.Offscreen));
        Assert.Empty(grid.Engine.Selection.SelectedRows);
    }

    [Fact]
    public void SelectAddAndRemove_ChangeTheSelection()
    {
        var grid = new SemanticGrid(rows: 5, g => g.Engine.Selection.Mode = KumikoSelectionMode.Extended);
        Assert.True(grid.Do(grid.At(0, -1), KumikoSemanticActions.Select));
        Assert.True(grid.Do(grid.At(2, -1), KumikoSemanticActions.AddToSelection));
        Assert.Equal([0, 2], grid.Engine.Selection.SelectedRows.Order());
        Assert.True(grid.Do(grid.At(0, -1), KumikoSemanticActions.RemoveFromSelection));
        Assert.True(grid.Do(grid.At(4, -1), KumikoSemanticActions.Select));
        Assert.Equal([4], grid.Engine.Selection.SelectedRows);

        grid.Engine.Selection.Mode = KumikoSelectionMode.None;
        Assert.False(grid.Do(grid.At(1, -1), KumikoSemanticActions.Select));
    }

    [Fact]
    public void Toggle_FlipsABooleanCell_ThroughTheEditPipeline()
    {
        var grid = new SemanticGrid(rows: 2);
        int changed = 0;
        grid.Engine.EditSession.CellValueChanged += (_, _) => changed++;
        Assert.True(grid.Do(grid.At(0, 3), KumikoSemanticActions.Toggle));
        Assert.False(grid.People[0].Active);
        Assert.Equal(1, changed);
        grid.Engine.EditSession.IsReadOnly = true;
        Assert.False(grid.Do(grid.At(0, 3), KumikoSemanticActions.Toggle));
    }

    [Fact]
    public void SetValue_WritesTextAndNumbers()
    {
        var grid = new SemanticGrid(rows: 2);
        Assert.True(grid.Do(grid.At(0, 0), KumikoSemanticActions.SetValue, "Ada"));
        Assert.Equal("Ada", grid.People[0].Name);
        Assert.True(grid.Do(grid.At(0, 1), KumikoSemanticActions.SetValue, "42"));
        Assert.Equal(42, grid.People[0].Age);
        Assert.False(grid.Engine.EditSession.IsEditing);
    }

    private static void WithNumberEditor(SemanticGrid grid)
    {
        grid.Column("Age").ColumnType = KumikoColumnType.Template;
        grid.Column("Age").EditorDescriptor = new NumericUpDownEditorDescriptor();
    }

    [Fact]
    public void SetValue_RefusedByTheEditor_ChangesNothing_AndClosesIt()
    {
        var grid = new SemanticGrid(rows: 1, WithNumberEditor);
        Assert.False(grid.Do(grid.At(0, 1), KumikoSemanticActions.SetValue, "many"));
        Assert.Equal(20, grid.People[0].Age);
        Assert.False(grid.Engine.EditSession.IsEditing);
    }

    [Fact]
    public void SetValue_RefusedByValidation_LeavesTheCellInvalid()
    {
        var grid = new SemanticGrid(rows: 1);
        grid.Engine.EditSession.CellValidator = (_, _, value) =>
            (value as string)?.Length > 0 ? CellValidationResult.Valid : CellValidationResult.Error("A name is needed");
        Assert.False(grid.Do(grid.At(0, 0), KumikoSemanticActions.SetValue, ""));
        var cell = grid.Node(grid.At(0, 0));
        Assert.True(cell.States.HasFlag(KumikoSemanticStates.Invalid | KumikoSemanticStates.Editing));
        Assert.Equal("A name is needed", cell.Description);
        Assert.Equal("P00", grid.People[0].Name);
        Assert.True(grid.Do(cell.Id, KumikoSemanticActions.CancelEdit));
        Assert.False(grid.Node(cell.Id).States.HasFlag(KumikoSemanticStates.Invalid));
    }

    [Fact]
    public void AnOpenEditor_IsTheCellsChild_AndHasTheFocus()
    {
        var grid = new SemanticGrid(rows: 2).Listen();
        Assert.True(grid.Do(grid.At(0, 0), KumikoSemanticActions.BeginEdit));
        var published = grid.Frame();
        var editor = grid.Node(Assert.Single(grid.Children(grid.At(0, 0))));
        Assert.Equal((KumikoSemanticRole.TextBox, "Name", "P00"), (editor.Role, editor.Name, editor.Value));
        Assert.True(grid.Tree.IdComparer.Equals(editor.Id, grid.Tree.Focused));
        Assert.True(grid.Tree.IdComparer.Equals(grid.Header(0), editor.LabeledBy));
        Assert.Contains(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus) && grid.Tree.IdComparer.Equals(c.Node, editor.Id));
        Assert.True(grid.Tree.IdComparer.Equals(editor.Id,
            grid.Tree.HitTest(editor.Bounds.X + editor.Bounds.Width / 2, editor.Bounds.Y + editor.Bounds.Height / 2)));

        Assert.True(grid.Do(editor.Id, KumikoSemanticActions.SetValue, "Bo"));
        Assert.Equal("Bo", grid.People[0].Name);
        published = grid.Frame();
        Assert.False(grid.Tree.TryGetNode(editor.Id, out _));
        Assert.Contains(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus));
    }

    [Fact]
    public void ANumberEditor_HasARange_AndSteps()
    {
        var grid = new SemanticGrid(rows: 1, WithNumberEditor);
        grid.Do(grid.At(0, 1), KumikoSemanticActions.BeginEdit);
        var editor = grid.Node(grid.Tree.Focused);
        Assert.Equal((KumikoSemanticRole.SpinButton, 20d), (editor.Role, editor.Range.Value));
        Assert.True(grid.Do(editor.Id, KumikoSemanticActions.Increment));
        Assert.Equal(21, grid.Node(editor.Id).Range.Value);
        Assert.True(grid.Do(editor.Id, KumikoSemanticActions.CommitEdit));
        Assert.Equal(21, grid.People[0].Age);
    }

    [Fact]
    public void ExpandAndCollapse_ToggleAGroup_OnlyWhenItDiffers()
    {
        var grid = new SemanticGrid(rows: 4, g => g.Source.AddGroupDescription(new GroupDescription("City")));
        var group = grid.At(0, -1);
        Assert.False(grid.Do(group, KumikoSemanticActions.Expand));
        Assert.True(grid.Do(group, KumikoSemanticActions.Collapse));
        Assert.Equal(4, grid.Source.RowCount);
        Assert.True(grid.Do(group, KumikoSemanticActions.Activate));
        Assert.Equal(6, grid.Source.RowCount);
    }

    [Fact]
    public void Chips_ReverseAndRemoveTheGrouping()
    {
        var grid = new SemanticGrid(rows: 4, g => g.Source.AddGroupDescription(new GroupDescription("City")));
        var chip = Assert.Single(grid.Children(grid.Children(grid.Tree.Root)[0]));
        Assert.True(grid.Node(chip).Bounds.Width > 0);
        Assert.True(grid.Do(chip, KumikoSemanticActions.Activate));
        Assert.Equal(KumikoSortDirection.Descending, grid.Node(chip).SortDirection);
        Assert.True(grid.Do(chip, KumikoSemanticActions.Remove));
        Assert.False(grid.Source.IsGroupingActive);
        Assert.False(grid.Tree.TryGetNode(chip, out _));
    }

    [Fact]
    public void Columns_MoveAndResize_ByOneStep()
    {
        var grid = new SemanticGrid(rows: 1);
        var header = grid.Header(0);
        Assert.False(grid.Node(header).Actions.HasFlag(KumikoSemanticActions.MoveBackward));
        Assert.True(grid.Do(header, KumikoSemanticActions.MoveForward));
        Assert.Equal(1, grid.Node(header).ColumnIndex);
        Assert.True(grid.Do(header, KumikoSemanticActions.MoveBackward));
        Assert.Equal(0, grid.Node(header).ColumnIndex);

        int resized = 0;
        grid.Engine.InputController.ColumnResized += (_, _) => resized++;
        Assert.True(grid.Do(header, KumikoSemanticActions.Grow));
        Assert.Equal(116, grid.Column("Name").Width);
        Assert.True(grid.Do(header, KumikoSemanticActions.Shrink));
        Assert.Equal((100f, 2), (grid.Column("Name").Width, resized));
    }

    [Fact]
    public void AColumnMove_IsLeftToTheHost_WhenItListens()
    {
        var grid = new SemanticGrid(rows: 1);
        KumikoColumnReorderedEventArgs? raised = null;
        grid.Engine.InputController.ColumnReordered += (_, e) =>
        {
            raised = e;
            grid.Source.ReorderColumn(e.OldIndex, e.NewIndex);
        };
        Assert.True(grid.Do(grid.Header(1), KumikoSemanticActions.MoveForward));
        Assert.Equal((1, 2), (raised!.OldIndex, raised.NewIndex));
        Assert.Equal("Age", grid.Node(grid.Header(2)).Name);
    }

    [Fact]
    public void Columns_DoNotLeaveTheirPane()
    {
        var grid = new SemanticGrid(rows: 1, g => g.Column("Name").FreezeMode = ColumnFreezeMode.Left);
        Assert.False(grid.Node(grid.Header(0)).Actions.HasFlag(KumikoSemanticActions.MoveForward));
        Assert.False(grid.Node(grid.Header(1)).Actions.HasFlag(KumikoSemanticActions.MoveBackward));
    }

    [Fact]
    public void Rows_Move_OnlyWhereTheyCanBeDragged()
    {
        var grid = new SemanticGrid(rows: 3);
        var row = grid.At(0, -1);
        Assert.False(grid.Node(row).Actions.HasFlag(KumikoSemanticActions.MoveForward));
        grid.Engine.Style.AllowRowDragDrop = true;
        Assert.True(grid.Do(row, KumikoSemanticActions.MoveForward));
        Assert.Equal(2, grid.Node(row).RowIndex);
        Assert.False(grid.Node(grid.At(2, -1)).Actions.HasFlag(KumikoSemanticActions.MoveForward));
    }

    [Fact]
    public void ScrollActions_MoveOnePage_AndEndAtTheEnds()
    {
        var grid = new SemanticGrid(rows: 12);
        var root = grid.Tree.Root;
        Assert.False(grid.Do(root, KumikoSemanticActions.ScrollBackward));
        Assert.True(grid.Do(root, KumikoSemanticActions.ScrollForward));
        Assert.Equal(grid.Engine.Scroll.MaxOffsetY, grid.Engine.Scroll.OffsetY);
        Assert.False(grid.Do(root, KumikoSemanticActions.ScrollForward));
        Assert.True(grid.Do(root, KumikoSemanticActions.ScrollBackward));
    }

    // ── Popups ────────────────────────────────────────────────────

    private static KumikoSemanticId Popup(SemanticGrid grid) =>
        Assert.Single(grid.Children(grid.Tree.Root), id => id.Key is DrawnComponent);

    [Fact]
    public void TheFilterPopup_IsADialog_WhoseItemsCanBeUsed()
    {
        var grid = new SemanticGrid(rows: 6).Listen();
        Assert.True(grid.Do(grid.Header(2), KumikoSemanticActions.OpenFilter));
        var published = grid.Frame();
        Assert.Contains(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Structure));
        var popup = Popup(grid);
        var node = grid.Node(popup);
        Assert.Equal(KumikoSemanticRole.Dialog, node.Role);
        Assert.True(node.States.HasFlag(KumikoSemanticStates.Modal));
        Assert.False(string.IsNullOrEmpty(node.Name));

        var items = grid.Children(popup).Select(id => grid.Node(id)).ToList();
        var rome = Assert.Single(items, i => i.Name == "Rome");
        Assert.True(rome.States.HasFlag(KumikoSemanticStates.Checked));
        Assert.All(items, i => Assert.False(string.IsNullOrEmpty(i.Name ?? i.Value)));
        Assert.True(grid.Do(rome.Id, KumikoSemanticActions.Toggle) || grid.Do(rome.Id, KumikoSemanticActions.Activate));
        Assert.True(grid.Node(rome.Id).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.Contains(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.State) && grid.Tree.IdComparer.Equals(c.Node, popup));

        var ok = items.Single(i => i.Name == grid.Source.Strings.FilterOk);
        Assert.True(grid.Do(ok.Id, KumikoSemanticActions.Activate));
        Assert.Equal(3, grid.Source.RowCount);
        Assert.True(grid.Node(grid.Header(2)).States.HasFlag(KumikoSemanticStates.Filtered));
        Assert.False(grid.Tree.TryGetNode(popup, out _));
    }

    [Fact]
    public void ThePopupsItems_AreFoundWhereTheyAreDrawn()
    {
        var grid = new SemanticGrid(rows: 6, width: 600, height: 700);
        grid.Do(grid.Header(2), KumikoSemanticActions.OpenFilter);
        grid.Draw();
        foreach (var id in grid.Children(Popup(grid)))
        {
            var node = grid.Node(id);
            if (node.States.HasFlag(KumikoSemanticStates.Offscreen)) continue;
            var hit = grid.Tree.HitTest(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
            Assert.True(grid.Tree.IdComparer.Equals(id, hit), $"{node.Name}: {hit}");
        }
    }

    [Fact]
    public void TheColumnMenu_OpensWithItsItems_AndCancelClosesIt()
    {
        var grid = new SemanticGrid(rows: 3);
        Assert.False(grid.Node(grid.Header(0)).Actions.HasFlag(KumikoSemanticActions.ShowMenu));
        grid.Engine.InputController.IsColumnMenuEnabled = true;
        Assert.True(grid.Do(grid.Header(0), KumikoSemanticActions.ShowMenu));
        grid.Draw();
        var menu = Popup(grid);
        Assert.Equal(KumikoSemanticRole.Menu, menu.Role);
        Assert.Contains("Name", grid.Node(menu).Name);
        Assert.All(grid.Children(menu), id => Assert.Equal(KumikoSemanticRole.MenuItem, id.Role));
        Assert.NotEmpty(grid.Children(menu));
        Assert.True(grid.Do(menu, KumikoSemanticActions.CancelEdit));
        Assert.False(grid.Tree.TryGetNode(menu, out _));
    }

    [Fact]
    public void SelectionColumn_HasCheckBoxes_AndCheckAll()
    {
        var grid = new SemanticGrid(rows: 4, g =>
        {
            g.Engine.Selection.Mode = KumikoSelectionMode.Multiple;
            g.AddColumn(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        });
        int column = grid.Source.GetDisplayIndex(grid.Column("check"));
        var box = grid.At(1, column);
        Assert.True(grid.Node(box).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.True(grid.Do(box, KumikoSemanticActions.Toggle));
        Assert.True(grid.Node(box).States.HasFlag(KumikoSemanticStates.Checked));
        var all = grid.Header(column);
        Assert.Equal(grid.Source.Strings.SelectAllRows, grid.Node(all).Name);
        Assert.True(grid.Node(all).States.HasFlag(KumikoSemanticStates.Indeterminate));
        Assert.True(grid.Do(all, KumikoSemanticActions.Toggle));
        Assert.Equal(4, grid.Engine.Selection.SelectedRows.Count);
    }

    [Fact]
    public void AnOpenDropDown_ListsItsItems_AndOneCanBePicked()
    {
        var grid = new SemanticGrid(rows: 2, g =>
        {
            g.Column("City").ColumnType = KumikoColumnType.ComboBox;
            g.Column("City").EditorItems = new[] { "Oslo", "Rome", "Paris" };
        }).Listen();
        Assert.True(grid.Do(grid.At(0, 2), KumikoSemanticActions.BeginEdit));
        grid.Frame();
        var editor = grid.Children(grid.At(0, 2)).Single();
        Assert.Equal((KumikoSemanticRole.ComboBox, "Oslo"), (editor.Role, grid.Node(editor).Value));
        if (grid.Node(editor).Actions.HasFlag(KumikoSemanticActions.Expand)) Assert.True(grid.Do(editor, KumikoSemanticActions.Expand));
        grid.Draw();
        Assert.True(grid.Node(editor).States.HasFlag(KumikoSemanticStates.Expanded));

        var items = grid.Children(editor).Select(id => grid.Node(id)).ToList();
        Assert.Equal(["Oslo", "Rome", "Paris"], items.Select(i => i.Name!));
        Assert.Equal((3, 3), (items[2].PositionInSet, items[2].SetSize));
        Assert.True(grid.Tree.IdComparer.Equals(editor, items[0].Parent));
        Assert.True(items[0].States.HasFlag(KumikoSemanticStates.Selected));
        Assert.True(grid.Do(items[1].Id, KumikoSemanticActions.Activate));
        if (grid.Engine.EditSession.IsEditing) Assert.True(grid.Do(grid.At(0, 2), KumikoSemanticActions.CommitEdit));
        Assert.Equal("Rome", grid.People[0].City);
    }

    [Fact]
    public void TheSearchPanel_AndTheColumnChooser_AreNotModal_AndCanBeUsed()
    {
        var grid = new SemanticGrid(rows: 6, width: 600, height: 600);
        var input = grid.Engine.InputController;
        input.SearchDebounceMs = 0; // no UI thread here for a typing delay to come back to
        input.ShowSearchPanel(grid.Engine.Scroll, grid.Engine.Selection, grid.Engine.Style, grid.Source);
        grid.Draw();
        var search = Popup(grid);
        Assert.False(grid.Node(search).States.HasFlag(KumikoSemanticStates.Modal));
        var box = grid.Children(search).Single(id => id.Role == KumikoSemanticRole.TextBox);
        Assert.True(grid.Do(box, KumikoSemanticActions.SetValue, "P03"));
        Assert.Equal("P03", grid.Node(box).Value);
        Assert.True(grid.Do(search, KumikoSemanticActions.CancelEdit));

        input.ShowColumnChooser(grid.Engine.Scroll, grid.Engine.Selection, grid.Engine.Style, grid.Source);
        grid.Draw();
        var chooser = Popup(grid);
        var age = grid.Children(chooser).Select(id => grid.Node(id)).Single(n => n.Name == "Age");
        Assert.True(age.States.HasFlag(KumikoSemanticStates.Checked));
        Assert.True(grid.Do(age.Id, KumikoSemanticActions.Toggle));
        Assert.False(grid.Column("Age").IsVisible);
    }

    [Fact]
    public void ThePopupFocus_IsTheHighlightedItem()
    {
        var grid = new SemanticGrid(rows: 3, g => g.Engine.InputController.IsColumnMenuEnabled = true).Listen();
        grid.Do(grid.Header(0), KumikoSemanticActions.ShowMenu);
        grid.Frame();
        grid.Engine.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Down });
        var focus = Assert.Single(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus));
        Assert.Equal((KumikoSemanticRole.MenuItem, KumikoChangeOrigin.Keyboard), (focus.Node.Role, focus.Origin));
        grid.Engine.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Escape });
        grid.Frame();
        Assert.DoesNotContain(grid.Children(grid.Tree.Root), id => id.Key is DrawnComponent);
    }
}
