using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The keyboard on the column headers and the grouping panel (#370).</summary>
public class HeaderKeyboardTests
{
    private static InputGrid NewGrid(Action<InputGrid>? configure = null, float width = 600)
    {
        var grid = new InputGrid(viewportWidth: width, configure: g =>
        {
            g.Input.AllowHeaderKeyboardNavigation = true;
            configure?.Invoke(g);
        });
        grid.Select(0, 1);
        return grid;
    }

    private static InputGrid OnHeader(KumikoColumn? column = null, Action<InputGrid>? configure = null, float width = 600)
    {
        var grid = NewGrid(configure, width);
        Assert.True(grid.Input.FocusColumnHeader(column ?? grid.Age, grid.Scroll, grid.Style, grid.Source));
        return grid;
    }

    private static List<string> Announced(InputGrid grid)
    {
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        return said;
    }

    // ── Off ──

    [Theory]
    [InlineData(KumikoKey.Up, InputModifiers.None)]
    [InlineData(KumikoKey.Up, InputModifiers.Control)]
    [InlineData(KumikoKey.Down, InputModifiers.Alt)]
    [InlineData(KumikoKey.ContextMenu, InputModifiers.None)]
    public void Off_TheKeysDoWhatTheyDidBefore(KumikoKey key, InputModifiers modifiers)
    {
        var (off, reference) = (new InputGrid(), new InputGrid());
        off.Select(0, 1);
        int contexts = 0;
        off.Input.ContextRequested += (_, _) => contexts++;
        var e = off.Key(key, modifiers);

        Assert.Equal(KumikoFocusArea.Cells, off.Input.FocusArea);
        Assert.Null(off.Input.FocusedHeader);
        Assert.Null(off.Input.PopupManager.TopPopup);
        Assert.Equal(0, contexts);
        Assert.Equal(key == KumikoKey.ContextMenu, !e.Handled);
        Assert.Equal(reference.RenderRecorded().Texts.Count(), off.RenderRecorded().Texts.Count());
    }

    // ── Reaching the headers, and leaving them ──

    [Theory]
    [InlineData(0, InputModifiers.None, true)]
    [InlineData(0, InputModifiers.Control, true)]
    [InlineData(3, InputModifiers.Control, true)]
    [InlineData(3, InputModifiers.None, false)]
    [InlineData(0, InputModifiers.Shift, false)]
    public void Up_OnTheFirstRow_AndCtrlUp_FocusTheCurrentColumnsHeader(int row, InputModifiers modifiers, bool header)
    {
        var grid = NewGrid();
        grid.Select(row, 1);
        int changes = 0;
        grid.Input.FocusAreaChanged += (_, _) => changes++;

        Assert.True(grid.Key(KumikoKey.Up, modifiers).Handled);
        Assert.Equal(header ? KumikoFocusArea.ColumnHeaders : KumikoFocusArea.Cells, grid.Input.FocusArea);
        Assert.Same(header ? grid.Age : null, grid.Input.FocusedHeader);
        Assert.Equal(header ? 1 : 0, changes);
        if (header) Assert.Equal(new CellPosition(row, 1), grid.Selection.CurrentCell);
    }

    [Fact]
    public void WithNoRowsOrNoCurrentCell_TheFirstHeaderIsReached()
    {
        var grid = NewGrid();
        grid.Source.SetItems(new List<InputGrid.Item>());
        grid.Selection.CurrentCell = CellPosition.Invalid;
        Assert.True(grid.Key(KumikoKey.Up).Handled);
        Assert.Same(grid.Name, grid.Input.FocusedHeader);
        Assert.True(grid.Key(KumikoKey.Down).Handled); // no row to go to
        Assert.Equal(KumikoFocusArea.Cells, grid.Input.FocusArea);
        Assert.False(grid.Selection.CurrentCell.IsValid);
    }

    [Theory]
    [InlineData(KumikoKey.Down)]
    [InlineData(KumikoKey.Escape)]
    public void DownAndEscape_ReturnToTheCurrentCell_OrTheColumnsFirstRow(KumikoKey key)
    {
        var grid = NewGrid();
        grid.Select(4, 1);
        grid.Key(KumikoKey.Up, InputModifiers.Control);
        Assert.True(grid.Key(key).Handled);
        Assert.Equal((KumikoFocusArea.Cells, new CellPosition(4, 1)), (grid.Input.FocusArea, grid.Selection.CurrentCell));

        grid.Selection.CurrentCell = CellPosition.Invalid;
        grid.Input.FocusColumnHeader(grid.City, grid.Scroll, grid.Style, grid.Source);
        grid.Key(key);
        Assert.Equal(new CellPosition(0, 2), grid.Selection.CurrentCell);
    }

    [Fact]
    public void Arrows_FollowTheColumnsOnScreen_SkipHiddenOnes_AndStopAtTheEnds()
    {
        var grid = OnHeader(configure: g =>
        {
            g.City.IsVisible = false;
            g.Dept.FreezeMode = ColumnFreezeMode.Left;
            g.Name.FreezeMode = ColumnFreezeMode.Right;
        });
        var expected = grid.Source.DisplayColumns.ToArray();
        Assert.Same(grid.Dept, expected[0]);

        grid.Key(KumikoKey.Home);
        var seen = new List<KumikoColumn> { grid.Input.FocusedHeader! };
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.True(grid.Key(KumikoKey.Right).Handled);
            seen.Add(grid.Input.FocusedHeader!);
        }
        Assert.Equal([.. expected, expected[^1]], seen);
        grid.Key(KumikoKey.Left);
        Assert.Same(expected[^2], grid.Input.FocusedHeader);
        grid.Key(KumikoKey.Home);
        grid.Key(KumikoKey.Left);
        Assert.Same(expected[0], grid.Input.FocusedHeader);
        grid.Key(KumikoKey.End);
        Assert.Same(expected[^1], grid.Input.FocusedHeader);
        Assert.Equal(new CellPosition(0, 1), grid.Selection.CurrentCell);
    }

    [Fact]
    public void AFocusedHeader_IsScrolledIntoView_AndAFrozenOneDoesNotScroll()
    {
        var grid = OnHeader(configure: g => g.Name.FreezeMode = ColumnFreezeMode.Left, width: 300);
        grid.Key(KumikoKey.End);
        Assert.Equal(200, grid.Scroll.OffsetX); // 500 of columns in 300
        grid.Key(KumikoKey.Home);
        Assert.Same(grid.Name, grid.Input.FocusedHeader);
        Assert.Equal(200, grid.Scroll.OffsetX);
    }

    [Fact]
    public void Tab_LeavesTheHeaders_AndGoesOnFromTheCurrentCell()
    {
        var grid = OnHeader();
        Assert.True(grid.Key(KumikoKey.Tab).Handled);
        Assert.Equal((KumikoFocusArea.Cells, new CellPosition(0, 2)), (grid.Input.FocusArea, grid.Selection.CurrentCell));
    }

    [Fact]
    public void TypingPagingAndDelete_DoNotReachTheRows()
    {
        var grid = OnHeader();
        grid.Type('x');
        grid.Key(KumikoKey.PageDown);
        grid.Key(KumikoKey.F2);
        grid.Key(KumikoKey.Delete, InputModifiers.Control);
        Assert.False(grid.Edit.IsEditing);
        Assert.Equal(new CellPosition(0, 1), grid.Selection.CurrentCell);
        Assert.Same(grid.Age, grid.Input.FocusedHeader);
    }

    [Fact]
    public void APress_AHiddenColumn_OrADisabledGrid_TakesTheFocusBackToTheRows()
    {
        var grid = OnHeader();
        grid.Tap(40, 100);
        Assert.Equal(KumikoFocusArea.Cells, grid.Input.FocusArea);

        grid.Input.FocusColumnHeader(grid.Age, grid.Scroll, grid.Style, grid.Source);
        grid.Age.IsVisible = false;
        grid.Key(KumikoKey.Right);
        Assert.Equal(KumikoFocusArea.Cells, grid.Input.FocusArea);
        Assert.False(grid.Input.FocusColumnHeader(grid.Age, grid.Scroll, grid.Style, grid.Source));
    }

    [Fact]
    public void WhileACellIsEdited_TheKeysBelongToTheEditor()
    {
        var grid = NewGrid();
        grid.Key(KumikoKey.F2);
        Assert.True(grid.Edit.IsEditing);
        grid.Key(KumikoKey.Up, InputModifiers.Control);
        Assert.Null(grid.Input.FocusedHeader);
    }

    // ── Filter row ──

    [Fact]
    public void TheFilterRow_IsBetweenTheRowsAndTheHeaders()
    {
        var grid = NewGrid(g => g.Style.ShowFilterRow = true);
        grid.Key(KumikoKey.Up);
        Assert.Equal(KumikoFocusArea.FilterRow, grid.Input.FocusArea);
        grid.Key(KumikoKey.Up);
        Assert.Same(grid.Age, grid.Input.FocusedHeader);
        grid.Key(KumikoKey.Right);
        grid.Key(KumikoKey.Down);
        Assert.Equal(KumikoFocusArea.FilterRow, grid.Input.FocusArea);
        Assert.Same(grid.City, grid.Input.FilterRowColumn);
        grid.Key(KumikoKey.Down);
        Assert.Equal((KumikoFocusArea.Cells, new CellPosition(0, 2)), (grid.Input.FocusArea, grid.Selection.CurrentCell));
    }

    // ── Sorting ──

    [Theory]
    [InlineData(KumikoKey.Enter)]
    [InlineData(KumikoKey.Space)]
    public void EnterAndSpace_SortAsAClickDoes_WithTheSameEvents(KumikoKey key)
    {
        var grid = OnHeader();
        var tapped = new List<(int, InputModifiers)>();
        int sorts = 0;
        grid.Input.HeaderTapped += (_, e) => tapped.Add((e.ColumnIndex, e.Modifiers));
        grid.Source.SortColumnsChanged += (_, _) => sorts++;

        Assert.True(grid.Key(key).Handled);
        Assert.Equal(KumikoSortDirection.Ascending, grid.Age.SortDirection);
        grid.Key(key);
        Assert.Equal(KumikoSortDirection.Descending, grid.Age.SortDirection);
        grid.Key(KumikoKey.Right);
        grid.Key(key, InputModifiers.Shift);
        Assert.Equal((KumikoSortDirection.Descending, KumikoSortDirection.Ascending), (grid.Age.SortDirection, grid.City.SortDirection));
        Assert.Equal([(1, InputModifiers.None), (1, InputModifiers.None), (2, InputModifiers.Shift)], tapped);
        Assert.Equal(3, sorts);
        Assert.Same(grid.City, grid.Input.FocusedHeader);
    }

    [Fact]
    public void Enter_DoesNotSort_WhenSortingIsOff()
    {
        var grid = OnHeader(configure: g => g.Input.AllowSorting = false);
        grid.Key(KumikoKey.Enter);
        Assert.Equal(KumikoSortDirection.None, grid.Age.SortDirection);
    }

    // ── Filtering ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AltDown_OpensTheFilterPopup_AndTheFocusReturnsWhenItCloses(bool fromHeader)
    {
        var grid = fromHeader ? OnHeader() : NewGrid();
        Assert.True(grid.Key(KumikoKey.Down, InputModifiers.Alt).Handled);
        Assert.NotNull(grid.Input.PopupManager.TopPopup);
        Assert.Equal(new CellPosition(0, 1), grid.Selection.CurrentCell);

        grid.Key(KumikoKey.Escape);
        Assert.Null(grid.Input.PopupManager.TopPopup);
        Assert.Equal(fromHeader ? KumikoFocusArea.ColumnHeaders : KumikoFocusArea.Cells, grid.Input.FocusArea);
    }

    [Fact]
    public void AltDown_OnAColumnThatCannotBeFiltered_IsAsBefore()
    {
        var grid = NewGrid(g => g.Age.AllowFiltering = false);
        grid.Key(KumikoKey.Down, InputModifiers.Alt);
        Assert.Null(grid.Input.PopupManager.TopPopup);
        Assert.Equal(1, grid.Selection.CurrentCell.Row);
    }

    // ── Context menu ──

    [Fact]
    public void TheContextKey_OnAHeader_AsksAtItsBottomLeft_ThenOpensTheColumnMenu()
    {
        var grid = OnHeader(configure: g => g.Input.IsColumnMenuEnabled = true);
        KumikoContextRequestedEventArgs? args = null;
        grid.Input.ContextRequested += (_, e) => args = e;
        Assert.True(grid.Key(KumikoKey.ContextMenu).Handled);
        Assert.NotNull(args);
        Assert.Equal((KumikoContextTrigger.Keyboard, HitRegion.HeaderCell, 1, -1), (args.Trigger, args.Region, args.ColumnIndex, args.RowIndex));
        Assert.Equal((120f, 40f), (args.X, args.Y));
        Assert.True(args.IsHeader);
        Assert.True(grid.Input.PopupManager.HasActivePopups);
        grid.Key(KumikoKey.Escape);
        Assert.Same(grid.Age, grid.Input.FocusedHeader);
    }

    [Fact]
    public void TheContextKey_OnACell_AsksWithTheCell_AndOpensNothingWhenHandled()
    {
        var grid = NewGrid(g => g.Input.IsColumnMenuEnabled = true);
        grid.Select(2, 1);
        KumikoContextRequestedEventArgs? args = null;
        grid.Input.ContextRequested += (_, e) => { args = e; e.Handled = true; };
        Assert.True(grid.Key(KumikoKey.ContextMenu).Handled);
        Assert.NotNull(args);
        Assert.Equal((KumikoContextTrigger.Keyboard, HitRegion.Cell, 2, 1), (args.Trigger, args.Region, args.RowIndex, args.ColumnIndex));
        Assert.Same(grid.Items[2], args.DataItem);
        Assert.Equal((120f, 40f + 3 * 36), (args.X, args.Y));
        Assert.True(grid.Selection.IsRowSelected(2));
        Assert.False(grid.Input.PopupManager.HasActivePopups);
    }

    [Fact]
    public void TheContextKey_NobodyTook_IsLeftToThePage()
    {
        Assert.False(NewGrid().Key(KumikoKey.ContextMenu).Handled);
        Assert.False(OnHeader().Key(KumikoKey.ContextMenu).Handled);
    }

    // ── Moving a column ──

    [Fact]
    public void CtrlArrows_MoveTheColumn_ThroughColumnReordered()
    {
        var grid = OnHeader();
        var said = Announced(grid);
        grid.Input.ColumnReordered += (_, e) => grid.Source.ApplyColumnReorder(e);
        Assert.True(grid.Key(KumikoKey.Right, InputModifiers.Control).Handled);
        Assert.Equal([grid.Name, grid.City, grid.Age, grid.Dept, grid.Score], grid.Source.DisplayColumns);
        Assert.Same(grid.Age, grid.Input.FocusedHeader);
        Assert.Equal(["Age moved to position 3 of 5"], said);
        grid.Key(KumikoKey.Left, InputModifiers.Control);
        grid.Key(KumikoKey.Left, InputModifiers.Control);
        grid.Key(KumikoKey.Left, InputModifiers.Control); // already first
        Assert.Same(grid.Age, grid.Source.DisplayColumns[0]);
    }

    [Fact]
    public void CtrlArrows_StayInTheirPane_AndRespectAllowReorder()
    {
        var grid = OnHeader(configure: g =>
        {
            g.Name.FreezeMode = ColumnFreezeMode.Left;
            g.Dept.AllowReorder = false;
        });
        int moves = 0;
        grid.Input.ColumnReordered += (_, _) => moves++;
        grid.Key(KumikoKey.Left, InputModifiers.Control); // the frozen column is another pane
        grid.Input.FocusColumnHeader(grid.Dept, grid.Scroll, grid.Style, grid.Source);
        grid.Key(KumikoKey.Right, InputModifiers.Control);
        Assert.Equal(0, moves);
    }

    // ── Grouping panel ──

    [Fact]
    public void TheGroupPanel_IsAboveTheHeaders_AndItsChipsTakeTheKeys()
    {
        var grid = OnHeader(configure: g =>
        {
            g.Source.AddGroupDescription(new GroupDescription("City"));
            g.Source.AddGroupDescription(new GroupDescription("Dept"));
        });
        string Groups() => string.Join(',', grid.Source.GroupDescriptions.Select(x => x.PropertyName));
        var city = grid.Source.GroupDescriptions[0];

        Assert.True(grid.Key(KumikoKey.Up).Handled);
        Assert.Equal((KumikoFocusArea.GroupPanel, city), (grid.Input.FocusArea, grid.Input.FocusedChip));
        var direction = city.GroupSortDirection;
        grid.Key(KumikoKey.Enter);
        Assert.NotEqual(direction, city.GroupSortDirection);

        grid.Key(KumikoKey.Right, InputModifiers.Control);
        Assert.Equal("Dept,City", Groups());
        Assert.Same(city, grid.Input.FocusedChip);
        grid.Key(KumikoKey.Left);
        Assert.Equal("Dept", grid.Input.FocusedChip!.PropertyName);

        grid.Key(KumikoKey.Delete);
        Assert.Equal("City", Groups());
        Assert.Same(city, grid.Input.FocusedChip);
        grid.Key(KumikoKey.Backspace);
        Assert.Equal("", Groups());
        Assert.Equal(KumikoFocusArea.ColumnHeaders, grid.Input.FocusArea); // the panel is gone
    }

    [Fact]
    public void Up_WithNothingGrouped_StaysOnTheHeader()
    {
        var grid = OnHeader(configure: g => g.Style.ShowGroupPanel = true);
        Assert.True(grid.Key(KumikoKey.Up).Handled);
        Assert.Same(grid.Age, grid.Input.FocusedHeader);
    }

    // ── Selection column ──

    [Fact]
    public void Space_OnASelectionColumnsHeader_ChecksEveryRow()
    {
        var box = new KumikoColumn { ColumnType = KumikoColumnType.Selection, Width = 40 };
        var grid = OnHeader(box, g =>
        {
            g.Selection.Mode = KumikoSelectionMode.Multiple;
            g.Source.SetColumns([box, g.Name, g.Age, g.City]);
        });
        grid.Key(KumikoKey.Space);
        Assert.Equal(30, grid.Selection.SelectedItems.Count);
    }

    // ── What is seen and heard ──

    [Fact]
    public void TheFocusedHeader_IsOutlined_AndOnlyWhileFocused()
    {
        var grid = NewGrid();
        grid.Selection.CurrentCell = CellPosition.Invalid;
        int before = grid.RenderRecorded().Ops.Count(o => o.Kind == DrawOpKind.DrawRect);
        grid.Input.FocusColumnHeader(grid.Age, grid.Scroll, grid.Style, grid.Source);
        var rects = grid.RenderRecorded().Ops.Where(o => o.Kind == DrawOpKind.DrawRect).ToList();
        Assert.Equal(before + 1, rects.Count);
        Assert.Contains(rects, r => r.Rect.X == 121 && r.Rect.Y == 1 && r.Rect.Width == 78 && r.Rect.Height == 38);
        grid.Key(KumikoKey.Escape);
        Assert.Null(grid.Input.FocusedHeader);
    }

    [Fact]
    public void AScreenReader_HearsTheHeader_ItsSort_AndItsFilter()
    {
        var grid = NewGrid();
        var said = Announced(grid);
        grid.Key(KumikoKey.Up);
        grid.City.SortDirection = KumikoSortDirection.Descending;
        grid.Source.SetColumnFilter(grid.City, new FilterDescription(grid.City) { SelectedValues = new HashSet<string> { "Oslo" } });
        said.RemoveRange(1, said.Count - 1);
        grid.Key(KumikoKey.Right);
        Assert.Equal(["Age column header", "City column header, sorted descending, filtered"], said);
    }
}
