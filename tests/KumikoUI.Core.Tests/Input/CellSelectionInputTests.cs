using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Mouse, pen, touch and keys when cells are selected (#336).</summary>
public class CellSelectionInputTests
{
    private const InputModifiers Shift = InputModifiers.Shift, Ctrl = InputModifiers.Control, Cmd = InputModifiers.Meta;

    // Columns: Name 0-120, Age 120-200, City 200-300, Dept 300-400, Score 400-500; viewport 300 x 256 (6 rows)
    private static InputGrid Grid(Action<InputGrid>? configure = null, KumikoSelectionUnit unit = KumikoSelectionUnit.Cell, int rows = 30) =>
        new(rows, configure: g =>
        {
            g.Selection.Unit = unit;
            configure?.Invoke(g);
        });

    private static KumikoCellRange Active(InputGrid g) => g.Selection.CellSelection.ActiveRange!.Value;
    private static KumikoCellRange Range(int top, int bottom, int first, int last) => new(top, bottom, first, last);

    // ── Clicks ──

    [Fact]
    public void Press_SelectsTheCell_AndTheReleaseChangesNothing()
    {
        var g = Grid();
        int changes = 0, taps = 0;
        g.Selection.SelectionChanged += (_, _) => changes++;
        g.Input.RowTapped += (_, _) => taps++;

        g.Press(150, g.RowY(2));
        Assert.Equal(Range(2, 2, 1, 1), Active(g));
        g.Release(150, g.RowY(2));

        Assert.Equal((1, 1), (changes, taps));
        Assert.Equal(new CellPosition(2, 1), g.Selection.CurrentCell);
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    public void CommandClick_TogglesACell_ShiftClick_Extends(InputModifiers command)
    {
        var g = Grid();
        g.Tap(50, g.RowY(0));
        g.Tap(150, g.RowY(2), command);
        g.Tap(250, g.RowY(3), Shift);
        Assert.Equal(new[] { Range(0, 0, 0, 0), Range(2, 3, 1, 2) }, g.Selection.SelectedRanges);

        g.Tap(50, g.RowY(0), command);
        Assert.Equal(4, g.Selection.CellSelection.CellCount);
        g.Tap(50, g.RowY(1));
        Assert.Equal(Range(1, 1, 0, 0), Assert.Single(g.Selection.SelectedRanges));
    }

    [Fact]
    public void AModifierClick_NeverEditsOrToggles()
    {
        var g = Grid(x =>
        {
            x.Age.EditTriggers = EditTrigger.SingleTap | EditTrigger.DoubleTap;
            x.City.ColumnType = KumikoColumnType.Boolean;
            x.City.EditTriggers = EditTrigger.SingleTap;
        });
        int doubles = 0;
        g.Input.RowDoubleTapped += (_, _) => doubles++;

        g.Tap(150, g.RowY(1), Shift);
        g.Tap(150, g.RowY(1), Ctrl);
        g.Tap(150, g.RowY(1), Cmd, clicks: 2);
        Assert.False(g.Edit.IsEditing);
        Assert.Equal(1, doubles);

        g.Tap(150, g.RowY(1));
        Assert.True(g.Edit.IsEditing);
    }

    [Fact]
    public void ARefusedCommit_KeepsTheSelection_AndTheDragDoesNothing()
    {
        var g = Grid();
        g.Tap(50, g.RowY(0));
        g.Type('x');
        g.Edit.CellValidator = (_, _, _) => CellValidationResult.Error("no");

        g.Press(150, g.RowY(2));
        g.Move(250, g.RowY(4));
        g.Release(250, g.RowY(4));

        Assert.True(g.Edit.IsEditing);
        Assert.Equal(Range(0, 0, 0, 0), Active(g));
        Assert.Equal(0, g.Scroll.OffsetY);
    }

    [Theory]
    [InlineData(KumikoSelectionMode.Single)]
    [InlineData(KumikoSelectionMode.Multiple)]
    public void OtherModes_SelectOnTheRelease_AndADragPans(KumikoSelectionMode mode)
    {
        var g = Grid(x => x.Selection.Mode = mode);
        g.Press(150, g.RowY(3));
        Assert.True(g.Selection.CellSelection.IsEmpty);
        g.Move(150, g.RowY(1));
        g.Move(150, g.RowY(0));
        g.Release(150, g.RowY(0));
        Assert.True(g.Selection.CellSelection.IsEmpty);
        Assert.True(g.Scroll.OffsetY > 0);

        g.Scroll.OffsetY = 0;
        g.Tap(150, g.RowY(1));
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
    }

    // ── Dragging ──

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Pen)]
    public void ADrag_SelectsTheRange_AndNeitherPansNorReordersRows(KumikoPointerDeviceType device)
    {
        var g = Grid(x => x.Style.AllowRowDragDrop = true);
        int completed = 0, taps = 0;
        g.Input.AnnouncementRequested += _ => completed++;
        g.Input.RowTapped += (_, _) => taps++;

        g.Pointer(InputAction.Pressed, 50, g.RowY(1), deviceType: device);
        g.Pointer(InputAction.Moved, 54, g.RowY(1), deviceType: device);
        Assert.Equal(Range(1, 1, 0, 0), Active(g));
        g.Pointer(InputAction.Moved, 150, g.RowY(3), deviceType: device);
        Assert.Equal(Range(1, 3, 0, 1), Active(g));
        g.Pointer(InputAction.Moved, 250, g.RowY(2), deviceType: device);
        g.Pointer(InputAction.Released, 250, g.RowY(2), deviceType: device);

        Assert.Equal(Range(1, 2, 0, 2), Assert.Single(g.Selection.SelectedRanges));
        Assert.Equal(new CellPosition(1, 0), g.Selection.Anchor);
        Assert.Equal(new CellPosition(2, 2), g.Selection.CurrentCell);
        Assert.Equal((1, 0), (completed, taps));
        Assert.Equal((0f, 0f), (g.Scroll.OffsetX, g.Scroll.OffsetY));
        Assert.Equal(-1, g.Input.DragRowIndex);
    }

    [Fact]
    public void ACommandDrag_AddsARange()
    {
        var g = Grid();
        g.Tap(50, g.RowY(0));
        g.Press(50, g.RowY(2), Ctrl);
        g.Move(150, g.RowY(3));
        g.Release(150, g.RowY(3), Ctrl);

        Assert.Equal(new[] { Range(0, 0, 0, 0), Range(2, 3, 0, 1) }, g.Selection.SelectedRanges);
    }

    [Fact]
    public void AMoveWithinTheSameCell_RaisesNothing()
    {
        var g = Grid();
        g.Press(50, g.RowY(1));
        g.Move(150, g.RowY(2));
        int changes = 0;
        g.Selection.SelectionChanged += (_, _) => changes++;
        g.Move(155, g.RowY(2) + 3);
        g.Move(160, g.RowY(2));
        Assert.Equal(0, changes);
    }

    [Fact]
    public void PastTheEdge_ItScrolls_AndExtendsWithIt_ToTheContentEdge()
    {
        var g = Grid();
        g.Press(50, g.RowY(1));
        g.Move(50, g.RowY(5));
        Assert.False(g.Input.IsAutoScrolling); // along the last visible row

        g.Move(50, 300);
        Assert.True(g.Input.IsAutoScrolling);
        int before = Active(g).BottomRow;
        Assert.True(g.Input.UpdateAutoScroll(g.Scroll, 100));
        Assert.True(Active(g).BottomRow > before);

        for (int i = 0; i < 100 && g.Input.UpdateAutoScroll(g.Scroll, 100); i++) { }
        Assert.Equal(g.Scroll.MaxOffsetY, g.Scroll.OffsetY);
        Assert.Equal(Range(1, 29, 0, 0), Active(g));
        Assert.False(g.Input.IsAutoScrolling);

        g.Release(50, 300);
        Assert.False(g.Input.UpdateAutoScroll(g.Scroll, 100));
    }

    [Fact]
    public void OverTheFrozenPane_ItScrollsBackFirst_ThenTakesTheFrozenColumns()
    {
        var g = Grid(x => x.Name.FreezeMode = ColumnFreezeMode.Left);
        g.Render();
        g.Scroll.OffsetX = 150; // City 50-150 under the pane, Dept 150-250, Score 250-350
        g.Press(200, g.RowY(1));
        g.Move(60, g.RowY(1)); // over Name
        Assert.Equal(Range(1, 1, 2, 3), Active(g)); // the first scrolling column on screen

        for (int i = 0; i < 100 && g.Input.UpdateAutoScroll(g.Scroll, 50); i++) { }
        Assert.Equal(0, g.Scroll.OffsetX);
        Assert.Equal(Range(1, 1, 0, 3), Active(g));
    }

    [Fact]
    public void WithinTheFrozenPanes_ItDoesNotScroll()
    {
        var g = Grid(x =>
        {
            x.Name.FreezeMode = ColumnFreezeMode.Left;
            x.Source.FrozenRowCount = 2;
        });
        g.Render();
        g.Scroll.OffsetX = 100;
        g.Scroll.OffsetY = 100;
        g.Press(30, g.RowY(0));
        g.Move(60, g.RowY(1));
        Assert.Equal(Range(0, 1, 0, 0), Active(g));
        Assert.False(g.Input.IsAutoScrolling);

        g.Move(60, g.RowY(3)); // on into the scrolling rows
        Assert.True(Active(g).BottomRow >= 5);
    }

    [Fact]
    public void AcrossGroupRows_TheRangeEndsOnADataRow()
    {
        var g = Grid(x => x.Source.AddGroupDescription(new GroupDescription("City")), rows: 4); // 0 header, 1-2, 3 header, 4-5
        float y = g.RowY(1) + g.Style.GroupPanelHeight;
        g.Press(50, y);
        g.Move(50, y + 2 * 36); // the second group's header
        Assert.Equal(Range(1, 2, 0, 0), Active(g));
        Assert.Equal(new CellPosition(2, 0), g.Selection.CurrentCell);
        g.Move(50, y + 3 * 36);
        Assert.Equal(3, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void Cancel_KeepsTheRange_AndEndsTheDrag()
    {
        var g = Grid();
        g.Press(50, g.RowY(1));
        g.Move(50, 300);
        g.Pointer(InputAction.Cancelled, 50, 300);
        Assert.False(g.Input.IsAutoScrolling);
        Assert.Equal(1, Active(g).TopRow);
        Assert.True(Active(g).RowCount > 1);
    }

    [Fact]
    public void ASteadyDrag_AllocatesNothing_WithinACell()
    {
        var g = Grid();
        g.Press(50, g.RowY(1));
        g.Move(150, g.RowY(3));
        var move = new KumikoPointerEventArgs { X = 151, Y = g.RowY(3), Action = InputAction.Moved };
        for (int i = 0; i < 50; i++) g.Input.HandlePointer(move, g.Scroll, g.Selection, g.Style, g.Source);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) g.Input.HandlePointer(move, g.Scroll, g.Selection, g.Style, g.Source);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 200);
    }

    // ── Touch ──

    private static void Touch(InputGrid g, InputAction action, float x, float y) =>
        g.Pointer(action, x, y, deviceType: KumikoPointerDeviceType.Touch);

    [Fact]
    public void ATap_SelectsOnTheRelease_AndASwipePans()
    {
        var g = Grid();
        Touch(g, InputAction.Pressed, 150, g.RowY(2));
        Assert.True(g.Selection.CellSelection.IsEmpty);
        Touch(g, InputAction.Released, 150, g.RowY(2));
        Assert.Equal(Range(2, 2, 1, 1), Active(g));

        Touch(g, InputAction.Pressed, 50, g.RowY(5));
        Touch(g, InputAction.Moved, 50, g.RowY(3));
        Touch(g, InputAction.Moved, 50, g.RowY(2));
        Touch(g, InputAction.Released, 50, g.RowY(2));
        Assert.True(g.Scroll.OffsetY > 0);
        Assert.Equal(Range(2, 2, 1, 1), Active(g));
    }

    [Fact]
    public void ALongPress_ThenADrag_Extends()
    {
        var g = Grid();
        int menus = 0;
        g.Input.ContextRequested += (_, _) => menus++;
        Touch(g, InputAction.Pressed, 50, g.RowY(1));
        Touch(g, InputAction.LongPress, 50, g.RowY(1));
        Assert.Equal(Range(1, 1, 0, 0), Active(g));
        Touch(g, InputAction.Moved, 150, g.RowY(3));
        Touch(g, InputAction.Released, 150, g.RowY(3));

        Assert.Equal(Range(1, 3, 0, 1), Active(g));
        Assert.Equal(0, menus);
        Assert.Equal(0, g.Scroll.OffsetY);
    }

    [Fact]
    public void ALongPress_LiftedInPlace_AsksForTheMenu_AndKeepsTheRange()
    {
        var g = Grid();
        g.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(3, 1));
        KumikoContextRequestedEventArgs? menu = null;
        g.Input.ContextRequested += (_, e) => menu = e;
        Touch(g, InputAction.Pressed, 50, g.RowY(1));
        Touch(g, InputAction.LongPress, 50, g.RowY(1));
        Assert.Null(menu);
        Touch(g, InputAction.Released, 50, g.RowY(1));

        Assert.Equal((1, 0), (menu!.RowIndex, menu.ColumnIndex));
        Assert.Equal(8, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void ALongPress_WithRowDrag_StillDragsTheRow_AndRowUnitStillAsksAtOnce()
    {
        var g = Grid(x => x.Style.AllowRowDragDrop = true);
        Touch(g, InputAction.Pressed, 50, g.RowY(1));
        Touch(g, InputAction.LongPress, 50, g.RowY(1));
        Assert.Equal(1, g.Input.DragRowIndex);

        var rows = Grid(unit: KumikoSelectionUnit.Row);
        int menus = 0;
        rows.Input.ContextRequested += (_, _) => menus++;
        Touch(rows, InputAction.Pressed, 50, rows.RowY(1));
        Touch(rows, InputAction.LongPress, 50, rows.RowY(1));
        Assert.Equal(1, menus);
    }

    // ── Headers and the strip ──

    [Fact]
    public void AHeaderClick_Sorts_UnlessItSelectsTheColumn()
    {
        var g = Grid();
        g.Tap(50, InputGrid.HeaderY);
        Assert.Equal(KumikoSortDirection.Ascending, g.Name.SortDirection);
        Assert.True(g.Selection.CellSelection.IsEmpty);

        g.Selection.HeaderClickAction = KumikoHeaderClickAction.SelectColumn;
        g.Tap(50, InputGrid.HeaderY);
        Assert.Equal(KumikoSortDirection.Ascending, g.Name.SortDirection);
        Assert.True(Active(g).SpansAllRows);
        g.Tap(220, InputGrid.HeaderY, Shift);
        Assert.Equal(90, g.Selection.CellSelection.CellCount);
        g.Tap(150, InputGrid.HeaderY, Ctrl);
        Assert.Equal(60, g.Selection.CellSelection.CellCount);

        g.Selection.Unit = KumikoSelectionUnit.Row; // whole rows: a header always sorts
        g.Tap(50, InputGrid.HeaderY);
        Assert.Equal(KumikoSortDirection.Descending, g.Name.SortDirection);
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Cell)]
    [InlineData(KumikoSelectionUnit.RowOrCell)]
    public void TheStrip_SelectsRows_AndTheCorner_Everything(KumikoSelectionUnit unit)
    {
        var g = Grid(x => x.Style.ShowRowDragHandle = true, unit);
        g.Tap(5, g.RowY(1));
        Assert.Equal(new[] { 1 }, g.Selection.SelectedRows);
        g.Tap(5, g.RowY(3), Shift);
        Assert.Equal(new[] { 1, 2, 3 }, g.Selection.SelectedRows);
        g.Tap(5, g.RowY(2), Cmd);
        Assert.Equal(new[] { 1, 3 }, g.Selection.SelectedRows);

        g.Tap(5, InputGrid.HeaderY);
        Assert.Equal(150, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void RowUnit_HasNoCorner_AndTheStripDoesNotSelect()
    {
        var g = Grid(x => x.Style.ShowRowDragHandle = true, KumikoSelectionUnit.Row);
        g.Tap(5, g.RowY(1));
        g.Tap(5, InputGrid.HeaderY);
        Assert.Empty(g.Selection.SelectedItems);
    }

    [Fact]
    public void ASecondaryClick_KeepsARangeItIsIn_AndReplacesAnother()
    {
        var g = Grid();
        g.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(2, 1));
        void RightClick(float x, float y)
        {
            g.Pointer(InputAction.Pressed, x, y, button: PointerButton.Secondary);
            g.Pointer(InputAction.Released, x, y, button: PointerButton.Secondary);
        }
        RightClick(50, g.RowY(1));
        Assert.Equal(6, g.Selection.CellSelection.CellCount);
        RightClick(50, g.RowY(4));
        Assert.Equal(Range(4, 4, 0, 0), Active(g));
    }

    [Fact]
    public void ATapOnTheEmptyArea_ClearsTheCells()
    {
        var g = Grid(rows: 2);
        g.Tap(50, g.RowY(0));
        g.Tap(50, g.RowY(4));
        Assert.True(g.Selection.CellSelection.IsEmpty);
        Assert.False(g.Selection.CurrentCell.IsValid);
    }

    // ── Keys ──

    [Fact]
    public void Arrows_MoveAndCollapse_ShiftExtends()
    {
        var g = Grid();
        g.Tap(50, g.RowY(1));
        g.Key(KumikoKey.Down);
        Assert.Equal(Range(2, 2, 0, 0), Active(g));
        g.Key(KumikoKey.Down, Shift);
        g.Key(KumikoKey.Right, Shift);
        Assert.Equal(Range(2, 3, 0, 1), Active(g));
        g.Key(KumikoKey.PageDown, Shift);
        Assert.True(Active(g).BottomRow > 6);
        g.Key(KumikoKey.Home, Shift);
        Assert.Equal((0, 0), (Active(g).FirstDisplayColumn, Active(g).LastDisplayColumn));
        g.Key(KumikoKey.Up);
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    public void CommandArrows_GoToTheEdges(InputModifiers command)
    {
        var g = Grid();
        g.Tap(150, g.RowY(1));
        g.Key(KumikoKey.Down, command | Shift);
        Assert.Equal(Range(1, 29, 1, 1), Active(g));
        Assert.True(g.Scroll.OffsetY > 0);
        g.Key(KumikoKey.Right, command | Shift);
        Assert.Equal(Range(1, 29, 1, 4), Active(g));
        g.Key(KumikoKey.Up, command);
        Assert.Equal(Range(0, 0, 4, 4), Active(g));
        g.Key(KumikoKey.Left, command);
        Assert.Equal(Range(0, 0, 0, 0), Active(g));
        g.Key(KumikoKey.End, command);
        Assert.Equal(Range(29, 29, 4, 4), Active(g));
        g.Key(KumikoKey.A, command);
        Assert.Equal(150, g.Selection.CellSelection.CellCount);
        g.Key(KumikoKey.Escape);
        Assert.True(g.Selection.CellSelection.IsEmpty);
    }

    [Fact]
    public void SpaceKeys_WidenTheRange_AlsoWhenDeliveredAsText()
    {
        var g = Grid();
        g.Selection.SelectRange(new CellPosition(1, 1), new CellPosition(2, 2));
        g.Key(KumikoKey.Space, Ctrl);
        Assert.Equal(KumikoCellRange.EntireDisplayColumns(1, 2).SpansAllRows, Active(g).SpansAllRows);
        Assert.Equal(60, g.Selection.CellSelection.CellCount);
        g.Key(KumikoKey.Right, Shift); // still whole columns
        Assert.True(Active(g).SpansAllRows);

        g.Selection.SelectRange(new CellPosition(1, 1), new CellPosition(2, 2));
        Assert.True(g.Key(KumikoKey.Character, Shift, ' ').Handled);
        Assert.False(g.Edit.IsEditing);
        Assert.Equal(new[] { 1, 2 }, g.Selection.SelectedRows);
        g.Key(KumikoKey.Down, Shift);
        Assert.Equal(new[] { 1, 2, 3 }, g.Selection.SelectedRows);
    }

    [Fact]
    public void Space_TogglesTheCell_OrTheRow()
    {
        var g = Grid();
        g.Tap(50, g.RowY(1));
        g.Key(KumikoKey.Space);
        Assert.True(g.Selection.CellSelection.IsEmpty);
        g.Key(KumikoKey.Space);
        Assert.Equal(Range(1, 1, 0, 0), Active(g));

        var rows = Grid(unit: KumikoSelectionUnit.RowOrCell);
        rows.Tap(50, rows.RowY(1));
        rows.Key(KumikoKey.Space);
        Assert.Equal(new[] { 1 }, rows.Selection.SelectedRows);
        rows.Key(KumikoKey.Space);
        Assert.True(rows.Selection.CellSelection.IsEmpty);
    }

    [Fact]
    public void Tab_AndEnterInTheEditor_CollapseToTheNewCell()
    {
        var g = Grid(x =>
        {
            foreach (var column in x.Source.Columns) column.EditTriggers = EditTrigger.F2Key;
        });
        g.Selection.SelectRange(new CellPosition(1, 0), new CellPosition(3, 2));
        g.Select(1, 0);
        g.Key(KumikoKey.Tab);
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
        Assert.True(g.Selection.IsCellSelected(1, 1));
        g.Key(KumikoKey.Enter);
        Assert.Equal(Range(2, 2, 1, 1), Active(g));
    }

    [Fact]
    public void MultipleMode_KeysMove_AndSpaceToggles()
    {
        var g = Grid(x => x.Selection.Mode = KumikoSelectionMode.Multiple);
        g.Tap(50, g.RowY(1));
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.Tab);
        g.Key(KumikoKey.Escape); // the editor Tab opened
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
        g.Key(KumikoKey.Space);
        Assert.Equal(2, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void RowUnit_CommandArrows_StillMoveOneRow()
    {
        var g = Grid(unit: KumikoSelectionUnit.Row);
        g.Tap(50, g.RowY(1));
        g.Key(KumikoKey.Down, Ctrl);
        Assert.Equal(2, g.Selection.CurrentCell.Row);
        Assert.False(g.Key(KumikoKey.A, Cmd).Handled);
    }
}
