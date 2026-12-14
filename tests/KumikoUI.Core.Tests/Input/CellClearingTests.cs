using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Cutting and clearing the selected cells (#387).</summary>
public class CellClearingTests
{
    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool Accepts = true;
        public bool TrySetText(string text) { if (Accepts) Text = text; return Accepts; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private readonly FakeClipboard _clipboard = new();
    private readonly List<string> _said = new();
    private KumikoCellsClearingEventArgs? _clearing;
    private KumikoCellsClearedEventArgs? _cleared;

    private InputGrid Grid(KumikoSelectionUnit unit = KumikoSelectionUnit.Cell, int rows = 4) => new(rows, configure: g =>
    {
        g.Input.Clipboard = _clipboard;
        g.Selection.Unit = unit;
        g.Input.CellsClearing += (_, e) => _clearing = e;
        g.Input.CellsCleared += (_, e) => _cleared = e;
        g.Input.AnnouncementRequested += _said.Add;
    });

    private static string Show(InputGrid g, int rows) =>
        string.Join(" ", g.Items.Take(rows).Select(i => $"{i.Name}/{i.Age}/{i.City}"));

    private static bool Delete(InputGrid g) => g.Key(KumikoKey.Delete).Handled;
    private static bool Cut(InputGrid g) => g.Key(KumikoKey.X, InputModifiers.Control).Handled;

    [Fact]
    public void Delete_EmptiesTheSelectedCells_InOneChange()
    {
        var g = Grid();
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 1), new KumikoCellRange(1, 1, 1, 2) });
        int views = 0, values = 0;
        g.Source.ViewChanged += (_, _) => views++;
        g.Edit.CellValueChanged += (_, _) => values++;
        Assert.True(Delete(g));

        Assert.Equal("/0/Oslo /0/ N02/22/Oslo", Show(g, 3));
        Assert.Null(g.Items[0].Name);
        Assert.Equal((1, 5), (views, values));
        Assert.Equal(5, _cleared!.Changes.Count);
        Assert.Equal(new KumikoCellChange(g.Items[0], g.Name) { OldValue = "N00" }, _cleared.Changes[0]);
        Assert.False(_cleared.IsCut);
        Assert.Equal(new[] { "5 cells cleared" }, _said);
        Assert.Equal(2, g.Selection.SelectedRanges.Count);
    }

    [Fact]
    public void CommandBackspace_IsDelete_AndPlainBackspaceIsNot()
    {
        var g = Grid();
        g.Selection.SelectCell(0, 0);
        Assert.False(g.Key(KumikoKey.Backspace).Handled);
        Assert.Equal("N00", g.Items[0].Name);
        Assert.True(g.Key(KumikoKey.Backspace, InputModifiers.Meta).Handled);
        Assert.Null(g.Items[0].Name);
        Assert.Equal(new[] { "Cell cleared" }, _said);
    }

    [Fact]
    public void TheKeys_AreLeftToThePage_WhenNothingCanBeCleared()
    {
        var g = Grid(KumikoSelectionUnit.Row);
        g.Selection.SelectAll();
        Assert.False(Delete(g) || Cut(g));

        g = Grid();
        Assert.False(Delete(g) || Cut(g)); // nothing selected
        g.Selection.SelectCell(0, 0);
        g.Edit.IsReadOnly = true;
        Assert.False(Delete(g) || Cut(g));
        Assert.False(g.Input.ClearSelectedCells(g.Scroll, g.Selection, g.Style, g.Source));
        g.Edit.IsReadOnly = false;
        g.Input.AllowCellClearing = false;
        Assert.False(Delete(g) || Cut(g));
        Assert.Null(_clipboard.Text);
        Assert.Equal("N00", g.Items[0].Name);
        Assert.True(g.Input.ClearSelectedCells(g.Scroll, g.Selection, g.Style, g.Source));
        Assert.Null(g.Items[0].Name);
    }

    [Fact]
    public void InTheRowOrCellUnit_WholeRowsAreDeleted_AndOtherCellsCleared()
    {
        var g = Grid(KumikoSelectionUnit.RowOrCell);
        g.Input.AllowDeleting = true;
        g.Selection.SelectCell(0, 0);
        Delete(g);
        Assert.Equal((4, (string?)null), (g.Items.Count, g.Items[0].Name));
        g.Selection.SelectRows(0, 0, add: false);
        Delete(g);
        Assert.Equal((3, "N01"), (g.Items.Count, g.Items[0].Name));

        g.Input.AllowDeleting = false;
        g.Selection.SelectRows(0, 0, add: false);
        Delete(g);
        Assert.Equal((3, (string?)null, 0), (g.Items.Count, g.Items[0].Name, g.Items[0].Age));
    }

    [Fact]
    public void Cut_CopiesAndClears()
    {
        var g = Grid();
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 1) });
        Assert.True(Cut(g));
        Assert.Equal("N00\t20\r\nN01\t21\r\n", _clipboard.Text);
        Assert.Equal("/0/Oslo /0/Rome", Show(g, 2));
        Assert.True(_clearing!.IsCut && _cleared!.IsCut);
    }

    [Fact]
    public void Cut_ClearsOnlyWhatWasCopied()
    {
        var g = Grid();
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 2, 0, 1), new KumikoCellRange(1, 1, 2, 2) });
        Cut(g);
        Assert.Equal("Rome\r\n", _clipboard.Text);
        Assert.Equal("N00/20/Oslo N01/21/ N02/22/Oslo", Show(g, 3));
    }

    [Fact]
    public void Cut_ClearsNothing_WhenTheTextWasNotTaken()
    {
        var g = Grid();
        g.Selection.SelectCell(0, 0);
        _clipboard.Accepts = false;
        Cut(g);
        Assert.Equal("N00", g.Items[0].Name);
        Assert.Null(_clearing);
        g.Input.ClipboardCopyRequested += (_, e) => e.Handled = true;
        Cut(g);
        Assert.Null(g.Items[0].Name);
    }

    [Fact]
    public void Cut_ClearsNothing_WhenACopyHandlerMovedTheRows()
    {
        var g = Grid();
        g.Selection.SelectCell(0, 0);
        g.Input.ClipboardCopyRequested += (_, _) => g.Source.SetSort(g.Age, KumikoSortDirection.Descending);
        Assert.True(Cut(g));
        Assert.DoesNotContain(g.Items, item => item.Name == null);
        Assert.Null(_clearing);
    }

    [Fact]
    public void TheClearValueOfAColumn_IsConvertedAndWritten()
    {
        var g = Grid();
        g.Age.ClearValue = "18";
        g.City.ClearValue = "";
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 2) });
        Delete(g);
        Assert.Equal((null, 18, ""), ((string?)g.Items[0].Name, g.Items[0].Age, g.Items[0].City));
    }

    private sealed class Types
    {
        public bool Flag { get; set; } = true;
        public bool? Maybe { get; set; } = true;
        public DateTime When { get; set; } = new(2026, 1, 2);
        public DayOfWeek Day { get; set; } = DayOfWeek.Friday;
        public decimal? Price { get; set; } = 5m;
        public byte Small { get; set; } = 5;
        public Guid Id { get; set; } = Guid.NewGuid();
        public TimeOnly At { get; set; } = new(5, 0);
        public double Ratio { get; set; } = 0.5;
    }

    [Fact]
    public void EveryType_HasAnEmptyValue()
    {
        var g = Grid();
        var item = new Types();
        g.Source.SetColumns(typeof(Types).GetProperties().Select(p => new KumikoColumn { PropertyName = p.Name }));
        g.Source.SetItems(new[] { item });
        g.Selection.SelectAll();
        Delete(g);
        Assert.Equal(9, _cleared!.Changes.Count);
        Assert.Equal((false, null, default(DateTime), DayOfWeek.Sunday, null), (item.Flag, item.Maybe, item.When, item.Day, item.Price));
        Assert.Equal((0, Guid.Empty, default(TimeOnly), 0d), (item.Small, item.Id, item.At, item.Ratio));
    }

    [Fact]
    public void CellsWithoutADeclaredType_BecomeNull()
    {
        var g = Grid();
        var row = new Dictionary<string, object?> { ["Age"] = 5 };
        g.Source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Age", ValueAccessor = o => ((Dictionary<string, object?>)o)["Age"], ValueSetter = (o, v) => ((Dictionary<string, object?>)o)["Age"] = v },
        });
        g.Source.SetItems(new[] { row });
        g.Selection.SelectAll();
        Delete(g);
        Assert.Null(row["Age"]);
    }

    [Fact]
    public void CellsThatCannotBeEdited_KeepTheirValue_AndAreReported()
    {
        var g = Grid();
        g.Age.IsReadOnly = true;
        g.Edit.CellBeginEdit += (_, e) => e.Cancel = e.Column == g.City;
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 2) });
        Delete(g);
        Assert.Equal("/20/Oslo", Show(g, 1));
        Assert.Equal(2, _clearing!.SkippedCells.Count);
    }

    [Fact]
    public void AHandler_CanCancel_ChangeTheValue_OrLeaveACellOut()
    {
        var g = Grid();
        bool cancel = true;
        g.Input.CellsClearing += (_, e) =>
        {
            e.Cancel = cancel;
            e.Cells[0].Value = "none";
            e.Cells[1].Skip = true;
        };
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 1) });
        Delete(g);
        Assert.Equal("N00/20/Oslo", Show(g, 1));
        Assert.Null(_cleared);
        cancel = false;
        Delete(g);
        Assert.Equal("none/20/Oslo", Show(g, 1));
    }

    [Fact]
    public void ARequiredValue_StopsTheClearing_OrOnlyItsCell()
    {
        var g = Grid();
        g.Edit.CellValidator = (_, column, value) =>
            column == 0 && value is null ? CellValidationResult.Error("A name is required") : CellValidationResult.Valid;
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 1) });
        Delete(g);
        Assert.Equal("N00/20/Oslo", Show(g, 1));
        Assert.True(g.Edit.IsCellBeingEdited(0, 0));
        Assert.Equal("A name is required", g.Edit.CurrentValidation?.ErrorMessage);
        Assert.Equal("N00", ((DrawnTextBox)g.Edit.ActiveEditor!).Text);
        g.Key(KumikoKey.Escape);

        g.Input.PasteErrorBehavior = KumikoPasteErrorBehavior.SkipInvalid;
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 1) });
        Delete(g);
        Assert.Equal("N00/0/Oslo", Show(g, 1));
        Assert.Single(_cleared!.InvalidCells);
    }

    [Fact]
    public void WhileEditing_TheKeysBelongToTheEditor()
    {
        var g = Grid();
        g.Selection.SelectCell(0, 0);
        g.Key(KumikoKey.F2);
        g.Key(KumikoKey.Delete);
        Assert.Equal("N00", g.Items[0].Name);
        Assert.Null(_clearing);
        Assert.True(g.Edit.IsEditing);
    }

    [Fact]
    public void AnEnormousSelection_IsRefused()
    {
        var g = Grid(rows: 2_001);
        g.Source.SetColumns(Enumerable.Range(0, 500).Select(_ => new KumikoColumn { PropertyName = "Name" }));
        g.Selection.SelectAll();
        Assert.True(Delete(g));
        Assert.Equal(KumikoStrings.Default.TooManyCells, _clearing!.CancelReason);
        Assert.Equal("N00", g.Items[0].Name);
        Assert.Equal(KumikoStrings.Default.TooManyCells, _said[^1]);
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Cell, true, true)]
    [InlineData(KumikoSelectionUnit.Cell, false, false)]
    [InlineData(KumikoSelectionUnit.Row, true, false)]
    public void TheRowMenu_OffersCutAndClear_WhileCellsAreSelected(KumikoSelectionUnit unit, bool allow, bool expected)
    {
        var g = Grid(unit);
        g.Input.AllowCellClearing = allow;
        g.Input.IsRowMenuEnabled = true;
        g.Selection.HandleCellSelection(0, 0, false, false);
        g.Key(KumikoKey.ContextMenu);
        var keys = Assert.IsType<DrawnMenu>(g.Input.ActivePopup).Items.Select(i => i.Key).ToList();
        Assert.Equal(expected, keys.Contains(KumikoRowMenuItems.Cut) && keys.Contains(KumikoRowMenuItems.Clear));
        Assert.Equal(expected, keys.Contains(KumikoRowMenuItems.Cut) || keys.Contains(KumikoRowMenuItems.Clear));
    }
}
