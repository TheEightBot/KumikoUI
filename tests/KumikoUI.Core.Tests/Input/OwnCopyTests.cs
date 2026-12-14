using System.Globalization;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// Copying, cutting and pasting within one grid loses nothing (#350, #387): the clipboard holds display text, the grid
/// keeps the values that go with it.
/// </summary>
public class OwnCopyTests
{
    private sealed class Order
    {
        public decimal Price { get; set; } = 1234.5678m;
        public double Share { get; set; } = 0.12345;
        public double Weight { get; set; } = 98765.4321;
        public DateTime Due { get; set; } = new(2026, 3, 4, 17, 45, 12, 345);
        public string? Note { get; set; } = "note";
        public string Country { get; set; } = "NO";
        public int Count { get; set; } = 7;
        public Version? Build { get; set; } = new(1, 2);
    }

    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private sealed class Grid
    {
        public readonly Order[] Orders = { new(), new(), new() };
        public readonly KumikoSource Source = new() { Culture = CultureInfo.GetCultureInfo("en-US") };
        public readonly KumikoSelectionModel Selection;
        public readonly EditSession Edit = new();
        public readonly FakeClipboard Clipboard = new();
        public readonly KumikoInputController Input;
        public readonly ScrollState Scroll = new() { ViewportWidth = 900, ViewportHeight = 400 };
        public readonly KumikoStyle Style = new();

        public Grid(params KumikoColumn[] columns)
        {
            Source.SetColumns(columns);
            Source.SetItems(Orders);
            Selection = new KumikoSelectionModel(Source) { Unit = KumikoSelectionUnit.Cell };
            Edit.Style = Style;
            Input = new KumikoInputController { Clipboard = Clipboard, EditSession = Edit };
        }

        public void Select(int top, int bottom, int first, int last)
        {
            Selection.CurrentCell = new CellPosition(top, first);
            Selection.SetSelectedRanges(new[] { new KumikoCellRange(top, bottom, first, last) });
        }

        public bool Copy() => Input.CopySelection(Selection, Source);
        public bool Cut() => Input.CutSelection(Scroll, Selection, Style, Source);
        public bool Paste() => Input.PasteAsync(Scroll, Selection, Style, Source).Result;
    }

    private static KumikoColumn Col(string name, string? format = null, KumikoColumnType type = KumikoColumnType.Numeric) =>
        new() { Header = name, PropertyName = name, Format = format, ColumnType = type };

    private static KumikoColumn[] Formatted() => new[]
    {
        Col("Price", "C2"), Col("Share", "P1"), Col("Weight", "N0"), Col("Due", "d", KumikoColumnType.Date),
        Col("Note", null, KumikoColumnType.Text), Col("Count"),
    };

    [Fact]
    public void ACut_ThenAPaste_RestoresTheExactValues()
    {
        var g = new Grid(Formatted());
        g.Select(0, 1, 0, 5);
        Assert.True(g.Cut());
        Assert.Equal((0m, 0d, 0d, default(DateTime), null, 0), Values(g.Orders[0]));

        Assert.True(g.Paste());
        foreach (var order in g.Orders) Assert.Equal(Values(new Order()), Values(order));

        static (decimal, double, double, DateTime, string?, int) Values(Order o) => (o.Price, o.Share, o.Weight, o.Due, o.Note, o.Count);
    }

    [Fact]
    public void ACopiedValue_FillsARange_AndGoesToAColumnOfAnotherFormat()
    {
        var g = new Grid(Formatted());
        g.Orders[0].Weight = 12.5;
        g.Select(0, 0, 2, 2);
        g.Copy();
        g.Select(0, 2, 1, 2);
        Assert.True(g.Paste());
        Assert.All(g.Orders, o => Assert.Equal((12.5, 12.5), (o.Share, o.Weight)));
    }

    [Fact]
    public void ATextColumn_GetsTheTextThatWasShown()
    {
        var g = new Grid(Formatted());
        g.Select(0, 0, 3, 3);
        g.Copy();
        g.Select(1, 1, 4, 4);
        g.Paste();
        Assert.Equal("3/4/2026", g.Orders[1].Note);

        g.Select(0, 0, 2, 2); // 98,765 is a whole number, the value is not
        g.Copy();
        g.Select(1, 1, 5, 5);
        g.Paste();
        Assert.Equal(98765, g.Orders[1].Count);
    }

    [Fact]
    public void OtherText_IsParsed_EvenAfterACopy()
    {
        var g = new Grid(Formatted());
        g.Select(0, 0, 0, 1);
        g.Copy();
        g.Clipboard.Text = "5\t0.5";
        g.Select(1, 1, 0, 1);
        g.Paste();
        Assert.Equal((5m, 0.5), (g.Orders[1].Price, g.Orders[1].Share));
    }

    [Fact]
    public void AClipboardThatRewritesLineEnds_StillHoldsTheOwnCopy()
    {
        var g = new Grid(Formatted());
        g.Select(0, 1, 2, 2);
        g.Copy();
        g.Clipboard.Text = g.Clipboard.Text!.Replace("\r\n", "\n");
        g.Orders[0].Weight = g.Orders[1].Weight = 0;
        g.Paste();
        Assert.Equal(98765.4321, g.Orders[1].Weight);
    }

    [Theory]
    [InlineData("en-US", "C2", "$1,234.50", 1234.5)]
    [InlineData("en-US", "C2", "-$1,234.50", -1234.5)]
    [InlineData("en-US", "C2", "($1,234.50)", -1234.5)]
    [InlineData("de-DE", "C2", "1.234,50 €", 1234.5)]
    [InlineData("fr-FR", "C2", "-1 234,50 €", -1234.5)]
    [InlineData("en-US", "{0:C2}", "$7", 7)]
    [InlineData("en-US", "P1", "12.3%", 0.123)]
    [InlineData("de-DE", "P1", "-12,3 %", -0.123)]
    [InlineData("en-US", "0.0%", "12.3%", 0.123)]
    [InlineData("en-US", "{0:N1} kg", "1,250.5 kg", 1250.5)]
    public void CurrencyAndPercentText_IsReadAsTheColumnWritesIt(string culture, string format, string text, double expected)
    {
        var g = new Grid(Col("Price", format), Col("Weight", format));
        g.Source.Culture = CultureInfo.GetCultureInfo(culture);
        g.Clipboard.Text = $"{text}\t{text}";
        g.Select(0, 0, 0, 1);
        Assert.True(g.Paste());
        Assert.Equal(((decimal)expected, expected), (g.Orders[0].Price, g.Orders[0].Weight));
    }

    [Fact]
    public void ACurrencySymbol_IsRefusedWhereTheColumnHasNone()
    {
        var g = new Grid(Col("Weight", "N0"));
        g.Clipboard.Text = "$5";
        g.Select(0, 0, 0, 0);
        Assert.False(g.Paste());
        g.Edit.CancelEdit();
        g.Clipboard.Text = "5%";
        Assert.False(g.Paste());
    }

    [Fact]
    public void ACut_LeavesACellAlone_WhoseValueAPasteWouldRefuse()
    {
        var g = new Grid(Formatted());
        g.Orders[0].Count = -1; // not valid any more, but there
        g.Edit.CellValidator = (_, column, value) =>
            column == 5 && value is < 0 ? CellValidationResult.Error("no") : CellValidationResult.Valid;
        KumikoCellsClearingEventArgs? clearing = null;
        g.Input.CellsClearing += (_, e) => clearing = e;
        g.Select(0, 1, 4, 5);
        Assert.True(g.Cut());

        Assert.Equal((null, -1), (g.Orders[0].Note, g.Orders[0].Count));
        Assert.Equal((null, 0), (g.Orders[1].Note, g.Orders[1].Count));
        Assert.Same(g.Orders[0], Assert.Single(clearing!.SkippedCells).DataItem);

        g.Select(0, 0, 5, 5);
        Assert.True(g.Input.ClearSelectedCells(g.Scroll, g.Selection, g.Style, g.Source)); // a clear has no such rule
        Assert.Equal(0, g.Orders[0].Count);
    }

    [Fact]
    public void AValueWithoutATextForm_ComesBackToo()
    {
        var g = new Grid(Col("Build", null, KumikoColumnType.Text));
        g.Select(0, 0, 0, 0);
        Assert.True(g.Cut());
        Assert.Null(g.Orders[0].Build);
        Assert.True(g.Paste());
        Assert.Equal(new Version(1, 2), g.Orders[0].Build);
    }

    [Fact]
    public void AChoice_KeepsItsValue_AndIsMappedByLabelInAnotherColumn()
    {
        var country = Col("Country", null, KumikoColumnType.ComboBox);
        country.EditorItems = new object[] { "SE" }; // NO is no longer offered
        var g = new Grid(country, Col("Note", null, KumikoColumnType.Text));
        g.Select(0, 0, 0, 0);
        Assert.True(g.Cut());
        Assert.True(g.Paste());
        Assert.Equal("NO", g.Orders[0].Country);

        g.Orders[0].Note = "se";
        g.Select(0, 0, 1, 1);
        g.Copy();
        g.Select(1, 1, 0, 0);
        Assert.True(g.Paste());
        Assert.Equal("SE", g.Orders[1].Country);
    }

    // ── The header line ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheHeaderLineOfTheOwnCopy_IsNotPasted(bool cut)
    {
        var g = new Grid(Formatted());
        g.Input.CopyIncludesHeaders = true;
        g.Orders[2].Count = 99;
        g.Select(0, 1, 4, 5);
        Assert.True(cut ? g.Cut() : g.Copy());
        Assert.StartsWith("Note\tCount", g.Clipboard.Text);
        Assert.True(g.Paste());
        Assert.Equal(new[] { ("note", 7), ("note", 7), ("note", 99) }, g.Orders.Select(o => (o.Note!, o.Count)));
    }

    [Fact]
    public void TheHeaderLineOfOtherText_IsData()
    {
        var g = new Grid(Col("Note", null, KumikoColumnType.Text));
        g.Input.CopyIncludesHeaders = true;
        g.Select(0, 0, 0, 0);
        g.Copy();
        g.Clipboard.Text = "Note\r\nother\r\n";
        g.Paste();
        Assert.Equal(new[] { "Note", "other" }, g.Orders.Take(2).Select(o => o.Note));
    }
}
