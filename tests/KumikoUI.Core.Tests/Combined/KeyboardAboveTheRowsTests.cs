using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>
/// Up and Down between the rows, the new-item row (#348), the filter row (#343) and the column headers (#370), in the order
/// they are on the screen.
/// </summary>
public class KeyboardAboveTheRowsTests
{
    private static InputGrid Grid(int rows, KumikoNewRowPosition position, bool headers = true, bool filterRow = true)
    {
        var g = new InputGrid(rows, configure: g =>
        {
            g.Style.ShowFilterRow = filterRow;
            g.Input.AllowHeaderKeyboardNavigation = headers;
            g.Source.NewRowPosition = position;
            g.Selection.FollowRowEdits(g.Edit);
        });
        if (rows > 0) g.Select(0, 1);
        return g;
    }

    private static string Place(InputGrid g) =>
        g.Input.FocusedHeader != null ? "header"
        : g.Input.FilterRowColumn != null ? "filter row"
        : g.Selection.IsNewRowCurrent ? "new row"
        : g.Selection.CurrentCell.IsValid ? "row " + g.Selection.CurrentCell.Row : "nowhere";

    private static string[] Walk(InputGrid g, KumikoKey key, int times)
    {
        var places = new string[times];
        for (int i = 0; i < times; i++)
        {
            Assert.True(g.Key(key).Handled);
            places[i] = Place(g);
        }
        return places;
    }

    [Fact]
    public void ATopNewRow_IsBetweenTheRowsAndTheFilterRow()
    {
        var g = Grid(3, KumikoNewRowPosition.Top);
        Assert.Equal(new[] { "new row", "filter row", "header" }, Walk(g, KumikoKey.Up, 3));
        Assert.Equal(new[] { "filter row", "new row", "row 0", "row 1" }, Walk(g, KumikoKey.Down, 4));
    }

    [Fact]
    public void WithoutAFilterRow_TheHeadersAreNext()
    {
        var g = Grid(3, KumikoNewRowPosition.Top, filterRow: false);
        Assert.Equal(new[] { "new row", "header" }, Walk(g, KumikoKey.Up, 2));
        Assert.Equal(new[] { "new row", "row 0" }, Walk(g, KumikoKey.Down, 2));
    }

    [Fact]
    public void WithoutHeaderKeys_TheFilterRowIsTheLast()
    {
        var g = Grid(3, KumikoNewRowPosition.Top, headers: false);
        Assert.Equal(new[] { "new row", "filter row", "filter row" }, Walk(g, KumikoKey.Up, 3));
    }

    [Fact]
    public void ABottomNewRow_IsNotPassedOnTheWayUp()
    {
        var g = Grid(3, KumikoNewRowPosition.Bottom);
        Assert.Equal(new[] { "filter row", "header" }, Walk(g, KumikoKey.Up, 2));
        Assert.Equal(new[] { "filter row", "row 0" }, Walk(g, KumikoKey.Down, 2));
    }

    [Theory]
    [InlineData(KumikoNewRowPosition.Top)]
    [InlineData(KumikoNewRowPosition.Bottom)]
    public void WithNoRows_TheNewRowIsBelowTheFilterRow(KumikoNewRowPosition position)
    {
        var g = Grid(0, position);
        Assert.Equal(new[] { "new row", "filter row", "header" }, position == KumikoNewRowPosition.Top
            ? Walk(g, KumikoKey.Up, 3)
            : Walk(g, KumikoKey.Down, 1).Concat(Walk(g, KumikoKey.Up, 2)));
        Assert.Equal(new[] { "filter row", "new row" }, Walk(g, KumikoKey.Down, 2));
    }

    [Fact]
    public void AnItemThatIsRefused_KeepsTheKey()
    {
        var g = Grid(3, KumikoNewRowPosition.Top);
        bool refuse = true;
        g.Edit.RowValidating += (_, e) => e.Result = refuse ? CellValidationResult.Error("no") : null;
        Walk(g, KumikoKey.Up, 1);
        g.Type('x');
        g.Key(KumikoKey.Tab);
        g.Key(KumikoKey.Escape); // closes the editor of the second cell, the item stays
        Assert.True(g.Edit.IsNewItemPending);
        g.Key(KumikoKey.Up);
        Assert.Equal("new row", Place(g));
        Assert.True(g.Edit.IsNewItemPending);

        refuse = false;
        g.Key(KumikoKey.Up);
        Assert.Equal("filter row", Place(g));
        Assert.Equal(4, g.Items.Count);
    }

    [Fact]
    public void ACommandShortcut_DoesNotStartAnItem()
    {
        var g = Grid(3, KumikoNewRowPosition.Top);
        Walk(g, KumikoKey.Up, 1);
        g.Key(KumikoKey.Character, InputModifiers.Meta, 'v');
        g.Key(KumikoKey.Character, InputModifiers.Control, 'v');
        Assert.False(g.Edit.IsNewItemPending);
        g.Type('v');
        Assert.True(g.Edit.IsNewItemPending);
    }

    [Fact]
    public void ClearingTheFiltersFromThePanel_CommitsAnOpenRowEdit()
    {
        var g = Grid(3, KumikoNewRowPosition.Top);
        g.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
        g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
        g.Source.SetColumnFilter(g.City, new FilterDescription(g.City) { SelectedValues = new HashSet<string> { "Oslo" } });
        g.Render();
        g.Select(0, 0);
        g.Type('x');
        g.Key(KumikoKey.Tab);
        g.Key(KumikoKey.Escape);
        Assert.True(g.Edit.IsRowEditing);
        Assert.True(g.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift).Handled);
        Assert.False(g.Edit.IsRowEditing);
        Assert.False(g.Source.IsFiltered);
        Assert.Equal("x", g.Items[0].Name);
    }

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Pen)]
    public void ClickingAnotherCellOfTheEditedRow_GoesOnEditingIt(KumikoPointerDeviceType device)
    {
        var g = new InputGrid(4);
        g.Selection.FollowRowEdits(g.Edit);
        g.Selection.Unit = KumikoSelectionUnit.Cell;
        g.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
        g.Select(1, 0);
        g.Type('x');
        Click(150, 1);
        Assert.True(g.Edit.IsRowEditing);
        Assert.Equal(new CellPosition(1, 1), g.Selection.CurrentCell);
        Assert.Equal("x", g.Items[1].Name);
        Click(150, 2);
        Assert.False(g.Edit.IsRowEditing);

        void Click(float x, int row)
        {
            g.Pointer(InputAction.Pressed, x, g.RowY(row), deviceType: device);
            g.Pointer(InputAction.Released, x, g.RowY(row), deviceType: device);
        }
    }
}
