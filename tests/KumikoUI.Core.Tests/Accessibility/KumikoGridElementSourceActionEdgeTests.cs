using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>
/// The edges of what an assistive technology can do (#456): every action of a disabled grid, of a row or a column that
/// is not there, or that has nothing to act on is refused and changes nothing; each kind of editor takes a value set as
/// text and steps; and the rows, the headers, the filter row and the new-item row answer the actions they list.
/// </summary>
public class KumikoGridElementSourceActionEdgeTests
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public string City { get; set; } = "";
        public string Level { get; set; } = "";
        public DateTime? When { get; set; }
        public TimeSpan At { get; set; }
        public int Count { get; set; }
        public DateTime Due { get; set; }
    }

    private static readonly string[] Cities = ["Oslo", "Rome", "Paris"];
    private static readonly string[] Levels = ["Low", "Mid", "High"];

    // Columns: 0 Name (text), 1 City (combo box), 2 Level (scroll picker), 3 When (date), 4 At (time), 5 Count (number),
    // 6 Due (a date that cannot be null)
    private static SemanticGrid Editors(Action<SemanticGrid>? configure = null) => new(rows: 0, g =>
    {
        g.Source.Culture = CultureInfo.InvariantCulture;
        g.Source.SetColumns(
        [
            new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name), Width = 60 },
            new KumikoColumn { Header = "City", PropertyName = nameof(Item.City), Width = 60, ColumnType = KumikoColumnType.ComboBox, EditorItems = Cities },
            new KumikoColumn { Header = "Level", PropertyName = nameof(Item.Level), Width = 60, ColumnType = KumikoColumnType.Picker, EditorItems = Levels },
            new KumikoColumn
            {
                Header = "When", PropertyName = nameof(Item.When), Width = 70, ColumnType = KumikoColumnType.Date,
                EditorMinDate = new DateTime(2024, 1, 1), EditorMaxDate = new DateTime(2024, 12, 31),
            },
            new KumikoColumn { Header = "At", PropertyName = nameof(Item.At), Width = 60, ColumnType = KumikoColumnType.Time },
            new KumikoColumn { Header = "Count", PropertyName = nameof(Item.Count), Width = 60, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Due", PropertyName = nameof(Item.Due), Width = 70, ColumnType = KumikoColumnType.Date },
        ]);
        g.Source.SetItems(new List<Item>
        {
            new() { Name = "A", City = "Oslo", Level = "Low", When = new DateTime(2024, 3, 1), At = TimeSpan.FromHours(9), Count = 1, Due = new DateTime(2024, 4, 1) },
            new() { Name = "B", City = "Rome", Level = "Mid", When = new DateTime(2024, 6, 1), At = TimeSpan.FromHours(12), Count = 2, Due = new DateTime(2024, 7, 1) },
        });
        configure?.Invoke(g);
    }, width: 500);

    private static Item ItemAt(SemanticGrid g, int row) => (Item)g.Source.GetItem(row);

    private static bool Do(SemanticGrid g, KumikoSemanticId id, KumikoSemanticActions action, string? text = null, double number = 0) =>
        g.Tree.Perform(id, action, new KumikoSemanticActionArgs { Text = text, Number = number, Origin = KumikoChangeOrigin.AssistiveTechnology });

    private static KumikoSemanticId OpenEditor(SemanticGrid g, int row, int column)
    {
        Assert.True(g.Do(g.At(row, column), KumikoSemanticActions.BeginEdit));
        g.Draw();
        var editor = Assert.Single(g.Children(g.At(row, column)));
        Assert.True(g.Engine.EditSession.IsEditing);
        return editor;
    }

    private static bool HasPopup(SemanticGrid g) => g.Children(g.Tree.Root).Any(id => id.Key is DrawnComponent);

    // ── A disabled grid ───────────────────────────────────────────

    [Fact]
    public void ADisabledGrid_RefusesEveryAction_AndChangesNothing()
    {
        var g = new SemanticGrid(rows: 5, g =>
        {
            g.Source.AddGroupDescription(new GroupDescription("City"));
            g.Engine.Style.AllowRowDragDrop = true;
            g.Engine.Style.ShowFilterRow = true;
            g.Engine.InputController.IsColumnMenuEnabled = g.Engine.InputController.IsRowMenuEnabled = true;
        });
        var header = g.Header(0);
        var input = g.Engine.InputController;
        var e = g.Engine;
        input.IsEnabled = false;

        Assert.False(g.Do(header, KumikoSemanticActions.Sort));
        Assert.False(g.Do(g.Tree.Root, KumikoSemanticActions.ScrollForward));
        Assert.False(input.FocusCell(e, 1, 0));
        Assert.False(input.ActivateCell(e, 1, 0));
        Assert.False(input.ToggleSelectionBox(e, 1, 0));
        Assert.False(input.SelectRow(e, 1, KumikoSemanticActions.Select));
        Assert.False(input.ToggleCell(e, 1, 3));
        Assert.False(input.BeginEditCell(e, 1, 0));
        Assert.False(input.SetCellText(e, 1, 0, "X", 0));
        Assert.False(input.ActivateHeader(e, 0));
        Assert.False(input.SortByHeader(e, 0));
        Assert.False(input.OpenColumnFilter(e, 0));
        Assert.False(input.ShowMenuFor(e, -1, 0));
        Assert.False(input.ShowMenuFor(e, 1, 0));
        Assert.False(input.MoveColumn(e, 0, 1));
        Assert.False(input.ResizeColumn(e, 0, 1));
        Assert.False(input.MoveRow(e, 1, 1));
        Assert.False(input.SetGroupExpanded(e, 0, false));
        Assert.False(input.ActivateChip(e, 0, remove: true));
        Assert.False(input.ActivateLoadMore(e));
        Assert.False(input.ActivateCellButton(e, 1, 0, 0));
        Assert.False(input.ScrollPage(e, 1));
        Assert.False(input.SetTreeRowExpanded(e, 0, false));
        Assert.False(input.ClearFilters(e));
        Assert.False(input.ActivateFilterRowCell(e, 0));
        Assert.False(input.SetFilterRowText(e, 0, "P", 0));
        Assert.False(input.ActivateNewRow(e));
        Assert.False(input.ActivateNewRowCell(e, 0, openEditor: true, toggle: false));
        Assert.False(input.CommitNewRow(e));

        Assert.False(e.Selection.CurrentCell.IsValid);
        Assert.Empty(e.Selection.SelectedRows);
        Assert.Equal(KumikoSortDirection.None, g.Column("Name").SortDirection);
        Assert.Equal((100f, 0), (g.Column("Name").Width, g.Source.GetDisplayIndex(g.Column("Name"))));
        Assert.True(g.Source.IsGroupingActive);
        Assert.Equal(7, g.Source.RowCount); // 2 groups + 5 rows, all expanded
        Assert.False(HasPopup(g));
        Assert.False(e.EditSession.IsEditing);
    }

    // ── Rows and columns that are not there ───────────────────────

    [Fact]
    public void RowsAndColumnsThatAreNotThere_AreRefused()
    {
        var g = new SemanticGrid(rows: 3);
        var input = g.Engine.InputController;
        var e = g.Engine;

        Assert.False(input.FocusCell(e, -1, 0));
        Assert.False(input.FocusCell(e, 3, 0));
        Assert.False(input.FocusCell(e, 0, 9));
        Assert.False(input.ActivateCell(e, 7, 0));
        Assert.False(input.ActivateCell(e, 0, -1));
        Assert.False(input.ToggleSelectionBox(e, 5, 0));
        Assert.False(input.SelectRow(e, -1, KumikoSemanticActions.Select));
        Assert.False(input.ToggleCell(e, 0, 0)); // a text cell does not toggle
        Assert.False(input.CanEditCell(g.Source, 0, 3)); // a check box is toggled, not edited
        Assert.False(input.CanEditCell(g.Source, 9, 0));
        Assert.False(input.BeginEditCell(e, 0, 3));
        Assert.False(input.ActivateHeader(e, 9));
        Assert.False(input.SortByHeader(e, 9));
        Assert.False(input.OpenColumnFilter(e, 9));
        Assert.False(input.ResizeColumn(e, 9, 1));
        Assert.Equal(-1, KumikoInputController.MoveTarget(g.Source, 9, 1));
        Assert.Equal(-1, KumikoInputController.MoveTarget(g.Source, 0, -1));
        Assert.Equal(-1, KumikoInputController.MoveTarget(g.Source, 3, 1));
        Assert.False(input.MoveColumn(e, 3, 1));
        Assert.False(input.ActivateChip(e, 0, remove: false)); // no grouping
        Assert.False(input.ActivateChip(e, -1, remove: false));
        Assert.False(input.SetGroupExpanded(e, 0, false)); // a data row
        Assert.False(input.ActivateCellButton(e, 0, 0, 0)); // no buttons in a text column
        Assert.False(KumikoInputController.CanLoadMore(g.Source));
        Assert.False(input.ActivateLoadMore(e));
        Assert.False(input.ClearFilters(e)); // nothing filtered
        Assert.False(input.ActivateFilterRowCell(e, 9));
        Assert.False(input.CommitCellEdit(e));
        Assert.False(input.CancelCellEdit(e));
        Assert.False(input.CommitNewRowCell(e));
        Assert.False(input.CancelNewRow(e));

        Assert.False(e.Selection.CurrentCell.IsValid);
        Assert.Empty(e.Selection.SelectedRows);
        Assert.Equal(["Name", "Age", "City", "Active"], g.Source.DisplayColumns.Select(c => c.Header));
    }

    [Fact]
    public void Columns_ResizeOnlyWithinTheirLimits_AndWhenAllowed()
    {
        var g = new SemanticGrid(rows: 1);
        var name = g.Column("Name");
        name.MinWidth = 90;
        name.MaxWidth = 110;
        int resized = 0;
        g.Engine.InputController.ColumnResized += (_, _) => resized++;
        var header = g.Header(0);

        Assert.True(g.Do(header, KumikoSemanticActions.Grow));
        Assert.Equal(110, name.Width);
        Assert.False(g.Do(header, KumikoSemanticActions.Grow));
        Assert.True(g.Do(header, KumikoSemanticActions.Shrink));
        Assert.True(g.Do(header, KumikoSemanticActions.Shrink));
        Assert.Equal(90, name.Width);
        Assert.False(g.Do(header, KumikoSemanticActions.Shrink));
        Assert.Equal(3, resized);

        name.AllowResize = false;
        Assert.False(g.Engine.InputController.ResizeColumn(g.Engine, 0, 1));
        name.AllowReorder = false;
        Assert.Equal(-1, KumikoInputController.MoveTarget(g.Source, 0, 1));
        Assert.Equal((90f, 3), (name.Width, resized));
    }

    // ── Editors ───────────────────────────────────────────────────

    [Fact]
    public void AComboBox_TakesOneOfItsItems_IgnoringCase()
    {
        var g = Editors();
        Assert.True(g.Do(g.At(0, 1), KumikoSemanticActions.SetValue, "paris"));
        Assert.Equal("Paris", ItemAt(g, 0).City);

        Assert.False(g.Do(g.At(0, 1), KumikoSemanticActions.SetValue, "Berlin"));
        Assert.Equal("Paris", ItemAt(g, 0).City);
        Assert.False(g.Engine.EditSession.IsEditing);
    }

    [Fact]
    public void AScrollPicker_TakesOneOfItsItems_AndStepsWithinThem()
    {
        var g = Editors();
        Assert.True(g.Do(g.At(1, 2), KumikoSemanticActions.SetValue, "HIGH"));
        Assert.Equal("High", ItemAt(g, 1).Level);
        Assert.False(g.Do(g.At(1, 2), KumikoSemanticActions.SetValue, "Top"));
        Assert.Equal("High", ItemAt(g, 1).Level);

        var editor = OpenEditor(g, 0, 2);
        Assert.False(g.Do(editor, KumikoSemanticActions.Decrement)); // Low is the first
        Assert.True(g.Do(editor, KumikoSemanticActions.Increment));
        Assert.True(g.Do(editor, KumikoSemanticActions.Increment));
        Assert.False(g.Do(editor, KumikoSemanticActions.Increment)); // High is the last
        Assert.True(g.Do(editor, KumikoSemanticActions.CommitEdit));
        Assert.Equal("High", ItemAt(g, 0).Level);
    }

    [Fact]
    public void ADatePicker_TakesADateInItsRange()
    {
        var g = Editors();
        Assert.True(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, "2024-05-01"));
        Assert.Equal(new DateTime(2024, 5, 1), ItemAt(g, 0).When);

        Assert.False(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, "someday"));
        Assert.False(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, "2023-12-31"));
        Assert.False(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, "2025-01-01"));
        Assert.Equal(new DateTime(2024, 5, 1), ItemAt(g, 0).When);
        Assert.False(g.Engine.EditSession.IsEditing);
    }

    /// <summary>Opens the cell's editor, presses Delete in it and commits, as a keyboard user clears a cell.</summary>
    private static bool DeleteAndCommit(SemanticGrid g, int row, int column)
    {
        Assert.True(g.Engine.InputController.BeginEditCell(g.Engine, row, column));
        g.Engine.EditSession.ActiveEditor!.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Delete });
        return g.Engine.EditSession.CommitEdit(g.Source);
    }

    [Fact]
    public void ABlankDate_ClearsTheCell_AsDeleteDoes()
    {
        var g = Editors();
        Assert.True(DeleteAndCommit(g, 1, 3));
        Assert.Null(ItemAt(g, 1).When);

        Assert.True(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, ""));
        Assert.Null(ItemAt(g, 0).When);
        Assert.False(g.Engine.EditSession.IsEditing);

        ItemAt(g, 0).When = new DateTime(2024, 3, 1);
        Assert.True(g.Do(g.At(0, 3), KumikoSemanticActions.SetValue, " "));
        Assert.Null(ItemAt(g, 0).When);
    }

    [Fact]
    public void ABlankDate_ClearsTheCell_AlsoWhileItsEditorIsOpen()
    {
        var g = Editors();
        var editor = OpenEditor(g, 0, 3);
        Assert.True(g.Do(editor, KumikoSemanticActions.SetValue, "2024-05-01"));
        Assert.Equal(new DateTime(2024, 5, 1), ItemAt(g, 0).When);

        editor = OpenEditor(g, 0, 3);
        g.Engine.EditSession.ActiveEditor!.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Character, Character = '2' }); // typing has begun
        Assert.True(g.Do(editor, KumikoSemanticActions.SetValue, ""));
        Assert.Null(ItemAt(g, 0).When);
    }

    [Fact]
    public void ABlankDate_ThatCannotBeNull_IsRefused_AsDeleteIs()
    {
        var g = Editors();
        Assert.False(DeleteAndCommit(g, 1, 6));
        Assert.Equal(new DateTime(2024, 7, 1), ItemAt(g, 1).Due);
        Assert.True(g.Engine.EditSession.CurrentValidation is { IsValid: false });
        Assert.True(g.Engine.InputController.CancelCellEdit(g.Engine));

        Assert.False(g.Do(g.At(0, 6), KumikoSemanticActions.SetValue, ""));
        Assert.Equal(new DateTime(2024, 4, 1), ItemAt(g, 0).Due);
        Assert.True(g.Engine.EditSession.IsEditing); // open with its message, as after Delete
        Assert.True(g.Engine.EditSession.CurrentValidation is { IsValid: false });
        Assert.True(g.Node(g.At(0, 6)).States.HasFlag(KumikoSemanticStates.Invalid));
    }

    [Fact]
    public void ATime_IsNotSetAsText_SoABlankChangesNothing()
    {
        var g = Editors();
        Assert.False(g.Do(g.At(0, 4), KumikoSemanticActions.SetValue, ""));
        Assert.False(g.Do(g.At(0, 4), KumikoSemanticActions.SetValue, "10:30"));
        Assert.Equal(TimeSpan.FromHours(9), ItemAt(g, 0).At);
        Assert.False(g.Engine.EditSession.IsEditing);
    }

    [Fact]
    public void ABlankNumber_IsRefused_AsTypingNothingIs()
    {
        var g = Editors(g =>
        {
            g.Source.Columns[5].ColumnType = KumikoColumnType.Template;
            g.Source.Columns[5].EditorDescriptor = new NumericUpDownEditorDescriptor();
        });
        Assert.False(g.Do(g.At(0, 5), KumikoSemanticActions.SetValue, ""));
        Assert.Equal(1, ItemAt(g, 0).Count);
        Assert.False(g.Engine.EditSession.IsEditing);
    }

    [Fact]
    public void DropDowns_OpenAndClose_ThroughExpandAndCollapse()
    {
        var g = Editors();
        var combo = OpenEditor(g, 0, 1);
        var box = Assert.IsType<DrawnComboBox>(g.Engine.EditSession.ActiveEditor);
        Assert.True(box.IsDropdownOpen); // a combo box opens its list with the editor
        Assert.True(g.Do(combo, KumikoSemanticActions.Collapse));
        Assert.False(box.IsDropdownOpen);
        g.Draw();
        Assert.True(g.Do(combo, KumikoSemanticActions.Expand));
        Assert.True(box.IsDropdownOpen);
        Assert.False(g.Do(combo, KumikoSemanticActions.Increment)); // a combo box does not step
        Assert.True(g.Do(combo, KumikoSemanticActions.CancelEdit));
        Assert.False(g.Engine.EditSession.IsEditing);

        var date = OpenEditor(g, 0, 3);
        var picker = Assert.IsType<DrawnDatePicker>(g.Engine.EditSession.ActiveEditor);
        Assert.True(picker.IsCalendarOpen); // a date picker opens its calendar with the editor
        Assert.True(g.Do(date, KumikoSemanticActions.Collapse));
        Assert.False(picker.IsCalendarOpen);
        g.Draw();
        Assert.True(g.Do(date, KumikoSemanticActions.Expand));
        Assert.True(picker.IsCalendarOpen);
        Assert.False(g.Do(date, KumikoSemanticActions.Sort));
        Assert.Equal(new DateTime(2024, 3, 1), ItemAt(g, 0).When);
    }

    [Fact]
    public void ATextBox_NeitherStepsNorExpands()
    {
        var g = Editors();
        var editor = OpenEditor(g, 0, 0);
        Assert.False(g.Do(editor, KumikoSemanticActions.Increment));
        Assert.False(g.Do(editor, KumikoSemanticActions.Expand));
        Assert.True(g.Do(editor, KumikoSemanticActions.SetValue, "Z"));
        Assert.Equal("Z", ItemAt(g, 0).Name);
    }

    [Fact]
    public void ATimePicker_StepsUpAndDown()
    {
        var g = Editors();
        var editor = OpenEditor(g, 0, 4);
        Assert.True(g.Do(editor, KumikoSemanticActions.Increment));
        Assert.True(g.Do(editor, KumikoSemanticActions.CommitEdit));
        var later = ItemAt(g, 0).At;
        Assert.True(later > TimeSpan.FromHours(9));

        editor = OpenEditor(g, 0, 4);
        Assert.True(g.Do(editor, KumikoSemanticActions.Decrement));
        Assert.True(g.Do(editor, KumikoSemanticActions.Decrement));
        Assert.True(g.Do(editor, KumikoSemanticActions.CommitEdit));
        Assert.True(ItemAt(g, 0).At < TimeSpan.FromHours(9));
    }

    [Fact]
    public void ANumberWithoutText_IsTheNumber_InEveryEditor()
    {
        var g = Editors(g =>
        {
            g.Source.Columns[5].ColumnType = KumikoColumnType.Template;
            g.Source.Columns[5].EditorDescriptor = new NumericUpDownEditorDescriptor();
        });
        Assert.True(Do(g, g.At(0, 5), KumikoSemanticActions.SetValue, text: null, number: 7));
        Assert.Equal(7, ItemAt(g, 0).Count);
        Assert.True(Do(g, g.At(0, 5), KumikoSemanticActions.SetValue, "8"));
        Assert.Equal(8, ItemAt(g, 0).Count);
        Assert.True(Do(g, g.At(0, 0), KumikoSemanticActions.SetValue, text: null, number: 2.5));
        Assert.Equal("2.5", ItemAt(g, 0).Name);

        var editor = OpenEditor(g, 1, 5);
        Assert.True(g.Do(editor, KumikoSemanticActions.Decrement));
        Assert.True(g.Do(editor, KumikoSemanticActions.CommitEdit));
        Assert.Equal(1, ItemAt(g, 1).Count);
    }

    [Fact]
    public void FocusAndBeginEdit_OnTheCellBeingEdited_KeepItsEditorOpen()
    {
        var g = Editors();
        OpenEditor(g, 0, 0);
        var editor = g.Engine.EditSession.ActiveEditor;
        Assert.True(g.Do(g.At(0, 0), KumikoSemanticActions.Focus));
        Assert.True(g.Engine.InputController.BeginEditCell(g.Engine, 0, 0));
        Assert.Same(editor, g.Engine.EditSession.ActiveEditor);

        Assert.True(g.Do(g.At(1, 0), KumikoSemanticActions.Focus)); // another cell commits the edit first
        Assert.False(g.Engine.EditSession.IsEditing);
        Assert.Equal(new CellPosition(1, 0), g.Engine.Selection.CurrentCell);
    }

    // ── Activating a cell ─────────────────────────────────────────

    [Fact]
    public void ActivatingACell_DoesWhatATapDoes()
    {
        var g = new SemanticGrid(rows: 3, g => g.Column("City").EditTriggers = EditTrigger.SingleTap);
        Assert.True(g.Do(g.At(0, 3), KumikoSemanticActions.Activate)); // a check box flips
        Assert.False(g.People[0].Active);
        Assert.False(g.Engine.EditSession.IsEditing);

        Assert.True(g.Do(g.At(1, 2), KumikoSemanticActions.Activate)); // a single tap opens this column's editor
        Assert.True(g.Engine.EditSession.IsEditing);
        Assert.Equal(new CellPosition(1, 2), g.Engine.EditSession.EditCell);

        Assert.True(g.Do(g.At(2, 0), KumikoSemanticActions.Activate)); // this one does not
        Assert.False(g.Engine.EditSession.IsEditing);
        Assert.True(g.Engine.Selection.IsRowSelected(2));
    }

    [Fact]
    public void ActivatingACell_WhoseRowsAHandlerChanged_DoesNothingMore()
    {
        var g = new SemanticGrid(rows: 3);
        g.Engine.InputController.RowTapped += (_, _) => g.Source.SetItems(g.People.AsEnumerable().Reverse().ToList());
        Assert.True(g.Do(g.At(0, 3), KumikoSemanticActions.Activate));
        Assert.Equal([true, false, false], g.People.Select(p => p.Active)); // no row had its box flipped
    }

    [Fact]
    public void ASelectionColumnHeader_WithoutCheckAll_IsRefused()
    {
        var g = new SemanticGrid(rows: 3, g =>
        {
            g.Engine.Selection.Mode = KumikoSelectionMode.Single;
            g.AddColumn(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        });
        int column = g.Source.Columns.ToList().IndexOf(g.Column("check"));
        Assert.False(g.Engine.InputController.ActivateHeader(g.Engine, column));
        Assert.False(g.Engine.InputController.SortByHeader(g.Engine, column));
        Assert.False(g.Engine.InputController.CanFilter(g.Column("check")));
        Assert.Empty(g.Engine.Selection.SelectedRows);

        Assert.True(g.Engine.InputController.ActivateCell(g.Engine, 1, column)); // its box toggles the row
        Assert.Equal([1], g.Engine.Selection.SelectedRows);
        g.Engine.Selection.Mode = KumikoSelectionMode.None;
        Assert.False(g.Engine.InputController.ToggleSelectionBox(g.Engine, 2, column));
    }

    [Fact]
    public void AColumnThatDoesNotFilter_HasNoFilterToOpen()
    {
        var g = new SemanticGrid(rows: 2);
        g.Column("Name").AllowFiltering = false;
        Assert.False(g.Do(g.Header(0), KumikoSemanticActions.OpenFilter));
        g.Engine.InputController.AllowFiltering = false;
        Assert.False(g.Do(g.Header(1), KumikoSemanticActions.OpenFilter));
        Assert.False(HasPopup(g));
    }

    // ── Rows, headers and the grid ────────────────────────────────

    [Fact]
    public void ARowsFocus_GoesToTheCurrentColumn_OrTheFirstShownOne()
    {
        var g = new SemanticGrid(rows: 4);
        Assert.True(g.Do(g.At(1, -1), KumikoSemanticActions.Focus));
        Assert.Equal(new CellPosition(1, 0), g.Engine.Selection.CurrentCell);

        g.Engine.Selection.CurrentCell = new CellPosition(1, 2);
        Assert.True(g.Do(g.At(3, -1), KumikoSemanticActions.Focus));
        Assert.Equal(new CellPosition(3, 2), g.Engine.Selection.CurrentCell);

        g.Column("City").IsVisible = false;
        g.Draw();
        g.Engine.Selection.CurrentCell = new CellPosition(1, 2); // a current cell in the hidden column
        Assert.True(g.Do(g.At(0, -1), KumikoSemanticActions.Focus));
        Assert.Equal(new CellPosition(0, 0), g.Engine.Selection.CurrentCell);
    }

    [Fact]
    public void ARowsMenu_OpensOnTheFocusedCell_OnlyWhenEnabled()
    {
        var g = new SemanticGrid(rows: 4);
        Assert.False(g.Do(g.At(2, -1), KumikoSemanticActions.ShowMenu));
        Assert.False(HasPopup(g));

        g.Engine.InputController.IsRowMenuEnabled = true;
        Assert.True(g.Do(g.At(2, -1), KumikoSemanticActions.ShowMenu));
        g.Draw();
        Assert.True(HasPopup(g));
        Assert.Equal(2, g.Engine.Selection.CurrentCell.Row);
    }

    [Fact]
    public void ScrollIntoView_BringsARowCellOrHeaderIntoView()
    {
        var g = new SemanticGrid(rows: 60, width: 200);
        Assert.True(g.Do(g.At(50, -1), KumikoSemanticActions.ScrollIntoView));
        Assert.True(g.Engine.Scroll.OffsetY > 0);
        float y = g.Engine.Scroll.OffsetY;
        Assert.True(g.Do(g.At(50, -1), KumikoSemanticActions.ScrollIntoView)); // already there: nothing moves
        Assert.Equal(y, g.Engine.Scroll.OffsetY);

        Assert.True(g.Do(g.Header(3), KumikoSemanticActions.ScrollIntoView));
        Assert.True(g.Engine.Scroll.OffsetX > 0);
        Assert.True(g.Do(g.At(0, 0), KumikoSemanticActions.ScrollIntoView));
        Assert.Equal((0f, 0f), (g.Engine.Scroll.OffsetX, g.Engine.Scroll.OffsetY));
    }

    [Fact]
    public void ActionsAnElementDoesNotHave_AreRefused()
    {
        var g = new SemanticGrid(rows: 3, g => g.Source.AddGroupDescription(new GroupDescription("City")));
        var chip = Assert.Single(g.Children(g.Children(g.Tree.Root)[0]));
        Assert.False(g.Do(g.Tree.Root, KumikoSemanticActions.Activate));
        Assert.False(g.Do(chip, KumikoSemanticActions.Toggle));
        Assert.False(g.Do(g.Header(0), KumikoSemanticActions.Increment));
        Assert.False(g.Do(g.At(1, -1), KumikoSemanticActions.SetValue, "x"));
        Assert.False(g.Do(g.At(1, -1), KumikoSemanticActions.Expand)); // a data row of a grouped grid has nothing to expand
        Assert.False(g.Do(g.At(1, 0), KumikoSemanticActions.Increment));
        Assert.True(g.Source.IsGroupingActive);
        Assert.Equal(5, g.Source.RowCount);
    }

    [Fact]
    public void AGroupRow_CollapsesAndExpandsThroughACell()
    {
        var g = new SemanticGrid(rows: 4, g => g.Source.AddGroupDescription(new GroupDescription("City")));
        Assert.True(g.Do(g.At(0, 0), KumikoSemanticActions.Collapse));
        Assert.Equal(4, g.Source.RowCount);
        Assert.False(g.Do(g.At(0, 0), KumikoSemanticActions.Collapse));
        Assert.True(g.Do(g.At(0, 0), KumikoSemanticActions.Expand));
        Assert.Equal(6, g.Source.RowCount);
        Assert.False(g.Engine.InputController.SelectRow(g.Engine, 0, KumikoSemanticActions.Select)); // a group row is not selected
    }

    [Fact]
    public void APopup_ClosesOnCancel_AndRefusesOtherActions()
    {
        var g = new SemanticGrid(rows: 3, g => g.Engine.InputController.IsColumnMenuEnabled = true);
        Assert.True(g.Do(g.Header(0), KumikoSemanticActions.ShowMenu));
        g.Draw();
        var menu = Assert.Single(g.Children(g.Tree.Root), id => id.Key is DrawnComponent);
        Assert.False(g.Do(menu, KumikoSemanticActions.Activate));
        Assert.True(HasPopup(g));
        Assert.True(g.Do(menu, KumikoSemanticActions.CancelEdit));
        Assert.False(HasPopup(g));
        Assert.False(g.Do(menu, KumikoSemanticActions.CancelEdit)); // it is gone
    }

    // ── The filter row ────────────────────────────────────────────

    private static SemanticGrid FilterRow() => new(rows: 6, g =>
    {
        g.Engine.Style.ShowFilterRow = true;
        g.Engine.InputController.FilterRowDelay = TimeSpan.Zero;
    });

    private static List<KumikoSemanticId> FilterCells(SemanticGrid g) => g.Children(g.Children(g.Tree.Root)[1]);

    [Fact]
    public void TheFilterRowsCheckBox_TogglesItsFilter()
    {
        var g = FilterRow();
        var active = FilterCells(g)[3];
        Assert.True(g.Do(active, KumikoSemanticActions.Toggle));
        g.Draw();
        Assert.NotEqual(6, g.Source.RowCount);
        Assert.True(g.Node(active).States.HasFlag(KumikoSemanticStates.Filtered));
        Assert.False(g.Do(active, KumikoSemanticActions.Increment));
    }

    [Fact]
    public void TheFilterRowsTextCell_FocusesAndOpens_AndScrollsIntoView()
    {
        var g = FilterRow();
        var name = FilterCells(g)[0];
        Assert.True(g.Do(name, KumikoSemanticActions.Focus));
        Assert.Same(g.Column("Name"), g.Engine.InputController.FilterRowColumn);
        Assert.False(g.Engine.InputController.IsFilterRowEditing);
        Assert.True(g.Do(name, KumikoSemanticActions.Activate));
        Assert.True(g.Engine.InputController.IsFilterRowEditing);
        Assert.True(g.Do(name, KumikoSemanticActions.ScrollIntoView));
        Assert.Equal(6, g.Source.RowCount);
    }

    [Fact]
    public void TheFilterRow_RefusesAValueItsEditorCannotTake()
    {
        var g = FilterRow();
        Assert.False(g.Engine.InputController.SetFilterRowText(g.Engine, 3, "yes", 0)); // a check box has no text
        Assert.False(g.Engine.InputController.IsFilterRowEditing);
        Assert.Equal(6, g.Source.RowCount);
    }

    // ── The new-item row ──────────────────────────────────────────

    private static SemanticGrid NewRow() => new(rows: 2, g =>
    {
        g.Source.SetItems(new System.Collections.ObjectModel.ObservableCollection<SemanticGrid.Person>(g.People));
        g.Source.NewRowPosition = KumikoNewRowPosition.Top;
    });

    private static KumikoSemanticId NewRowElement(SemanticGrid g) => g.Children(g.Tree.Root)[1];

    [Fact]
    public void TheNewItemRow_CanBeCanceled()
    {
        var g = NewRow();
        var row = NewRowElement(g);
        Assert.False(g.Do(row, KumikoSemanticActions.CancelEdit)); // nothing started yet
        Assert.False(g.Do(row, KumikoSemanticActions.SetValue, "x"));
        Assert.True(g.Do(Assert.Single(g.Children(row)), KumikoSemanticActions.Activate));
        Assert.True(g.Engine.EditSession.IsNewItemPending);

        Assert.True(g.Do(row, KumikoSemanticActions.CancelEdit));
        Assert.False(g.Engine.EditSession.IsNewItemPending);
        Assert.Equal(2, g.Source.RowCount);
        Assert.True(g.Do(row, KumikoSemanticActions.ScrollIntoView));
    }

    [Fact]
    public void TheNewItemRowsCells_FocusToggleCommitAndCancel()
    {
        var g = NewRow();
        var row = NewRowElement(g);
        Assert.True(g.Do(Assert.Single(g.Children(row)), KumikoSemanticActions.Activate));
        g.Draw();
        var cells = g.Children(row);
        Assert.Equal(4, cells.Count);
        var item = (SemanticGrid.Person)g.Engine.EditSession.PendingNewItem!;

        Assert.True(g.Do(cells[3], KumikoSemanticActions.Toggle)); // the check box flips without an editor
        Assert.True(item.Active);
        Assert.True(g.Do(cells[2], KumikoSemanticActions.Focus));
        Assert.Equal(2, g.Engine.Selection.NewRowColumn);
        Assert.False(g.Engine.EditSession.IsEditing);

        Assert.True(g.Do(cells[0], KumikoSemanticActions.BeginEdit));
        Assert.True(g.Engine.EditSession.IsEditing);
        Assert.True(g.Engine.InputController.ActivateNewRowCell(g.Engine, 0, openEditor: true, toggle: false)); // already open
        Assert.True(g.Do(cells[0], KumikoSemanticActions.CancelEdit));
        Assert.False(g.Engine.EditSession.IsEditing);
        Assert.True(g.Engine.EditSession.IsNewItemPending);

        Assert.True(g.Do(cells[2], KumikoSemanticActions.BeginEdit));
        g.Draw();
        var editor = Assert.Single(g.Children(cells[2]));
        Assert.True(g.Do(editor, KumikoSemanticActions.SetValue, "Bergen"));
        Assert.Equal("Bergen", item.City);
        Assert.False(g.Engine.InputController.CommitNewRowCell(g.Engine)); // nothing open to commit

        Assert.True(g.Do(cells[0], KumikoSemanticActions.BeginEdit));
        Assert.True(g.Do(cells[2], KumikoSemanticActions.BeginEdit)); // moving on commits the open cell
        Assert.True(g.Do(cells[2], KumikoSemanticActions.CommitEdit));
        Assert.False(g.Engine.EditSession.IsEditing);
        Assert.True(g.Do(cells[1], KumikoSemanticActions.ScrollIntoView));
        Assert.False(g.Do(cells[1], KumikoSemanticActions.Sort));

        Assert.True(g.Do(row, KumikoSemanticActions.CommitEdit));
        Assert.Equal(3, g.Source.RowCount);
    }
}
