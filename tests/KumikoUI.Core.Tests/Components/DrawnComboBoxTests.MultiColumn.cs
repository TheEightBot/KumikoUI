using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;
using static KumikoUI.Core.Tests.Components.ComponentInput;

namespace KumikoUI.Core.Tests.Components;

/// <summary>
/// The multi-column drop-down (#377): a header row and one cell per column per item, the drop-down's width, typing
/// that matches every searchable column, the header row that is never picked, the "No matches" row, free text, and
/// what a screen reader hears.
/// </summary>
public partial class DrawnComboBoxTests
{
    private sealed record Customer(string Code, string Name, string City, int Id);

    private static readonly Customer[] Customers =
    {
        new("ACME-001", "Acme Corp", "Seattle", 1),
        new("GLOB-002", "Globex", "Springfield", 2),
        new("INIT-003", "Initech", "Austin", 3),
    };

    // Box (0,0)-(200,30): Code 80 + Name (shares the rest, counts 80) + City 100 = 260 wide; the header row is 30..58
    private static DrawnComboBox Lookup(bool filterable = false)
    {
        var combo = new DrawnComboBox
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            DisplaySelector = o => ((Customer)o).Name,
            ValueSelector = o => ((Customer)o).Id,
            IsFilterable = filterable,
        };
        combo.DropdownColumns.Add(new DrawnComboBoxColumn { Header = "Code", Selector = o => ((Customer)o).Code, Width = 80 });
        combo.DropdownColumns.Add(new DrawnComboBoxColumn { Header = "Name", Width = 0 });
        combo.DropdownColumns.Add(new DrawnComboBoxColumn { Header = "City", Selector = o => ((Customer)o).City, Width = 100, IsSearchable = false });
        combo.SetItemsFromSource(Customers);
        return combo;
    }

    private static float LookupRowY(int i) => 30 + ItemH + i * ItemH + ItemH / 2;

    [Fact]
    public void Columns_ReadEachItemsTextsOnce_BySelectorPathOrDisplayText()
    {
        var combo = Lookup();

        Assert.Equal(new[] { "ACME-001", "Acme Corp", "Seattle" }, combo.Items[0].ColumnTexts);
        Assert.Equal("Globex", combo.Items[1].DisplayText);
        Assert.Equal(2, combo.Items[1].Value);

        // A member path resolves through the accessor registry
        var byPath = new DrawnComboBox { DisplayMemberPath = "Name" };
        byPath.DropdownColumns.Add(new DrawnComboBoxColumn { MemberPath = "Code" });
        byPath.DropdownColumns.Add(new DrawnComboBoxColumn { MemberPath = "Id" });
        byPath.SetItemsFromSource(Customers);
        Assert.Equal(new[] { "INIT-003", "3" }, byPath.Items[2].ColumnTexts);

        // Without columns, an item has none
        Assert.Empty(Combo().Items[0].ColumnTexts);
    }

    [Fact]
    public void ColumnTexts_CanBeSetOnAnItemBuiltByHand()
    {
        var item = new DrawnComboBoxItem("Acme Corp", 1) { ColumnTexts = new[] { "ACME-001", null!, "Seattle" } };

        Assert.Equal(new[] { "ACME-001", "", "Seattle" }, item.ColumnTexts);
    }

    [Fact]
    public void Dropdown_IsAsWideAsItsColumns_AndHasAHeaderRowAboveTheItems()
    {
        var combo = Lookup();
        combo.OpenDropdown();

        Assert.Equal(new KumikoRect(0, 30, 260, ItemH + 3 * ItemH), combo.GetDropdownBounds());

        combo.DropdownMinWidth = 400;
        Assert.Equal(400, combo.GetDropdownBounds().Width);

        // Never wider than the viewport
        combo.PopupViewport = new KumikoRect(0, 0, 300, 600);
        Assert.Equal(300, combo.GetDropdownBounds().Width);
    }

    [Fact]
    public void Draw_WithColumns_DrawsTheHeadersAndOneClippedCellPerColumn()
    {
        var combo = Lookup();
        combo.OpenDropdown();

        var ctx = Draw(combo);

        // Header row: each column's header at its column's left edge (plus padding), in the header row
        var code = ctx.SingleText("Code");
        var name = ctx.SingleText("Name");
        var city = ctx.SingleText("City");
        Assert.Equal(new KumikoRect(6, 30, 68, ItemH), code.Rect);
        Assert.Equal(80 + 6, name.Rect.X);
        Assert.Equal(160 + 6, city.Rect.X);
        Assert.True(code.Font!.Value.IsBold);

        // Items: one cell per column, below the header, clipped to the cell
        var acmeCode = ctx.SingleText("ACME-001");
        Assert.Equal(new KumikoRect(6, 30 + ItemH, 68, ItemH), acmeCode.Rect);
        Assert.True(acmeCode.ClipsToRect);
        Assert.Equal(new KumikoRect(86, 30 + ItemH, 68, ItemH), ctx.SingleText("Acme Corp").Rect);
        Assert.Equal(new KumikoRect(166, 30 + 3 * ItemH, 88, ItemH), ctx.SingleText("Austin").Rect);

        // The items share one paint: it is resolved once per draw
        var itemTexts = ctx.Texts.Where(t => t.Rect.Y >= 30 + ItemH).ToList();
        Assert.Equal(9, itemTexts.Count);
        Assert.Single(itemTexts.Select(t => (t.Color, t.Font)).Distinct());
        Assert.Equal(0, ctx.SaveDepth);
    }

    [Fact]
    public void Pointer_OnTheHeaderRow_PicksNothing_AndTheRowsBelowItPickTheirItem()
    {
        var combo = Lookup();
        combo.OpenDropdown();
        int completed = 0;
        combo.EditCompleted += (_, _) => completed++;

        combo.Tap(100, 30 + ItemH / 2);
        Assert.True(combo.IsDropdownOpen);
        Assert.Equal(-1, combo.SelectedIndex);

        combo.Tap(100, LookupRowY(1));
        Assert.Equal("Globex", combo.SelectedText);
        Assert.Equal(2, combo.SelectedValue);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void Keyboard_MovesAcrossTheItemsOnly_AndAScreenReaderHearsEachColumnWithItsHeader()
    {
        var combo = Lookup();
        var heard = new List<string>();
        combo.AnnouncementRequested += heard.Add;
        combo.OpenDropdown();

        combo.Key(KumikoKey.Down);
        Assert.Equal(0, combo.SelectedIndex);
        Assert.Equal("Code: ACME-001, Name: Acme Corp, City: Seattle", heard.Last());

        combo.Key(KumikoKey.End);
        Assert.Equal(2, combo.SelectedIndex);
        combo.Key(KumikoKey.Home);
        Assert.Equal(0, combo.SelectedIndex);
        combo.Key(KumikoKey.PageDown);
        Assert.Equal(2, combo.SelectedIndex);

        Assert.True(combo.Key(KumikoKey.Enter));
        Assert.Equal("Initech", combo.SelectedText);
        Assert.False(combo.IsDropdownOpen);
    }

    [Fact]
    public void AccessibleText_UsesTheLocalizedFormat_AndSkipsEmptyHeadersAndTexts()
    {
        var combo = Lookup();
        combo.Strings = KumikoStrings.Default with { ComboBoxColumnText = "{0} = {1}" };
        combo.DropdownColumns[1].Header = "";

        Assert.Equal("Code = ACME-001, Acme Corp, City = Seattle", combo.AccessibleText(combo.Items[0]));
        Assert.Equal("Plain", combo.AccessibleText(new DrawnComboBoxItem("Plain")));
    }

    [Fact]
    public void Filterable_MatchesEverySearchableColumn_ButNotTheOthers()
    {
        var combo = Lookup(filterable: true);
        combo.OpenDropdown();

        combo.Key(KumikoKey.Character, 'g');
        combo.Key(KumikoKey.Character, 'l');
        combo.Key(KumikoKey.Character, 'o');
        // "GLOB-002" (Code) and "Globex" (Name) are the same item
        Assert.Equal(ItemH + ItemH, combo.GetDropdownBounds().Height);

        foreach (var _ in "glo") combo.Key(KumikoKey.Backspace);
        foreach (char c in "init-0") combo.Key(KumikoKey.Character, c);
        Assert.Equal(ItemH + ItemH, combo.GetDropdownBounds().Height); // by Code
        combo.Key(KumikoKey.Enter);
        Assert.Equal(3, combo.SelectedValue);

        // City is not searchable: "Seattle" matches nothing
        combo.OpenDropdown();
        foreach (char c in "seattle") combo.Key(KumikoKey.Character, c);
        Assert.Empty(Draw(combo).TextsEqual("ACME-001"));
    }

    [Fact]
    public void Filterable_UsesTheComparerCulture()
    {
        var combo = Combo("Cafe Noir", "Café Blanc");
        combo.IsFilterable = true;
        combo.Comparer = new KumikoComparer(new System.Globalization.CultureInfo("fr-FR"),
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);
        combo.OpenDropdown();

        foreach (char c in "CAFE B") combo.Key(KumikoKey.Character, c);

        combo.Key(KumikoKey.Enter);
        Assert.Equal("Café Blanc", combo.SelectedText);
    }

    [Fact]
    public void Filterable_NoMatch_ShowsTheNoMatchesRow_AndEnterIsAnErrorThatKeepsTheDropdownOpen()
    {
        var combo = Combo("Apple", "Banana");
        combo.IsFilterable = true;
        combo.Strings = KumikoStrings.Default with { ComboBoxNoMatches = "Nichts gefunden" };
        int completed = 0;
        combo.EditCompleted += (_, _) => completed++;
        combo.OpenDropdown();

        combo.Key(KumikoKey.Character, 'z');

        Assert.Equal(ItemH, combo.GetDropdownBounds().Height);
        var row = Draw(combo).SingleText("Nichts gefunden");
        Assert.Equal(30, row.Rect.Y);

        Assert.True(combo.Key(KumikoKey.Enter));
        Assert.True(combo.IsDropdownOpen);
        Assert.Equal(ValidationState.Error, combo.Validation);
        Assert.Equal(0, completed);
        Assert.Contains(Draw(combo).Ops, o => o.Kind == DrawOpKind.DrawRect && o.Color.Equals(combo.ErrorBorderColor));

        // Typing again is a new attempt
        combo.Key(KumikoKey.Backspace);
        Assert.Equal(ValidationState.None, combo.Validation);

        // The status row is never picked
        combo.Key(KumikoKey.Character, 'q');
        combo.Tap(100, ItemY(0));
        Assert.Equal(-1, combo.SelectedIndex);
    }

    [Fact]
    public void FreeText_TypedTextThatMatchesNoItem_IsTheValue_AndEnterCompletesTheEdit()
    {
        var combo = Combo("Apple", "Banana");
        combo.IsFilterable = true;
        combo.AllowsFreeText = true;
        combo.SetSelectedValue("Apple");
        combo.StartTrackingChanges();
        int completed = 0;
        combo.EditCompleted += (_, _) => completed++;
        combo.OpenDropdown();

        foreach (char c in "Cherry") combo.Key(KumikoKey.Character, c);
        Assert.True(combo.Key(KumikoKey.Enter));

        var editor = (IValueEditor)combo;
        Assert.Equal(1, completed);
        Assert.False(combo.IsDropdownOpen);
        Assert.True(editor.HasValue);
        Assert.True(editor.IsDirty);
        Assert.Equal("Cherry", editor.Value);
        Assert.Single(Draw(combo).TextsEqual("Cherry")); // the closed box shows the typed text
    }

    [Fact]
    public void FreeText_EqualToAnItemsText_IsThatItem_AndPickingAnItemEndsTheFreeText()
    {
        var combo = new DrawnComboBox { IsFilterable = true, AllowsFreeText = true, Bounds = new KumikoRect(0, 0, 200, 30) };
        combo.SetItems(new[] { new DrawnComboBoxItem("Banana", 7), new DrawnComboBoxItem("Bandana", 8) });
        var editor = (IValueEditor)combo;
        combo.OpenDropdown();

        foreach (char c in "BANANA") combo.Key(KumikoKey.Character, c);
        Assert.Equal(7, editor.Value);

        foreach (char c in "s") combo.Key(KumikoKey.Character, c);
        Assert.Equal("BANANAs", editor.Value);

        // Escape restores the value the drop-down opened with: nothing
        combo.Key(KumikoKey.Escape);
        Assert.False(editor.HasValue);

        combo.OpenDropdown();
        foreach (char c in "band") combo.Key(KumikoKey.Character, c);
        combo.Key(KumikoKey.Enter); // picks the highlighted match
        Assert.Equal(8, editor.Value);
    }
}
