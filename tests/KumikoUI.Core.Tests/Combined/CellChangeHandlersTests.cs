using KumikoUI.Core.Editing;
using KumikoUI.Core.Export;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>What handlers around a paste, cut or clear can rely on (#350, #387), and the copied text (#350).</summary>
public class CellChangeHandlersTests
{
    private sealed class SlowClipboard : IKumikoClipboard
    {
        public string? Text;
        public TaskCompletionSource<string?>? Pending;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Pending?.Task ?? Task.FromResult(Text);
    }

    private readonly SlowClipboard _clipboard = new();

    private InputGrid Grid()
    {
        var g = new InputGrid(6, configure: g =>
        {
            g.Input.Clipboard = _clipboard;
            g.Input.AllowPasting = true;
            g.Selection.Unit = KumikoSelectionUnit.Cell;
        });
        g.Edit.UndoStack.IsEnabled = true;
        return g;
    }

    private static void SelectCells(InputGrid g, int top, int bottom, int first, int last)
    {
        g.Select(top, first);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(top, bottom, first, last) });
    }

    // ── CellBeginEdit ──

    [Theory]
    [InlineData(KumikoKey.V)]
    [InlineData(KumikoKey.X)]
    [InlineData(KumikoKey.Delete)]
    public void CellBeginEdit_HasTheItem(KumikoKey key)
    {
        var g = Grid();
        _clipboard.Text = "a";
        var items = new List<object?>();
        g.Edit.CellBeginEdit += (_, e) => items.Add(e.DataItem);
        SelectCells(g, 0, 1, 0, 0);
        g.Key(key, key == KumikoKey.Delete ? InputModifiers.None : InputModifiers.Control);
        Assert.Equal(g.Items.Take(2), items);
    }

    // ── A handler that edits the items itself ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChangeOfTheHandlerToATargetCell_SurvivesARollback_AndIsWhatUndoRestores(bool clear)
    {
        var g = Grid();
        void Touch() { g.Items[0].Name = "handler"; }
        g.Input.CellsPasting += (_, _) => Touch();
        g.Input.CellsClearing += (_, _) => Touch();
        // The items are checked after the write: the second row is refused then, so everything is taken back
        bool refuse = true;
        g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
        g.Edit.RowValidating += (_, e) =>
        {
            if (refuse && ReferenceEquals(e.DataItem, g.Items[1])) e.Result = CellValidationResult.Error("no");
        };

        Change();
        Assert.Equal(("handler", "N01"), (g.Items[0].Name, g.Items[1].Name));
        Assert.False(g.Edit.UndoStack.CanUndo);

        refuse = false;
        g.Edit.CancelEdit();
        g.Edit.CancelRowEdit(g.Source);
        KumikoCellChange? change = null;
        g.Input.CellsPasted += (_, e) => change = e.Changes[0];
        g.Input.CellsCleared += (_, e) => change = e.Changes[0];
        Change();
        Assert.Equal("handler", change!.Value.OldValue);
        Assert.NotEqual("handler", g.Items[0].Name);
        g.Edit.UndoStack.Undo();
        Assert.Equal(("handler", "N01"), (g.Items[0].Name, g.Items[1].Name));

        void Change()
        {
            SelectCells(g, 0, 1, 0, 0);
            _clipboard.Text = "a\nb";
            g.Key(clear ? KumikoKey.Delete : KumikoKey.V, clear ? InputModifiers.None : InputModifiers.Control);
        }
    }

    // ── Exceptions ──

    private sealed class Queue : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback, object?)> _work = new();
        public override void Post(SendOrPostCallback d, object? state) => _work.Enqueue((d, state));
        public void Run() { while (_work.TryDequeue(out var w)) w.Item1(w.Item2); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnExceptionOfAHandler_ReachesTheUiThread_WhenTheClipboardAnswersLater(bool before)
    {
        var old = SynchronizationContext.Current;
        var ui = new Queue();
        SynchronizationContext.SetSynchronizationContext(ui);
        try
        {
            var g = Grid();
            if (before) g.Input.CellsPasting += (_, _) => throw new FormatException("mine");
            else g.Input.CellsPasted += (_, _) => throw new FormatException("mine");
            SelectCells(g, 0, 0, 0, 0);
            _clipboard.Pending = new TaskCompletionSource<string?>();
            Assert.True(g.Key(KumikoKey.V, InputModifiers.Control).Handled);
            _clipboard.Pending.SetResult("a");
            Assert.Equal("mine", Assert.Throws<FormatException>(ui.Run).Message);
        }
        finally { SynchronizationContext.SetSynchronizationContext(old); }
    }

    // ── A clipboard that says later whether it took the text ──

    private sealed class ConfirmingClipboard : IKumikoClipboard
    {
        public readonly TaskCompletionSource<bool> Taken = new();
        public bool TrySetText(string text) => true; // all it knows at once
        public Task<bool> SetTextAsync(string text) => Taken.Task;
        public Task<string?> GetTextAsync() => Task.FromResult<string?>(null);
    }

    [Theory]
    [InlineData("taken", "")]
    [InlineData("refused", "N00")]
    [InlineData("failed", "N00")]
    [InlineData("moved", "N00")]
    [InlineData("changed", "new")]
    public void ACut_EmptiesTheCells_OnlyWhenTheClipboardHasTheText(string how, string expected)
    {
        var old = SynchronizationContext.Current;
        var ui = new Queue();
        SynchronizationContext.SetSynchronizationContext(ui);
        try
        {
            var g = Grid();
            var clipboard = new ConfirmingClipboard();
            g.Input.Clipboard = clipboard;
            SelectCells(g, 0, 0, 0, 0);
            Assert.True(g.Key(KumikoKey.X, InputModifiers.Control).Handled);
            Assert.Equal("N00", g.Items[0].Name);

            if (how == "moved") g.Select(3, 0);
            if (how == "changed") g.Items[0].Name = "new"; // not what the clipboard holds
            if (how == "failed") clipboard.Taken.SetException(new UnauthorizedAccessException());
            else clipboard.Taken.SetResult(how != "refused");
            ui.Run();
            Assert.Equal(expected, g.Items[0].Name ?? "");
        }
        finally { SynchronizationContext.SetSynchronizationContext(old); }
    }

    [Fact]
    public void ACopyHandlerThatChangesACell_KeepsIt()
    {
        var g = Grid();
        g.Input.ClipboardCopyRequested += (_, _) => g.Items[0].Name = "handler";
        SelectCells(g, 0, 1, 0, 0);
        g.Key(KumikoKey.X, InputModifiers.Control);
        Assert.Equal(("handler", null), (g.Items[0].Name, g.Items[1].Name));
    }

    // ── Formulas in copied text ──

    [Fact]
    public void CopiedText_GuardsFormulas_OnlyWhenAskedTo_AndComesBackUnchanged()
    {
        var g = Grid();
        g.Items[0].Name = "=1+1";
        g.Items[0].Age = -5;
        g.Items[0].City = "\t@x";
        SelectCells(g, 0, 0, 0, 2);
        g.Key(KumikoKey.C, InputModifiers.Control);
        Assert.Equal("=1+1\t-5\t\"\t@x\"\r\n", _clipboard.Text);

        g.Input.CopyFormulaInjection = KumikoFormulaInjection.Prefix;
        g.Key(KumikoKey.C, InputModifiers.Control);
        Assert.Equal("'=1+1\t-5\t\"'\t@x\"\r\n", _clipboard.Text); // numbers are never altered

        SelectCells(g, 1, 1, 0, 2);
        g.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal(("=1+1", -5, "\t@x"), (g.Items[1].Name, g.Items[1].Age, g.Items[1].City));
        SelectCells(g, 0, 0, 0, 0);
        g.Key(KumikoKey.C, InputModifiers.Control);
        SelectCells(g, 2, 2, 2, 2);
        g.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal("=1+1", g.Items[2].City);
    }
}
