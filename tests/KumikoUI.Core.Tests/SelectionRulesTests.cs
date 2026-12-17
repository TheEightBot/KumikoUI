using System.Collections.ObjectModel;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// Which rows can be selected (<see cref="KumikoSelectionModel.CanSelectItem"/>) and canceling a change
/// (<see cref="KumikoSelectionModel.SelectionChanging"/>), through every way to select (#357).
/// </summary>
public class SelectionRulesTests
{
    // Rows 2, 5, 8, ... are locked
    private static bool NotLocked(object item) => ((InputGrid.Item)item).Score / 10 % 3 != 2;

    private static InputGrid Locked(int rows = 10, KumikoSelectionMode mode = KumikoSelectionMode.Extended) =>
        new(rows, configure: g =>
        {
            g.Selection.Mode = mode;
            g.Selection.CanSelectItem = NotLocked;
        });

    private static int[] Rows(InputGrid g) => g.Selection.SelectedRows.Order().ToArray();

    // ── CanSelectItem ──

    [Fact]
    public void Tap_OnALockedRow_MovesTheCurrentCell_AndKeepsTheSelection()
    {
        var g = Locked();
        g.Tap(20, g.RowY(1));
        g.Tap(20, g.RowY(2));

        Assert.Equal(new[] { 1 }, Rows(g));
        Assert.Equal(new CellPosition(2, 0), g.Selection.CurrentCell);
    }

    [Fact]
    public void CtrlTap_OnALockedRow_DoesNotAddIt()
    {
        var g = Locked();
        g.Tap(20, g.RowY(0));
        g.Tap(20, g.RowY(2), InputModifiers.Control);
        g.Tap(20, g.RowY(3), InputModifiers.Control);

        Assert.Equal(new[] { 0, 3 }, Rows(g));
    }

    [Fact]
    public void ShiftTap_SelectsTheRowsOfTheRangeThatCanBe()
    {
        var g = Locked();
        g.Tap(20, g.RowY(1));
        g.Tap(20, g.RowY(5), InputModifiers.Shift);

        Assert.Equal(new[] { 1, 3, 4 }, Rows(g));
    }

    [Fact]
    public void ShiftTap_CanStartAtALockedRow()
    {
        var g = Locked();
        g.Tap(20, g.RowY(2));
        g.Tap(20, g.RowY(4), InputModifiers.Shift);

        Assert.Equal(new[] { 3, 4 }, Rows(g));
    }

    [Fact]
    public void Arrows_RestOnALockedRow_WithoutSelectingIt()
    {
        var g = Locked();
        g.Tap(20, g.RowY(1));
        g.Key(KumikoKey.Down);
        Assert.Equal(2, g.Selection.CurrentCell.Row);
        Assert.Equal(new[] { 1 }, Rows(g));

        g.Key(KumikoKey.Down);
        Assert.Equal(new[] { 3 }, Rows(g));

        g.Key(KumikoKey.Down, InputModifiers.Shift);
        g.Key(KumikoKey.Down, InputModifiers.Shift);
        g.Key(KumikoKey.Down, InputModifiers.Shift);
        Assert.Equal(new[] { 3, 4, 6 }, Rows(g));
    }

    [Fact]
    public void Space_DoesNotSelectALockedRow()
    {
        var g = Locked();
        g.Select(2, 0);
        g.Key(KumikoKey.Space);
        Assert.Empty(Rows(g));
    }

    [Fact]
    public void CtrlA_LeavesLockedRowsOut()
    {
        var g = Locked();
        g.Key(KumikoKey.A, InputModifiers.Control);
        Assert.Equal(new[] { 0, 1, 3, 4, 6, 7, 9 }, Rows(g));
    }

    [Theory]
    [InlineData(KumikoSelectionMode.Single)]
    [InlineData(KumikoSelectionMode.Multiple)]
    [InlineData(KumikoSelectionMode.Extended)]
    public void EveryMethod_SkipsLockedItems(KumikoSelectionMode mode)
    {
        var g = Locked(mode: mode);
        var s = g.Selection;

        s.Select(g.Items[2]);
        Assert.Empty(Rows(g));

        s.SetSelectedItems(new[] { g.Items[1], g.Items[2] });
        Assert.Equal(new[] { 1 }, Rows(g));

        s.SelectRange(1, 2);
        Assert.Equal(new[] { 1 }, Rows(g));

        s.SetRangeSelected(1, 2, true);
        Assert.Equal(new[] { 1 }, Rows(g));

        s.HandleCheckBoxToggle(2, shift: false);
        Assert.Equal(new[] { 1 }, Rows(g));
        Assert.Equal(2, s.CurrentCell.Row);
    }

    [Fact]
    public void SettingTheRule_DropsWhatItRejects_InOneChange()
    {
        var g = new InputGrid(10);
        g.Selection.SelectAll();
        var changes = new List<KumikoSelectionChangedEventArgs>();
        g.Selection.SelectionChanged += (_, e) => changes.Add(e);

        g.Selection.CanSelectItem = NotLocked;

        Assert.Equal(new object[] { g.Items[2], g.Items[5], g.Items[8] }, Assert.Single(changes).RemovedItems);
    }

    [Fact]
    public void RefreshSelectability_DropsNewlyRejectedItems_WithOneEvent_AndCannotBeCanceled()
    {
        var locked = new HashSet<object>();
        var g = new InputGrid(6, configure: x => x.Selection.CanSelectItem = item => !locked.Contains(item));
        g.Selection.SelectAll();
        g.Selection.SelectionChanging += (_, e) => e.Cancel = true;
        int changes = 0;
        g.Selection.SelectionChanged += (_, _) => changes++;

        locked.Add(g.Items[1]);
        locked.Add(g.Items[3]);
        Assert.Equal(6, Rows(g).Length); // nothing until asked

        g.Selection.RefreshSelectability();
        g.Selection.RefreshSelectability();

        Assert.Equal(new[] { 0, 2, 4, 5 }, Rows(g));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ARuleThatThrows_LeavesTheSelectionAsItWas()
    {
        var g = new InputGrid(6);
        g.Selection.Select(g.Items[0]);
        g.Selection.CanSelectItem = item => item == g.Items[4] ? throw new FormatException() : true;

        Assert.Throws<FormatException>(() => g.Selection.SelectAll());

        Assert.Equal(new[] { 0 }, Rows(g));
        Assert.True(g.Selection.IsSelected(g.Items[0]));
    }

    [Fact]
    public void GroupRows_AreNeverPassedToTheRule()
    {
        var g = new InputGrid(6, configure: x => x.Source.AddGroupDescription(new GroupDescription("City")));
        var asked = new List<object>();
        g.Selection.CanSelectItem = item => { asked.Add(item); return true; };

        g.Selection.SelectAll();

        Assert.All(asked, item => Assert.IsType<InputGrid.Item>(item));
        Assert.Equal(6, g.Selection.SelectedItems.Count);
    }

    [Fact]
    public void ContextMenu_OnALockedRow_ClearsTheSelection_SoItsCommandsActOnNothing()
    {
        var g = Locked();
        g.Tap(20, g.RowY(1));
        g.Pointer(InputAction.Pressed, 20, g.RowY(2), button: PointerButton.Secondary);
        g.Pointer(InputAction.Released, 20, g.RowY(2), button: PointerButton.Secondary);

        Assert.Empty(Rows(g));
        Assert.Equal(2, g.Selection.CurrentCell.Row);
    }

    // ── Check-all ──

    [Fact]
    public void CheckAllState_CountsOnlyRowsThatCanBeSelected()
    {
        var g = Locked();
        Assert.False(g.Selection.CheckAllState);
        g.Selection.Select(g.Items[0]);
        Assert.Null(g.Selection.CheckAllState);
        g.Selection.SelectAll();
        Assert.True(g.Selection.CheckAllState);

        g.Source.SetFilter(item => ((InputGrid.Item)item).Score < 50); // rows 0 to 4, all still selected
        Assert.True(g.Selection.CheckAllState);
        g.Selection.Deselect(g.Items[0]);
        Assert.Null(g.Selection.CheckAllState);
    }

    [Fact]
    public void CheckAllState_AsksTheRuleOncePerView()
    {
        int asked = 0;
        var g = new InputGrid(10);
        g.Selection.CanSelectItem = _ => { asked++; return true; };
        g.Selection.SelectAll();
        _ = g.Selection.CheckAllState;
        asked = 0;

        for (int i = 0; i < 5; i++) _ = g.Selection.CheckAllState;

        Assert.Equal(0, asked);
    }

    // ── SelectionChanging ──

    [Fact]
    public void SelectionChanging_ReportsTheDelta_WhileTheOldSelectionIsStillInPlace()
    {
        var g = new InputGrid(6);
        g.Tap(20, g.RowY(1));
        KumikoSelectionChangingEventArgs? args = null;
        int[]? during = null;
        var order = new List<string>();
        g.Selection.SelectionChanging += (_, e) => { args = e; during = Rows(g); order.Add("changing"); };
        g.Selection.SelectionChanged += (_, _) => order.Add("changed");

        g.Tap(20, g.RowY(3));

        Assert.Equal(new object[] { g.Items[3] }, args!.AddedItems);
        Assert.Equal(new object[] { g.Items[1] }, args.RemovedItems);
        Assert.Equal(KumikoSelectionChangeReason.Pointer, args.Reason);
        Assert.Equal(new[] { 1 }, during);
        Assert.Equal(new[] { "changing", "changed" }, order);
        Assert.Equal(new[] { 3 }, Rows(g));
    }

    [Fact]
    public void Cancel_KeepsTheSelection_AndRaisesNothing_ForEveryChange()
    {
        var g = new InputGrid(6);
        g.Selection.SetSelectedItems(new[] { g.Items[1], g.Items[2] });
        g.Select(1, 0);
        int changed = 0;
        g.Selection.SelectionChanging += (_, e) => e.Cancel = true;
        g.Selection.SelectionChanged += (_, _) => changed++;

        g.Tap(20, g.RowY(4));
        g.Tap(20, g.RowY(1), InputModifiers.Control);
        g.Tap(20, g.RowY(5), InputModifiers.Shift);
        g.Key(KumikoKey.A, InputModifiers.Control);
        g.Key(KumikoKey.Up);
        g.Key(KumikoKey.Space);
        g.Selection.SelectAll();
        g.Selection.Select(g.Items[0]);
        g.Selection.Deselect(g.Items[1]);
        g.Selection.SelectRange(0, 5);
        g.Selection.HandleCheckBoxToggle(3, false);
        g.Selection.Clear();

        Assert.Equal(0, changed);
        Assert.Equal(new[] { 1, 2 }, Rows(g));
        Assert.True(g.Selection.IsSelected(g.Items[1]) && g.Selection.IsSelected(g.Items[2]));
        Assert.True(g.Selection.CurrentCell.IsValid); // the canceled Clear kept it
    }

    [Fact]
    public void Cancel_KeepsTheRangeAnchor()
    {
        var g = new InputGrid(6);
        g.Tap(20, g.RowY(1));
        bool cancel = true;
        g.Selection.SelectionChanging += (_, e) => e.Cancel = cancel;
        g.Tap(20, g.RowY(4));
        cancel = false;

        g.Tap(20, g.RowY(3), InputModifiers.Shift);

        Assert.Equal(new[] { 1, 2, 3 }, Rows(g));
    }

    [Fact]
    public void SelectionChanging_CanEnforceALimit()
    {
        var g = new InputGrid(6, configure: x => x.Selection.Mode = KumikoSelectionMode.Multiple);
        g.Selection.SelectionChanging += (_, e) =>
            e.Cancel = g.Selection.SelectedItems.Count + e.AddedItems.Count - e.RemovedItems.Count > 2;

        for (int row = 0; row < 4; row++) g.Tap(20, g.RowY(row));

        Assert.Equal(new[] { 0, 1 }, Rows(g));
    }

    [Fact]
    public void Reasons_NameWhatAsked()
    {
        var g = new InputGrid(6);
        var reasons = new List<KumikoSelectionChangeReason>();
        g.Selection.SelectionChanging += (_, e) => reasons.Add(e.Reason);

        g.Tap(20, g.RowY(0));
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.A, InputModifiers.Control);
        g.Selection.Deselect(g.Items[0]);
        new KumikoSelectionBinder(g.Selection).SetSelectedItem(g.Items[3]);
        g.Key(KumikoKey.Escape);

        Assert.Equal(new[]
        {
            KumikoSelectionChangeReason.Pointer, KumikoSelectionChangeReason.Keyboard, KumikoSelectionChangeReason.SelectAll,
            KumikoSelectionChangeReason.Programmatic, KumikoSelectionChangeReason.Binding, KumikoSelectionChangeReason.Keyboard,
        }, reasons);
    }

    [Fact]
    public void ItemsThatLeaveTheView_LeaveTheSelection_WithoutAsking()
    {
        var g = new InputGrid(6);
        g.Selection.SelectAll();
        int asked = 0;
        g.Selection.SelectionChanging += (_, e) => { asked++; e.Cancel = true; };

        g.Source.SetFilter(item => ((InputGrid.Item)item).Score < 30);

        Assert.Equal(0, asked);
        Assert.Equal(new[] { 0, 1, 2 }, Rows(g));
    }

    [Fact]
    public void ChangingTheSelectionFromAHandler_Throws_AndChangesNothing()
    {
        var g = new InputGrid(6);
        g.Selection.SelectionChanging += (_, _) => g.Selection.SelectAll();

        Assert.Throws<InvalidOperationException>(() => g.Selection.Select(g.Items[0]));
        Assert.Empty(Rows(g));
    }

    [Fact]
    public void AHandlerThatMovesTheRows_StillSelectsTheRightItem()
    {
        var g = new InputGrid(6);
        g.Selection.SelectionChanging += (_, _) =>
        {
            g.Source.SetSort(g.Score, KumikoSortDirection.Descending);
        };

        g.Selection.Select(g.Items[1]);

        Assert.Equal(new[] { 4 }, Rows(g));
        Assert.Same(g.Items[1], Assert.Single(g.Selection.SelectedItems));
    }

    // ── Binder ──

    [Fact]
    public void Binder_RemovesAnItemTheRuleRejects_FromTheViewModelsList()
    {
        var g = Locked();
        var binder = new KumikoSelectionBinder(g.Selection);
        var list = new ObservableCollection<object>();
        binder.AttachSelectedItems(list);

        list.Add(g.Items[0]);
        list.Add(g.Items[2]);

        Assert.Equal(new object[] { g.Items[0] }, list);
        Assert.Equal(new[] { 0 }, Rows(g));
    }

    [Fact]
    public void Binder_LeavesAListItCannotCorrect_WhenOthersListen()
    {
        var g = Locked();
        var binder = new KumikoSelectionBinder(g.Selection);
        var list = new ObservableCollection<object>();
        list.CollectionChanged += (_, _) => { };
        binder.AttachSelectedItems(list);

        list.Add(g.Items[2]); // an ObservableCollection with two listeners refuses a nested change

        Assert.Single(list);
        Assert.Empty(Rows(g));
    }

    [Fact]
    public void Binder_UndoesACanceledChange_InTheList()
    {
        var g = new InputGrid(6);
        var binder = new KumikoSelectionBinder(g.Selection);
        var list = new ObservableCollection<object> { g.Items[0] };
        binder.AttachSelectedItems(list);
        g.Selection.SelectionChanging += (_, e) => e.Cancel = true;

        list.Add(g.Items[1]);
        Assert.Equal(new object[] { g.Items[0] }, list);

        list.Clear();
        Assert.Equal(new object[] { g.Items[0] }, list);
        Assert.Equal(new[] { 0 }, Rows(g));
    }

    [Fact]
    public void Binder_CanceledSelectedItem_MovesNothing()
    {
        var g = new InputGrid(6);
        var binder = new KumikoSelectionBinder(g.Selection);
        binder.SetSelectedItem(g.Items[1]);
        g.Selection.SelectionChanging += (_, e) => e.Cancel = true;

        binder.SetSelectedItem(g.Items[4]);

        Assert.Same(g.Items[1], binder.SelectedItem);
        Assert.Equal(1, binder.SelectedIndex);
        Assert.Equal(1, binder.CurrentCell.Row);
    }

    // ── Selection column ──

    [Fact]
    public void SelectionColumn_DrawsALockedRowsBoxDimmed_AndATapDoesNotToggleIt()
    {
        var g = Locked();
        g.Source.SetColumns(new[] { new KumikoSelectionColumn(), g.Name });
        g.Render();

        g.Tap(20, g.RowY(2));
        Assert.Empty(Rows(g));
        g.Tap(20, g.RowY(1));
        Assert.Equal(new[] { 1 }, Rows(g));

        var boxes = g.RenderRecorded().Ops
            .Where(o => o.Kind == DrawOpKind.DrawRect && Math.Abs(o.Rect.Width - 16f) < 0.01f && o.Rect.Y > 40 && o.Rect.Right <= 44)
            .ToDictionary(o => (int)((o.Rect.Y - 40) / 36), o => o.Color.A);
        Assert.True(boxes[2] < 255, "the locked row's box is dimmed");
        Assert.Equal(255, boxes[1]);
        Assert.Equal(255, boxes[3]);
    }
}
