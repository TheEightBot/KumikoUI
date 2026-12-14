using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Ctrl+C, and the Delete key, when cells are selected (#336).</summary>
public class CellSelectionCopyTests
{
    private sealed class TextClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private static (InputGrid Grid, TextClipboard Clipboard) Grid(KumikoSelectionUnit unit = KumikoSelectionUnit.Cell)
    {
        var clipboard = new TextClipboard();
        var g = new InputGrid(6, configure: x =>
        {
            x.Selection.Unit = unit;
            x.Input.Clipboard = clipboard;
        });
        return (g, clipboard);
    }

    private static string? Copy(InputGrid g, TextClipboard clipboard)
    {
        clipboard.Text = null;
        g.Key(KumikoKey.C, InputModifiers.Control);
        return clipboard.Text;
    }

    [Fact]
    public void OneRange_IsCopiedInDisplayOrder()
    {
        var (g, clipboard) = Grid();
        g.Score.FreezeMode = ColumnFreezeMode.Left; // Score Name Age ...
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(1, 2, 0, 1) });
        Assert.Equal("10\tN01\r\n20\tN02\r\n", Copy(g, clipboard));

        g.Input.CopyIncludesHeaders = true;
        Assert.Equal("Score\tName\r\n10\tN01\r\n20\tN02\r\n", Copy(g, clipboard));
    }

    [Fact]
    public void RangesOverTheSameColumns_OrTheSameRows_AreJoined()
    {
        var (g, clipboard) = Grid();
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(4, 4, 0, 1), new KumikoCellRange(1, 1, 0, 1) });
        Assert.Equal("N01\t21\r\nN04\t24\r\n", Copy(g, clipboard));
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(1, 2, 4, 4), new KumikoCellRange(1, 2, 0, 0) });
        Assert.Equal("N01\t10\r\nN02\t20\r\n", Copy(g, clipboard));
    }

    [Fact]
    public void OtherRanges_CopyTheActiveOne()
    {
        var (g, clipboard) = Grid();
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 3, 2, 3), new KumikoCellRange(1, 2, 0, 0) });
        Assert.Equal("N01\r\nN02\r\n", Copy(g, clipboard));
    }

    [Fact]
    public void GroupRows_UnselectableRows_AndTheCheckBoxes_AreLeftOut()
    {
        var (g, clipboard) = Grid();
        g.Source.SetColumns(new KumikoColumn[] { new KumikoSelectionColumn(), g.Name, g.City });
        g.Source.AddGroupDescription(new GroupDescription("City"));
        g.Selection.CanSelectItem = item => item != g.Items[2];
        g.Selection.SelectAll();
        Assert.Equal("N00\tOslo\r\nN04\tOslo\r\nN01\tRome\r\nN03\tRome\r\nN05\tRome\r\n", Copy(g, clipboard));

        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 9, 0, 0) });
        Assert.Null(Copy(g, clipboard)); // only check boxes
    }

    [Fact]
    public void WithNothingSelected_TheKeyIsLeftToThePage()
    {
        var (g, _) = Grid();
        Assert.False(g.Key(KumikoKey.C, InputModifiers.Control).Handled);
    }

    [Fact]
    public void TheDeleteKey_DeletesRows_OnlyWhenWholeRowsAreSelected()
    {
        var (g, _) = Grid(KumikoSelectionUnit.RowOrCell);
        g.Input.AllowDeleting = true;
        g.Input.AllowCellClearing = false; // CellClearingTests
        g.Selection.SelectRows(1, 1, add: false);
        g.Selection.AddRange(new KumikoCellRange(3, 3, 0, 0));
        Assert.False(g.Key(KumikoKey.Delete).Handled);

        g.Selection.SelectRows(1, 2, add: false);
        Assert.True(g.Key(KumikoKey.Delete).Handled);
        Assert.Equal(4, g.Items.Count);

        g.Selection.Unit = KumikoSelectionUnit.Cell;
        g.Selection.SelectAll();
        Assert.False(g.Key(KumikoKey.Delete).Handled);
        Assert.Equal(4, g.Items.Count);
    }

    [Fact]
    public void TheRowMenu_CopiesTheCells_AndSaysHowMany()
    {
        var (g, clipboard) = Grid();
        var said = new List<string>();
        g.Input.AnnouncementRequested += said.Add;
        g.Input.IsRowMenuEnabled = true;
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 1) });
        g.Selection.CurrentCell = new CellPosition(0, 0);
        g.Key(KumikoKey.ContextMenu);
        g.Key(KumikoKey.Enter); // Copy is the first item

        Assert.Equal("N00\t20\r\nN01\t21\r\n", clipboard.Text);
        Assert.Contains("4 cells copied", said);
    }

    [Fact]
    public void ADrag_AndSelectAll_AreAnnouncedOnce()
    {
        var (g, _) = Grid();
        var said = new List<string>();
        g.Input.AnnouncementRequested += said.Add;
        g.Press(50, g.RowY(0));
        g.Move(150, g.RowY(1));
        g.Move(150, g.RowY(2));
        g.Release(150, g.RowY(2));
        g.Key(KumikoKey.A, InputModifiers.Control);
        Assert.Equal(new[] { "6 cells selected", "30 cells selected" }, said);
    }
}
