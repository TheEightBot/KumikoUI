using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Pasting tab-separated text into cells (#350).</summary>
public class PasteTests
{
    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public Func<Task<string?>>? Read;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Read?.Invoke() ?? Task.FromResult(Text);
    }

    private readonly FakeClipboard _clipboard = new();
    private readonly List<string> _said = new();
    private KumikoCellsPastingEventArgs? _pasting;
    private KumikoCellsPastedEventArgs? _pasted;

    private InputGrid Grid(int rows = 6, KumikoSelectionUnit unit = KumikoSelectionUnit.Row, Action<InputGrid>? configure = null) =>
        new(rows, configure: g =>
        {
            g.Input.Clipboard = _clipboard;
            g.Input.AllowPasting = true;
            g.Selection.Unit = unit;
            g.Input.CellsPasting += (_, e) => _pasting = e;
            g.Input.CellsPasted += (_, e) => _pasted = e;
            g.Input.AnnouncementRequested += _said.Add;
            configure?.Invoke(g);
        });

    private bool Paste(InputGrid g, string text)
    {
        _clipboard.Text = text;
        return g.Key(KumikoKey.V, InputModifiers.Control).Handled;
    }

    private static string Show(InputGrid g, int rows) =>
        string.Join(" ", g.Items.Take(rows).Select(i => $"{i.Name}/{i.Age}/{i.City}"));

    // ── Whether the key pastes ──

    [Fact]
    public void TheKey_IsLeftToThePage_UnlessPastingIsAllowedAndPossible()
    {
        var g = Grid();
        Assert.False(Paste(g, "x")); // no current cell
        g.Select(0, 0);
        g.Input.AllowPasting = false;
        Assert.False(Paste(g, "x"));
        g.Input.AllowPasting = true;
        g.Edit.IsReadOnly = true;
        Assert.False(Paste(g, "x"));
        g.Edit.IsReadOnly = false;
        g.Input.Clipboard = null;
        Assert.False(Paste(g, "x"));
        Assert.Equal("N00", g.Items[0].Name);

        g.Input.Clipboard = _clipboard;
        Assert.True(g.Key(KumikoKey.V, InputModifiers.Meta).Handled);
        Assert.Equal("x", g.Items[0].Name);
        Assert.False(new KumikoInputController().AllowPasting);
    }

    [Fact]
    public async Task PasteAsync_DoesNotNeedAllowPasting_AndCommitsAnOpenEdit()
    {
        var g = Grid();
        g.Input.AllowPasting = false;
        g.Select(0, 2);
        g.Type('Z');
        _clipboard.Text = "Bonn";
        Assert.True(await g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source));
        Assert.Equal("Bonn", g.Items[0].City);
        Assert.False(g.Edit.IsEditing);

        _clipboard.Text = "";
        Assert.False(await g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source));
        _clipboard.Read = () => throw new UnauthorizedAccessException();
        Assert.False(await g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source));
    }

    // ── Shapes in the row unit ──

    [Fact]
    public void ABlock_GoesDownAndRightFromTheCurrentCell_AndIsClipped()
    {
        var g = Grid(3);
        g.Select(1, 3); // Dept, Score
        Assert.True(Paste(g, "a\t1\tx\r\nb\t2\tx\r\nc\t3\tx\r\n"));
        Assert.Equal(("Eng", "a", "b"), (g.Items[0].Dept, g.Items[1].Dept, g.Items[2].Dept));
        Assert.Equal((0, 1, 2), (g.Items[0].Score, g.Items[1].Score, g.Items[2].Score));
        Assert.Equal((1, 1), (_pasting!.ClippedRows, _pasting.ClippedColumns));
        Assert.Equal(4, _pasted!.Changes.Count);
        Assert.Equal(new KumikoCellChange(g.Items[1], g.Dept) { OldValue = "Ops", NewValue = "a" }, _pasted.Changes[0]);
        Assert.Equal(new[] { "4 cells pasted" }, _said);
        Assert.Empty(g.Selection.SelectedRows);
    }

    [Fact]
    public void ABlock_FollowsTheColumnsAsDisplayed_AndSkipsGroupRows()
    {
        var g = Grid(4);
        g.City.IsVisible = false;
        g.Score.FreezeMode = ColumnFreezeMode.Left; // Score Name Age Dept
        g.Source.AddGroupDescription(new GroupDescription("City")); // Oslo: 0 2, Rome: 1 3
        g.Select(2, 4);
        Paste(g, "7\tseven\t77\n8\teight\t88\n");
        Assert.Equal((7, "seven", 77), (g.Items[2].Score, g.Items[2].Name, g.Items[2].Age));
        Assert.Equal((8, "eight", 88), (g.Items[1].Score, g.Items[1].Name, g.Items[1].Age));
    }

    [Fact]
    public void AGroupRow_IsNoTarget()
    {
        var g = Grid(4);
        g.Source.AddGroupDescription(new GroupDescription("City"));
        g.Select(0, 0);
        Assert.False(Paste(g, "x"));
    }

    [Fact]
    public void OneValue_FillsTheCurrentColumnOfTheSelectedRows()
    {
        var g = Grid(4);
        g.Selection.HandleRowSelection(0, false, false);
        g.Selection.HandleRowSelection(2, false, true);
        g.Select(2, 2);
        Assert.Equal(new[] { 0, 2 }, g.Selection.SelectedRows.Order());
        Paste(g, "Bonn");
        Assert.Equal(2, _pasting!.Cells.Count);
        Assert.Equal("N00/20/Bonn N01/21/Rome N02/22/Bonn", Show(g, 3));

        g.Select(1, 2); // not one of the selected rows: only this cell
        Paste(g, "Kiel");
        Assert.Equal("N00/20/Bonn N01/21/Kiel N02/22/Bonn", Show(g, 3));
    }

    [Fact]
    public void AShorterLine_LeavesTheCellsItHasNoValueFor()
    {
        var g = Grid(3);
        g.Select(0, 0);
        Paste(g, "a\t1\nb\n");
        Assert.Equal("a/1/Oslo b/21/Rome", Show(g, 2));
    }

    // ── Shapes in the cell units ──

    [Fact]
    public void OneValue_FillsEverySelectedRange_AndKeepsTheSelection()
    {
        var g = Grid(4, KumikoSelectionUnit.Cell);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 0), new KumikoCellRange(1, 1, 0, 2) });
        Paste(g, "5");
        Assert.Equal("5/20/Oslo 5/5/5 N02/22/Oslo", Show(g, 3));
        Assert.Equal(2, g.Selection.SelectedRanges.Count);
        Assert.Equal(new[] { "4 cells pasted" }, _said);
    }

    [Fact]
    public void ABlock_IsRepeatedOverARangeOfAMultipleOfItsSize()
    {
        var g = Grid(4, KumikoSelectionUnit.Cell);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 3, 0, 1) });
        Paste(g, "a\t1\nb\t2");
        Assert.Equal("a/1/Oslo b/2/Rome a/1/Oslo b/2/Rome", Show(g, 4));
        Assert.Equal(new KumikoCellRange(0, 3, 0, 1), Assert.Single(g.Selection.SelectedRanges));
    }

    [Fact]
    public void ABlockThatDoesNotFit_StartsAtTheTopLeft_AndIsSelectedAfterwards()
    {
        var g = Grid(4, KumikoSelectionUnit.Cell);
        g.Selection.SelectRange(new CellPosition(2, 1), new CellPosition(1, 0));
        Paste(g, "a\t1\tA\nb\t2\tB\nc\t3\tC");
        Assert.Equal("N00/20/Oslo a/1/A b/2/B c/3/C", Show(g, 4));
        Assert.Equal(new KumikoCellRange(1, 3, 0, 2), Assert.Single(g.Selection.SelectedRanges));
    }

    [Fact]
    public void ABlock_IsRefusedForSeveralRanges()
    {
        var g = Grid(4, KumikoSelectionUnit.Cell);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 0), new KumikoCellRange(2, 2, 0, 0) });
        Assert.True(Paste(g, "a\tb"));
        Assert.True(_pasting!.Cancel);
        Assert.Equal(KumikoStrings.Default.PasteSeveralRanges, _pasting.CancelReason);
        Assert.Empty(_pasting.Cells);
        Assert.Null(_pasted);
        Assert.Equal(new[] { KumikoStrings.Default.PasteSeveralRanges }, _said);
        Assert.Equal("N00/20/Oslo", Show(g, 1));
    }

    [Fact]
    public void AnEnormousTarget_IsRefused_BeforeItsCellsAreCollected()
    {
        var g = Grid(2_001, KumikoSelectionUnit.Cell);
        g.Source.SetColumns(Enumerable.Range(0, 500).Select(_ => new KumikoColumn { PropertyName = "Name" }));
        g.Selection.SelectAll();
        Paste(g, "1");
        Assert.Equal(KumikoStrings.Default.TooManyCells, _pasting!.CancelReason);
        Assert.Equal("N00", g.Items[0].Name);
    }

    [Fact]
    public void RowsThatCannotBeSelected_AndTheSelectionColumn_ArePassedOver()
    {
        var g = Grid(4, KumikoSelectionUnit.Cell, x => x.Selection.CanSelectItem = item => item != x.Items[1]);
        g.Source.SetColumns(new[] { g.Name, new KumikoSelectionColumn { FreezeMode = ColumnFreezeMode.None }, g.City });
        g.Selection.SelectCell(0, 0);
        Paste(g, "a\tA\nb\tB");
        Assert.Equal("a/20/A N01/21/Rome b/22/B", Show(g, 3));
    }

    [Fact]
    public void TheCopiedCells_PasteBackElsewhere()
    {
        var g = Grid(6, KumikoSelectionUnit.Cell, x => x.Items[0].Name = "two\nlines \"quoted\"");
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 2) });
        g.Key(KumikoKey.C, InputModifiers.Control);
        g.Selection.SelectCell(4, 0);
        g.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal((g.Items[0].Name, g.Items[0].Age, g.Items[0].City), (g.Items[4].Name, g.Items[4].Age, g.Items[4].City));
        Assert.Equal(("N01", 21, "Rome"), (g.Items[5].Name, g.Items[5].Age, g.Items[5].City));
    }

    // ── What is written ──

    [Fact]
    public void CellsThatCannotBeEdited_AreSkippedAndReported()
    {
        var g = Grid(2);
        g.Age.IsReadOnly = true;
        g.Edit.CellBeginEdit += (_, e) => e.Cancel = e.Column == g.City;
        int ended = 0;
        g.Edit.CellEndEdit += (_, _) => ended++;
        g.Select(0, 0);
        Paste(g, "a\t1\tB");
        Assert.Equal("a/20/Oslo", Show(g, 1));
        Assert.Equal(new[] { new KumikoCellInfo(g.Items[0], g.Age), new KumikoCellInfo(g.Items[0], g.City) }, _pasting!.SkippedCells);
        Assert.Equal(new[] { "Cell pasted" }, _said);
        Assert.Equal(0, ended);
    }

    [Fact]
    public void ARefusedValue_StopsThePaste_AndItsEditorShowsWhy()
    {
        var g = Grid(3);
        var failed = new List<CellValidationEventArgs>();
        g.Edit.ValidationFailed += (_, e) => failed.Add(e);
        g.Select(0, 0);
        Assert.True(Paste(g, "a\t1\nb\tlots"));
        Assert.Equal("N00/20/Oslo N01/21/Rome", Show(g, 2));
        Assert.Equal(KumikoStrings.Default.EnterNumber, Assert.Single(failed).Message);
        Assert.Equal((1, 1, "lots"), (failed[0].RowIndex, failed[0].ColumnIndex, failed[0].Value));
        Assert.Null(_pasted);

        Assert.True(g.Edit.IsCellBeingEdited(1, 1));
        Assert.Equal(KumikoStrings.Default.EnterNumber, g.Edit.CurrentValidation?.ErrorMessage);
        g.Key(KumikoKey.Escape);
        Assert.Equal(21, g.Items[1].Age);
    }

    [Fact]
    public void ARefusedText_IsInTheEditorToCorrect()
    {
        var g = Grid(3);
        g.Edit.CellValidator = (_, _, value) => value is "bad" ? CellValidationResult.Error("no") : CellValidationResult.Valid;
        g.Select(0, 0);
        Paste(g, "bad");
        Assert.Equal("bad", ((DrawnTextBox)g.Edit.ActiveEditor!).Text);
        Assert.Equal("no", g.Edit.CurrentValidation?.ErrorMessage);
        g.Type('!');
        Assert.Null(g.Edit.CurrentValidation);
        g.Key(KumikoKey.Enter);
        Assert.Equal("bad!", g.Items[0].Name);
    }

    [Fact]
    public void SkipInvalid_WritesTheRest()
    {
        var g = Grid(3);
        g.Input.PasteErrorBehavior = KumikoPasteErrorBehavior.SkipInvalid;
        g.Select(0, 0);
        Paste(g, "a\tx\nb\t2");
        Assert.Equal("a/20/Oslo b/2/Rome", Show(g, 2));
        Assert.Same(g.Items[0], Assert.Single(_pasted!.InvalidCells).DataItem);
        Assert.Equal(3, _pasted.Changes.Count);
        Assert.Equal(new[] { "3 cells pasted" }, _said);
        Assert.False(g.Edit.IsEditing);
    }

    [Fact]
    public void AHandler_CanChangeValues_LeaveCellsOut_AndCancel()
    {
        var g = Grid(3);
        bool cancel = false;
        g.Input.CellsPasting += (_, e) =>
        {
            e.Cancel = cancel;
            Assert.Equal(("a", "a", "N00", (string?)null), (e.Cells[0].Text, e.Cells[0].Value, e.Cells[0].OldValue, e.Cells[0].Error));
            Assert.NotNull(e.Cells[1].Error);
            e.Cells[1].Value = "42"; // converted like the pasted text
            e.Cells[2].Skip = true;
        };
        g.Select(0, 0);
        Paste(g, "a\tx\tB");
        Assert.Equal("a/42/Oslo", Show(g, 1));

        g.Items[0].Name = "N00";
        cancel = true;
        _pasted = null;
        Paste(g, "a\tx\tB");
        Assert.Equal("N00/42/Oslo", Show(g, 1));
        Assert.Null(_pasted);
    }

    [Fact]
    public void AHandlersValue_IsValidatedToo()
    {
        var g = Grid(3);
        g.Input.CellsPasting += (_, e) => e.Cells[0].Value = "x";
        g.Select(0, 1);
        Paste(g, "5");
        Assert.Equal(20, g.Items[0].Age);
    }

    private sealed class Period : System.ComponentModel.IDataErrorInfo
    {
        public int From { get; set; } = 1;
        public int To { get; set; } = 2;
        public string Error => "";
        public string this[string name] => From > To ? "The period ends before it starts" : "";
    }

    private InputGrid PeriodGrid(out List<Period> periods, KumikoPasteErrorBehavior behavior)
    {
        var g = Grid();
        g.Input.PasteErrorBehavior = behavior;
        periods = new List<Period> { new(), new() };
        g.Source.SetColumns(new[] { new KumikoColumn { PropertyName = "From" }, new KumikoColumn { PropertyName = "To" } });
        g.Source.SetItems(periods);
        g.Select(0, 0);
        return g;
    }

    [Fact]
    public void TheItems_ValidateThemselves_WithAllValuesInPlace()
    {
        var g = PeriodGrid(out var periods, KumikoPasteErrorBehavior.AbortAll);
        Paste(g, "5\t9\n6\t8"); // From alone would be past the old To
        Assert.Equal((5, 9, 6, 8), (periods[0].From, periods[0].To, periods[1].From, periods[1].To));

        Paste(g, "1\t2\n4\t3");
        Assert.Equal((5, 9, 6, 8), (periods[0].From, periods[0].To, periods[1].From, periods[1].To));
    }

    [Fact]
    public void AnItemThatRefusesItsValues_GetsTheOldOnesBack_WhileOthersAreWritten()
    {
        var g = PeriodGrid(out var periods, KumikoPasteErrorBehavior.SkipInvalid);
        Paste(g, "4\t3\n6\t8");
        Assert.Equal((1, 2, 6, 8), (periods[0].From, periods[0].To, periods[1].From, periods[1].To));
        Assert.Equal(2, _pasted!.InvalidCells.Count);
        Assert.Equal(2, _pasted.Changes.Count);
    }

    [Fact]
    public void APaste_IsOneViewChange_AndReportsEachCell()
    {
        var g = Grid(6);
        var changed = new List<string>();
        g.Edit.CellValueChanged += (_, e) => changed.Add($"{e.RowIndex},{e.ColumnIndex} {e.OldValue}>{e.NewValue}");
        g.Select(1, 0);
        int views = 0;
        g.Source.ViewChanged += (_, _) => views++;
        Paste(g, "a\t21\nb\t5");
        Assert.Equal(1, views);
        Assert.Equal(new[] { "1,0 N01>a", "2,0 N02>b", "2,1 22>5" }, changed); // 21 was there already
        Assert.Equal(3, _pasted!.Changes.Count);
    }

    [Fact]
    public void EmptyText_ClearsWhatCanBeEmpty()
    {
        var g = Grid(2);
        g.Select(0, 0);
        Paste(g, "\t5\r\n");
        Assert.Equal("/5/Oslo", Show(g, 1));
    }

    private sealed class Task1 { public int Owner { get; set; } }

    [Fact]
    public void AChoiceColumn_TakesTheLabelOrTheValue()
    {
        var g = Grid();
        var items = new List<Task1> { new(), new(), new() };
        g.Source.SetColumns(new[]
        {
            new KumikoColumn
            {
                PropertyName = "Owner", ColumnType = KumikoColumnType.ComboBox, EditorItems = new[] { (1, "Ann"), (2, "Bob") },
                EditorDisplaySelector = o => (((int, string))o).Item2, EditorValueSelector = o => (((int, string))o).Item1,
            },
        });
        g.Source.SetItems(items);
        g.Input.PasteErrorBehavior = KumikoPasteErrorBehavior.SkipInvalid;
        g.Select(0, 0);
        Paste(g, "bob\n1\n7");
        Assert.Equal(new[] { 2, 1, 0 }, items.Select(i => i.Owner));
    }

    // ── A clipboard that answers later ──

    [Fact]
    public void ALateClipboard_PastesWhenNothingChanged()
    {
        var g = Grid();
        var answer = new TaskCompletionSource<string?>();
        _clipboard.Read = () => answer.Task;
        g.Select(0, 0);
        Assert.True(g.Key(KumikoKey.V, InputModifiers.Control).Handled);
        Assert.Equal("N00", g.Items[0].Name);
        answer.SetResult("late");
        Assert.Equal("late", g.Items[0].Name);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("sort")]
    [InlineData("edit")]
    [InlineData("again")]
    [InlineData("readonly")]
    public void ALateClipboard_IsIgnored_WhenSomethingChangedMeanwhile(string what)
    {
        var g = Grid();
        var answer = new TaskCompletionSource<string?>();
        _clipboard.Read = () => answer.Task;
        g.Select(0, 0);
        g.Key(KumikoKey.V, InputModifiers.Control);
        switch (what)
        {
            case "move": g.Key(KumikoKey.Down); break;
            case "sort": g.Source.SetSort(g.Name, KumikoSortDirection.Descending); break;
            case "edit": g.Key(KumikoKey.F2); break;
            case "readonly": g.Edit.IsReadOnly = true; break;
            case "again":
                _clipboard.Read = () => Task.FromResult<string?>("second");
                g.Key(KumikoKey.V, InputModifiers.Control);
                break;
        }
        answer.SetResult("late");
        Assert.DoesNotContain(g.Items, item => item.Name == "late");
    }

    [Fact]
    public async Task ACanceledPaste_PastesNothing_EvenWhenTheClipboardAnswers()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var g = Grid();
        var answer = new TaskCompletionSource<string?>();
        _clipboard.Read = () => answer.Task;
        g.Select(0, 0);
        using var cancellation = new CancellationTokenSource();
        var paste = g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source, cancellation.Token);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => paste);
        answer.SetResult("late");

        Assert.DoesNotContain(g.Items, item => item.Name == "late");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source, cancellation.Token));
    }

    [Fact]
    public void ALateFailure_PastesNothing()
    {
        var g = Grid();
        var answer = new TaskCompletionSource<string?>();
        _clipboard.Read = () => answer.Task;
        g.Select(0, 0);
        var paste = g.Input.PasteAsync(g.Scroll, g.Selection, g.Style, g.Source);
        answer.SetException(new InvalidOperationException());
        Assert.False(paste.Result);
    }
}
