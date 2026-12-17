using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// <see cref="EditSession.CellReadOnlyResolver"/> (#358): a cell the rule locks cannot be edited by any path, Tab skips
/// it without scanning a large grid, and <see cref="KumikoStyle.ReadOnlyCellStyle"/> shows it.
/// </summary>
public class CellReadOnlyResolverTests
{
    /// <summary>A grid whose rule locks the rows of <paramref name="lockedRows"/>.</summary>
    private static InputGrid Locked(int rows, params int[] lockedRows)
    {
        var grid = new InputGrid(rows);
        var locked = lockedRows.Select(r => grid.Items[r]).ToHashSet();
        grid.Edit.CellReadOnlyResolver = (item, _) => locked.Contains((InputGrid.Item)item);
        return grid;
    }

    // ── Every edit path ───────────────────────────────────────────

    [Fact]
    public void WithoutAResolver_OnlyTheGridAndTheColumnDecide()
    {
        var grid = new InputGrid(3);
        Assert.Null(grid.Edit.CellReadOnlyResolver);
        Assert.False(grid.Edit.IsCellReadOnly(grid.Items[0], grid.Name));

        grid.Name.IsReadOnly = true;
        Assert.True(grid.Edit.IsCellReadOnly(grid.Items[0], grid.Name));
        Assert.False(grid.Edit.IsCellReadOnly(grid.Items[0], grid.Age));

        grid.Edit.IsReadOnly = true;
        Assert.True(grid.Edit.IsCellReadOnly(grid.Items[0], grid.Age));
    }

    [Fact]
    public void TheResolver_CannotLiftTheColumnsReadOnly()
    {
        var grid = new InputGrid(3);
        grid.Name.IsReadOnly = true;
        grid.Edit.CellReadOnlyResolver = (_, _) => false;

        Assert.True(grid.Edit.IsCellReadOnly(grid.Items[0], grid.Name));
    }

    [Fact]
    public void IsCellReadOnly_RejectsNull()
    {
        var grid = new InputGrid(1);
        Assert.Throws<ArgumentNullException>(() => grid.Edit.IsCellReadOnly(null!, grid.Name));
        Assert.Throws<ArgumentNullException>(() => grid.Edit.IsCellReadOnly(grid.Items[0], null!));
    }

    [Theory]
    [InlineData(KumikoKey.F2)]
    [InlineData(KumikoKey.Enter)]
    public void Keys_DoNotOpenALockedCell(KumikoKey key)
    {
        var grid = Locked(4, 1);

        grid.Select(1, 0);
        grid.Key(key);
        Assert.False(grid.Edit.IsEditing);

        grid.Select(2, 0);
        grid.Key(key);
        Assert.True(grid.Edit.IsEditing);
    }

    [Fact]
    public void Typing_DoesNotOpenALockedCell()
    {
        var grid = Locked(4, 1);
        grid.Select(1, 0);

        grid.Type('x');

        Assert.False(grid.Edit.IsEditing);
        Assert.Equal("N01", grid.Items[1].Name);
    }

    [Theory]
    [InlineData(EditTrigger.SingleTap, 1)]
    [InlineData(EditTrigger.DoubleTap, 2)]
    public void Taps_DoNotOpenALockedCell_ButSelectIt(EditTrigger trigger, int clicks)
    {
        var grid = Locked(4, 1);
        grid.Edit.EditTriggers = trigger;

        grid.Tap(20, grid.RowY(1), clicks: clicks);

        Assert.False(grid.Edit.IsEditing);
        Assert.Equal(new CellPosition(1, 0), grid.Selection.CurrentCell);

        grid.Tap(20, grid.RowY(2), clicks: clicks);
        Assert.True(grid.Edit.IsEditing);
    }

    [Fact]
    public void BeginEdit_RefusesALockedCell_WithoutRaisingCellBeginEdit()
    {
        var grid = Locked(4, 1);
        int raised = 0;
        grid.Edit.CellBeginEdit += (_, _) => raised++;

        Assert.False(grid.Edit.BeginEdit(1, 0, grid.Name, grid.Source, new KumikoRect(0, 0, 100, 30)));

        Assert.Equal(0, raised);
    }

    [Fact]
    public void TheResolver_IsAskedAtEachAttempt_AndGetsTheColumn()
    {
        var grid = new InputGrid(3);
        bool approved = false;
        grid.Edit.CellReadOnlyResolver = (_, column) => approved && column.PropertyName == "Score";

        Assert.True(grid.Edit.BeginEdit(0, 4, grid.Score, grid.Source, new KumikoRect(0, 0, 100, 30)));
        grid.Edit.CancelEdit();

        approved = true;
        Assert.False(grid.Edit.BeginEdit(0, 4, grid.Score, grid.Source, new KumikoRect(0, 0, 100, 30)));
        Assert.True(grid.Edit.BeginEdit(0, 0, grid.Name, grid.Source, new KumikoRect(0, 0, 100, 30)));
    }

    [Fact]
    public void AnOpenEditor_StillCommits_WhenItsCellBecomesLocked()
    {
        var grid = new InputGrid(3);
        grid.Select(0, 0);
        grid.Type('x');
        grid.Edit.CellReadOnlyResolver = (_, _) => true;

        Assert.True(grid.Edit.IsEditing);
        Assert.True(grid.Edit.CommitEdit(grid.Source));
        Assert.Equal("x", grid.Items[0].Name);
    }

    [Fact]
    public void ALockedRow_CanStillBeDeleted()
    {
        var grid = Locked(4, 1);
        grid.Input.AllowDeleting = true;
        grid.Select(1, 0);
        grid.Selection.HandleRowSelection(1, false, false);

        grid.Key(KumikoKey.Delete);

        Assert.Equal(3, grid.Items.Count);
    }

    [Fact]
    public void SettingTheResolver_AsksForARedraw()
    {
        var session = new EditSession();
        int redraws = 0;
        session.NeedsRedraw += (_, _) => redraws++;
        Func<object, KumikoColumn, bool> rule = (_, _) => true;

        session.CellReadOnlyResolver = rule;
        session.CellReadOnlyResolver = rule;

        Assert.Equal(1, redraws);
    }

    // ── Boolean cells ─────────────────────────────────────────────

    private sealed class Flag
    {
        public bool On { get; set; }
    }

    private static (InputGrid Grid, Flag[] Flags, KumikoColumn Column) Flags()
    {
        var grid = new InputGrid(0);
        var flags = Enumerable.Range(0, 3).Select(_ => new Flag()).ToArray();
        var column = new KumikoColumn { Header = "On", PropertyName = "On", ColumnType = KumikoColumnType.Boolean, Width = 80 };
        grid.Source.SetColumns(new[] { column });
        grid.Source.SetItems(flags);
        grid.Edit.CellReadOnlyResolver = (item, _) => ReferenceEquals(item, flags[0]);
        grid.Render();
        return (grid, flags, column);
    }

    [Fact]
    public void BooleanToggles_LeaveALockedCellAlone()
    {
        var (grid, flags, column) = Flags();

        grid.Edit.ToggleBooleanCell(0, 0, column, grid.Source);
        grid.Tap(40, grid.RowY(0));              // the check box
        grid.Tap(40, grid.RowY(0), clicks: 2);
        grid.Select(0, 0);
        grid.Key(KumikoKey.Enter);
        grid.Key(KumikoKey.F2);
        grid.Type(' ');
        Assert.False(flags[0].On);

        grid.Tap(40, grid.RowY(1));
        Assert.True(flags[1].On);
    }

    [Fact]
    public void Space_OnALockedBooleanCell_TogglesTheRowSelection_LikeAnyOtherCell()
    {
        var (grid, flags, _) = Flags();
        grid.Select(0, 0);
        bool selected = grid.Selection.IsRowSelected(0);

        grid.Key(KumikoKey.Space);

        Assert.False(flags[0].On);
        Assert.NotEqual(selected, grid.Selection.IsRowSelected(0));
    }

    [Fact]
    public void ALockedCheckBox_ShowsNoHandCursor()
    {
        var (grid, _, _) = Flags();

        grid.Hover(40, grid.RowY(0));
        Assert.Equal(KumikoCursor.Default, grid.Input.Cursor);

        grid.Hover(40, grid.RowY(1));
        Assert.Equal(KumikoCursor.Hand, grid.Input.Cursor);
    }

    [Fact]
    public void ADoubleTap_InAReadOnlyGrid_DoesNotToggle()
    {
        var (grid, flags, column) = Flags();
        grid.Edit.IsReadOnly = true;

        grid.Tap(40, grid.RowY(1), clicks: 2);
        grid.Edit.ToggleBooleanCell(1, 0, column, grid.Source);

        Assert.False(flags[1].On);
    }

    // ── CellBeginEdit carries the item ────────────────────────────

    [Fact]
    public void CellBeginEdit_HasTheItem_ForAnEditorAndForAToggle()
    {
        var grid = new InputGrid(3);
        object? seen = null;
        grid.Edit.CellBeginEdit += (_, e) => seen = e.DataItem;
        grid.Select(2, 0);
        grid.Key(KumikoKey.F2);
        Assert.Same(grid.Items[2], seen);

        var (flagGrid, flags, _) = Flags();
        flagGrid.Edit.CellBeginEdit += (_, e) => seen = e.DataItem;
        flagGrid.Tap(40, flagGrid.RowY(1));
        Assert.Same(flags[1], seen);
    }

    // ── Tab ───────────────────────────────────────────────────────

    [Fact]
    public void Tab_SkipsLockedRows_InBothDirections()
    {
        var grid = Locked(6, 1, 2);
        grid.Select(0, 4);

        Assert.True(grid.Key(KumikoKey.Tab).Handled);
        Assert.Equal(new CellPosition(3, 0), grid.Selection.CurrentCell);
        Assert.True(grid.Edit.IsEditing);

        grid.Key(KumikoKey.Tab, InputModifiers.Shift);
        Assert.Equal(new CellPosition(0, 4), grid.Selection.CurrentCell);
    }

    [Fact]
    public void Tab_SkipsLockedCellsWithinARow()
    {
        var grid = new InputGrid(3);
        grid.Edit.CellReadOnlyResolver = (item, column) =>
            ReferenceEquals(item, grid.Items[0]) && column.PropertyName is "Age" or "City";
        grid.Select(0, 0);

        grid.Key(KumikoKey.Tab);
        Assert.Equal(new CellPosition(0, 3), grid.Selection.CurrentCell);

        grid.Key(KumikoKey.Tab, InputModifiers.Shift);
        Assert.Equal(new CellPosition(0, 0), grid.Selection.CurrentCell);
    }

    [Fact]
    public void Tab_SkipsGroupHeaders_AndFollowsTheDisplayOrder()
    {
        var grid = new InputGrid(4, configure: g =>
        {
            g.Score.FreezeMode = ColumnFreezeMode.Left; // shown first
            g.Source.AddGroupDescription(new GroupDescription("City"));
        });
        // Rows: header Oslo, N00, N02, header Rome, N01, N03
        grid.Edit.CellReadOnlyResolver = (item, _) => ReferenceEquals(item, grid.Items[1]);
        grid.Select(2, 3);

        grid.Key(KumikoKey.Tab);

        Assert.Equal(new CellPosition(5, 4), grid.Selection.CurrentCell);
    }

    [Fact]
    public void Tab_WithOnlyLockedRowsLeft_LeavesTheGrid()
    {
        var grid = Locked(4, 2, 3);
        grid.Select(1, 4);

        Assert.False(grid.Input.WouldHandleTab(grid.Selection, grid.Source, backwards: false));
        Assert.False(grid.Key(KumikoKey.Tab).Handled);
        Assert.Equal(new CellPosition(1, 4), grid.Selection.CurrentCell);
    }

    [Fact]
    public void Tab_InALargeLockedGrid_LooksAtAFewRowsOnly_AndStillMovesOn()
    {
        var grid = new InputGrid(100_000);
        int calls = 0;
        grid.Edit.CellReadOnlyResolver = (_, _) => { calls++; return true; };
        grid.Select(10, 4);

        Assert.True(grid.Key(KumikoKey.Tab).Handled);

        Assert.Equal(new CellPosition(11, 0), grid.Selection.CurrentCell);
        Assert.False(grid.Edit.IsEditing);
        Assert.InRange(calls, 1, 1000);
    }

    // ── Edit form ─────────────────────────────────────────────────

    [Fact]
    public void AForm_ShowsLockedFieldsReadOnly()
    {
        var grid = new InputGrid(2);
        grid.Edit.CellReadOnlyResolver = (item, column) =>
            ReferenceEquals(item, grid.Items[0]) && column.PropertyName == "Score";

        var form = grid.Edit.CreateEditForm(grid.Source, grid.Items[0]);
        Assert.True(form.GetField("Score")!.IsReadOnly);
        Assert.False(form.GetField("Name")!.IsReadOnly);
        Assert.False(grid.Edit.CreateEditForm(grid.Source, grid.Items[1]).GetField("Score")!.IsReadOnly);
    }

    // ── Style ─────────────────────────────────────────────────────

    private static readonly KumikoColor Muted = new(1, 2, 3);

    [Fact]
    public void ReadOnlyCellStyle_AppliesToLockedCellsOnly()
    {
        var grid = Locked(4, 1);
        grid.Age.IsReadOnly = true; // read-only by column: not styled
        grid.Style.ReadOnlyCellStyle = new KumikoCellStyle { TextColor = Muted };

        var ctx = grid.RenderRecorded();

        Assert.Equal(Muted, ctx.SingleText("N01").Color);
        Assert.Equal(grid.Style.CellTextColor, ctx.SingleText("N02").Color);
        Assert.Equal(grid.Style.CellTextColor, ctx.SingleText("22").Color);
    }

    [Fact]
    public void ReadOnlyCellStyle_IsUnderTheCellAndColumnStyles_AndOverTheRowStyle()
    {
        var grid = Locked(4, 1);
        var row = new KumikoColor(9, 9, 9);
        var column = new KumikoColor(8, 8, 8);
        var cell = new KumikoColor(7, 7, 7);
        grid.Style.ReadOnlyCellStyle = new KumikoCellStyle { TextColor = Muted };
        grid.Style.RowStyleResolver = _ => new KumikoRowStyle { TextColor = row };
        grid.Selection.Clear();

        Assert.Equal(Muted, grid.RenderRecorded().SingleText("N01").Color);

        grid.Name.CellStyle = new KumikoCellStyle { TextColor = column };
        Assert.Equal(column, grid.RenderRecorded().SingleText("N01").Color);

        grid.Style.CellStyleResolver = (_, _) => new KumikoCellStyle { TextColor = cell };
        Assert.Equal(cell, grid.RenderRecorded().SingleText("N01").Color);
    }

    [Fact]
    public void TheResolver_IsNotAskedWhileRendering_WithoutAStyle()
    {
        var grid = new InputGrid(4);
        int calls = 0;
        grid.Edit.CellReadOnlyResolver = (_, _) => { calls++; return true; };

        grid.RenderRecorded();
        Assert.Equal(0, calls);

        grid.Style.ReadOnlyCellStyle = new KumikoCellStyle { TextColor = Muted };
        grid.RenderRecorded();
        Assert.True(calls > 0);
    }

    // ── Row menu and announcement ─────────────────────────────────

    [Fact]
    public void TheAnnouncement_SaysReadOnly()
    {
        var column = new KumikoColumn { Header = "Name", PropertyName = "Name" };

        Assert.Equal("Name: Ann, row 1, column 1, read only",
            KumikoAnnouncements.CurrentCell(KumikoStrings.Default, column, 0, 0, "Ann", isReadOnly: true));
        Assert.Equal("Name: Ann, row 1, column 1",
            KumikoAnnouncements.CurrentCell(KumikoStrings.Default, column, 0, 0, "Ann", isReadOnly: false));
    }
}
