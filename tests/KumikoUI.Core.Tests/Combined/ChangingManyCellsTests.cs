using System.ComponentModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>Paste, cut and clear (#350, #387) with undo (#363), read-only cells (#358), row edits (#347) and the new-item row (#348).</summary>
public class ChangingManyCellsTests
{
    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private readonly FakeClipboard _clipboard = new();

    private InputGrid Grid(Action<InputGrid>? configure = null) => new(6, configure: g =>
    {
        g.Input.Clipboard = _clipboard;
        g.Input.AllowPasting = true;
        g.Selection.Unit = KumikoSelectionUnit.Cell;
        configure?.Invoke(g);
    });

    private void Paste(InputGrid g, string text)
    {
        _clipboard.Text = text;
        Assert.True(g.Key(KumikoKey.V, InputModifiers.Control).Handled);
    }

    private static void SelectCells(InputGrid g, int top, int bottom, int first, int last)
    {
        g.Select(top, first);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(top, bottom, first, last) });
    }

    private static string Show(InputGrid g, int rows = 3) =>
        string.Join(" ", g.Items.Take(rows).Select(i => $"{i.Name}/{i.Age}/{i.City}"));

    // ── Undo ──

    [Theory]
    [InlineData(KumikoEditCommitUnit.Cell)]
    [InlineData(KumikoEditCommitUnit.Row)]
    public void APaste_IsOneStepToUndo(KumikoEditCommitUnit mode)
    {
        var g = Grid(g => g.Edit.EditCommitUnit = mode);
        g.Edit.UndoStack.IsEnabled = true;
        string before = Show(g);
        SelectCells(g, 0, 1, 0, 1);
        Paste(g, "a\t1\nb\t2");
        Assert.Equal("a/1/Oslo b/2/Rome N02/22/Oslo", Show(g));

        Assert.True(g.Edit.UndoStack.Undo());
        Assert.Equal(before, Show(g));
        Assert.False(g.Edit.UndoStack.CanUndo);
        Assert.True(g.Edit.UndoStack.Redo());
        Assert.Equal("a/1/Oslo b/2/Rome N02/22/Oslo", Show(g));
    }

    [Fact]
    public void ClearingAndCutting_AreOneStepEach()
    {
        var g = Grid();
        g.Edit.UndoStack.IsEnabled = true;
        string before = Show(g);
        SelectCells(g, 0, 1, 0, 0);
        g.Key(KumikoKey.Delete);
        SelectCells(g, 0, 1, 2, 2);
        g.Key(KumikoKey.X, InputModifiers.Control);
        Assert.Equal("/20/ /21/ N02/22/Oslo", Show(g));

        g.Edit.UndoStack.Undo();
        Assert.Equal("/20/Oslo /21/Rome N02/22/Oslo", Show(g));
        g.Edit.UndoStack.Undo();
        Assert.Equal(before, Show(g));
        Assert.False(g.Edit.UndoStack.CanUndo);
    }

    [Fact]
    public void ARefusedPaste_LeavesNothingToUndo_AndASkippedCellIsNotPartOfTheStep()
    {
        var g = Grid();
        g.Edit.UndoStack.IsEnabled = true;
        g.Input.PasteErrorBehavior = KumikoPasteErrorBehavior.AbortAll;
        SelectCells(g, 0, 1, 1, 1);
        Paste(g, "1\nno number");
        g.Edit.CancelEdit(); // the refused cell was opened
        Assert.False(g.Edit.UndoStack.CanUndo);
        Assert.Equal(20, g.Items[0].Age);

        g.Input.PasteErrorBehavior = KumikoPasteErrorBehavior.SkipInvalid;
        KumikoUndoAppliedEventArgs? undone = null;
        g.Edit.UndoStack.Applied += (_, e) => undone = e;
        SelectCells(g, 0, 1, 1, 1);
        Paste(g, "1\nno number");
        g.Edit.UndoStack.Undo();
        Assert.Same(g.Items[0], Assert.Single(undone!.Changes).DataItem);
    }

    // ── Read-only cells and columns without a value to edit ──

    [Fact]
    public void ACellTheResolverLocks_KeepsItsValue_InAllThree()
    {
        var g = Grid(g => g.Edit.CellReadOnlyResolver = (item, column) => column == g.Name && ((InputGrid.Item)item).Name == "N01");
        KumikoCellsPastingEventArgs? pasting = null;
        g.Input.CellsPasting += (_, e) => pasting = e;
        SelectCells(g, 0, 2, 0, 0);
        Paste(g, "x");
        Assert.Equal("x/20/Oslo N01/21/Rome x/22/Oslo", Show(g));
        Assert.Same(g.Items[1], Assert.Single(pasting!.SkippedCells).DataItem);

        SelectCells(g, 0, 2, 0, 0);
        g.Key(KumikoKey.Delete);
        Assert.Equal("/20/Oslo N01/21/Rome /22/Oslo", Show(g));
        g.Key(KumikoKey.X, InputModifiers.Control);
        Assert.Equal("N01", g.Items[1].Name);
    }

    [Theory]
    [InlineData(KumikoColumnType.Hyperlink)]
    [InlineData(KumikoColumnType.Sparkline)]
    public void AColumnWithoutAnEditor_IsLeftAlone(KumikoColumnType type)
    {
        var g = Grid(g => g.Dept.ColumnType = type);
        SelectCells(g, 0, 0, 2, 3);
        Paste(g, "x");
        Assert.Equal(("x", "Eng"), (g.Items[0].City, g.Items[0].Dept));
        SelectCells(g, 0, 0, 2, 3);
        g.Key(KumikoKey.Delete);
        Assert.Equal("Eng", g.Items[0].Dept);
        Assert.True(string.IsNullOrEmpty(g.Items[0].City));
    }

    [Fact]
    public void AHiddenGroupedColumn_IsNotWritten()
    {
        var g = Grid();
        g.Source.ShowGroupedColumns = false;
        g.Source.AddGroupDescription(new GroupDescription("Age"));
        Assert.DoesNotContain(g.Age, g.Source.DisplayColumns);
        var item = (InputGrid.Item)g.Source.GetItem(1);
        g.Select(1, 0);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(1, 1, 0, 0) });
        Paste(g, "a\tb");
        Assert.Equal(("a", 20, "b"), (item.Name, item.Age, item.City));
    }

    // ── Rows that are edited as a whole ──

    [Fact]
    public void InRowMode_EachRowIsValidated_AndEndsOnce()
    {
        var g = Grid(g => g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
        var validated = new List<(object Item, int Cells)>();
        var ended = new List<(object Item, bool Committed)>();
        g.Edit.RowValidating += (_, e) => validated.Add((e.DataItem, e.PendingChanges.Count));
        g.Edit.RowEditEnded += (_, e) => ended.Add((e.DataItem, e.Committed));
        SelectCells(g, 0, 1, 0, 1);
        Paste(g, "a\t1\nb\t2");
        Assert.Equal(new[] { ((object)g.Items[0], 2), (g.Items[1], 2) }, validated);
        Assert.Equal(new[] { ((object)g.Items[0], true), (g.Items[1], true) }, ended);
        Assert.False(g.Edit.IsRowEditing);
    }

    [Theory]
    [InlineData(KumikoPasteErrorBehavior.AbortAll, "N00/20/Oslo N01/21/Rome N02/22/Oslo")]
    [InlineData(KumikoPasteErrorBehavior.SkipInvalid, "a/1/Oslo N01/21/Rome N02/22/Oslo")]
    public void InRowMode_ARefusedRowIsNotChanged(KumikoPasteErrorBehavior behavior, string expected)
    {
        var g = Grid(g => g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
        g.Input.PasteErrorBehavior = behavior;
        g.Edit.UndoStack.IsEnabled = true;
        KumikoCellsPastedEventArgs? pasted = null;
        g.Input.CellsPasted += (_, e) => pasted = e;
        var refusals = new List<CellValidationEventArgs>();
        g.Edit.ValidationFailed += (_, e) => refusals.Add(e);
        g.Edit.RowValidating += (_, e) =>
        {
            if (((InputGrid.Item)e.DataItem).Age != 2) return;
            e.Result = CellValidationResult.Error("not 2");
            e.ErrorColumn = g.Age;
        };
        SelectCells(g, 0, 1, 0, 1);
        Paste(g, "a\t1\nb\t2");
        g.Edit.CancelEdit();
        g.Edit.CancelRowEdit(g.Source);
        Assert.Equal(expected, Show(g));
        Assert.Equal(behavior == KumikoPasteErrorBehavior.SkipInvalid, g.Edit.UndoStack.CanUndo);
        if (behavior == KumikoPasteErrorBehavior.AbortAll)
        {
            Assert.Null(pasted);
            Assert.Same(g.Age, Assert.Single(refusals).Column);
        }
        else
        {
            Assert.Equal(2, pasted!.InvalidCells.Count);
            Assert.All(pasted.InvalidCells, cell => Assert.Equal("not 2", cell.Error));
        }
    }

    private sealed class Record : IEditableObject
    {
        public string Name { get; set; } = "";
        public List<string> Calls { get; } = new();
        public bool Throws { get; set; }
        public void BeginEdit() => Calls.Add("begin " + Name);
        public void EndEdit()
        {
            if (Throws) throw new InvalidOperationException("broken");
            Calls.Add("end " + Name);
        }
        public void CancelEdit() => Calls.Add("cancel");
    }

    [Theory]
    [InlineData(KumikoPasteErrorBehavior.AbortAll)]
    [InlineData(KumikoPasteErrorBehavior.SkipInvalid)]
    public void InRowMode_AnEditableObjectIsToldAboutItsRow(KumikoPasteErrorBehavior behavior)
    {
        var records = new[] { new Record { Name = "A" }, new Record { Name = "B", Throws = true } };
        var g = Grid(g =>
        {
            g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
            g.Source.SetItems(records);
        });
        g.Input.PasteErrorBehavior = behavior;
        SelectCells(g, 0, 1, 0, 0);
        Paste(g, "x\ny");
        g.Edit.CancelEdit();
        g.Edit.CancelRowEdit(g.Source);

        Assert.Equal("begin A", records[0].Calls[0]);
        Assert.Equal("end x", records[0].Calls[1]);
        Assert.Equal(new[] { "begin B", "cancel" }, records[1].Calls.Take(2));
        Assert.Equal("B", records[1].Name);
        Assert.Equal(behavior == KumikoPasteErrorBehavior.AbortAll ? "A" : "x", records[0].Name);
    }

    [Fact]
    public void AnOpenRowEdit_IsCommittedFirst_AndARefusedOneStopsEverything()
    {
        var g = Grid(g => g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
        SelectCells(g, 1, 1, 0, 0);
        g.Type('Z');
        g.Key(KumikoKey.Tab);
        Assert.True(g.Edit.IsRowEditing);
        bool refuse = true;
        g.Edit.RowValidating += (_, e) => e.Result = refuse ? CellValidationResult.Error("no") : null;

        foreach (var change in new Action[]
                 {
                     () => g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source),
                     () => g.Input.ClearSelectedCells(g.Scroll, g.Selection, g.Style, g.Source),
                     () => g.Input.CutSelection(g.Scroll, g.Selection, g.Style, g.Source),
                 })
        {
            _clipboard.Text = "pasted";
            change();
            Assert.True(g.Edit.IsRowEditing);
            Assert.DoesNotContain(g.Items, item => item.Name is "pasted" or "" or null || item.City is "pasted" or "" or null);
        }

        refuse = false;
        g.Edit.CancelEdit();
        SelectCells(g, 1, 1, 2, 2);
        _clipboard.Text = "Bonn";
        Assert.True(g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source).Result);
        Assert.False(g.Edit.IsRowEditing);
        Assert.Equal("Bonn", g.Items[1].City);
    }

    // ── The new-item row ──

    [Fact]
    public void WhileTheNewItemRowIsCurrent_NothingIsPastedCutOrCleared()
    {
        var g = Grid(g => g.Source.NewRowPosition = KumikoNewRowPosition.Top);
        g.Selection.FollowRowEdits(g.Edit); // what KumikoGridEngine does
        SelectCells(g, 0, 1, 0, 0);
        Assert.True(g.Edit.BeginAddNew(g.Source));
        g.Edit.CancelEdit();
        Assert.True(g.Selection.IsNewRowCurrent);
        string before = Show(g);

        _clipboard.Text = "x";
        Assert.False(g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source).Result);
        Assert.False(g.Input.ClearSelectedCells(g.Scroll, g.Selection, g.Style, g.Source));
        Assert.False(g.Input.CutSelection(g.Scroll, g.Selection, g.Style, g.Source));
        g.Key(KumikoKey.V, InputModifiers.Control);
        g.Key(KumikoKey.Delete);
        g.Key(KumikoKey.X, InputModifiers.Control);
        Assert.Equal(before, Show(g));
        Assert.Equal(6, g.Items.Count);
    }

    // ── Defaults ──

    [Fact]
    public void AnAppThatSelectsRows_IsNotAffected()
    {
        var g = new InputGrid(6);
        g.Input.Clipboard = _clipboard;
        Assert.True(g.Input.AllowCellClearing);
        g.Tap(50, g.RowY(0));
        string before = Show(g);
        Assert.False(g.Key(KumikoKey.Delete).Handled);
        g.Key(KumikoKey.X, InputModifiers.Control);
        g.Key(KumikoKey.X, InputModifiers.Meta);
        Assert.Equal(before, Show(g));
        Assert.Null(_clipboard.Text);
        Assert.Equal(6, g.Items.Count);
    }

    [Fact]
    public void AChangedCell_IsReportedWithItsItem()
    {
        var g = Grid();
        var items = new List<object?>();
        g.Edit.CellValueChanged += (_, e) => items.Add(e.DataItem);
        SelectCells(g, 0, 1, 0, 0);
        g.Key(KumikoKey.Delete);
        Assert.Equal(new object?[] { g.Items[0], g.Items[1] }, items);
    }
}
