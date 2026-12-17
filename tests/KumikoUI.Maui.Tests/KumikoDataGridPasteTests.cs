using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's paste surface (#350).</summary>
public class KumikoDataGridPasteTests
{
    private sealed class Row { public string Name { get; set; } = "old"; public int Age { get; set; } }

    private sealed class FakeClipboard(string text) : IKumikoClipboard
    {
        public bool TrySetText(string value) => false;
        public Task<string?> GetTextAsync() => Task.FromResult<string?>(text);
    }

    [Fact]
    public async Task PasteAsync_WritesTheCells_AndRaisesTheEvents()
    {
        var rows = new List<Row> { new(), new() };
        var grid = new KumikoDataGrid { ItemsSource = rows, AnnounceChanges = false, Clipboard = new FakeClipboard("a\t1\nb\tx") };
        grid.Columns.Add(new KumikoColumn { PropertyName = "Name" });
        grid.Columns.Add(new KumikoColumn { PropertyName = "Age", ColumnType = KumikoColumnType.Numeric });
        int pasting = 0;
        KumikoCellsPastedEventArgs? pasted = null;
        grid.CellsPasting += (_, _) => pasting++;
        grid.CellsPasted += (_, e) => pasted = e;

        Assert.False(grid.AllowPasting);
        Assert.False(await grid.PasteAsync()); // no current cell
        grid.CurrentCell = new CellPosition(0, 0);
        Assert.False(await grid.PasteAsync()); // "x" is no number
        Assert.Equal("old", rows[0].Name);

        grid.PasteErrorBehavior = KumikoPasteErrorBehavior.SkipInvalid;
        grid.CurrentCell = new CellPosition(0, 0);
        Assert.True(await grid.PasteAsync());
        Assert.Equal(("a", 1, "b", 0), (rows[0].Name, rows[0].Age, rows[1].Name, rows[1].Age));
        Assert.Equal(2, pasting);
        Assert.Equal(3, pasted!.Changes.Count);
    }

    [Fact]
    public void AllowPasting_ReachesTheController()
    {
        var grid = new KumikoDataGrid { AllowPasting = true };
        Assert.True(grid.InputController.AllowPasting);
    }
}
