using System.Collections.ObjectModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// Resizing a row by its bottom edge (#403), and the heights it leaves behind. <see cref="InputGrid"/> geometry: header
/// 40 px, rows 36 px, so the edge of row 0 is at 76 and that of row 1 at 112; the viewport is 300 x 256.
/// </summary>
public class RowResizeTests
{
    private static InputGrid Grid(int rows = 30, Action<InputGrid>? more = null) => new(rows, configure: g =>
    {
        g.Style.AllowRowResize = true;
        more?.Invoke(g);
    });

    private static float Top(InputGrid g, int row) => KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, row);
    private static float Height(InputGrid g, int row) => KumikoScroller.GetRowHeight(g.Source, g.Style, row);

    private static void Drag(InputGrid g, float fromY, float toY)
    {
        g.Press(50, fromY);
        g.Move(50, (fromY + toY) / 2);
        g.Render();
        g.Move(50, toY);
        g.Render();
        g.Release(50, toY);
    }

    // ── Hit testing ──

    [Theory]
    [InlineData(107.5f, HitRegion.Cell, 1)]
    [InlineData(108.5f, HitRegion.RowResizeGrip, 1)]
    [InlineData(115.5f, HitRegion.RowResizeGrip, 1)]
    [InlineData(116.5f, HitRegion.Cell, 2)]
    [InlineData(41f, HitRegion.Cell, 0)] // the header's edge is no row's
    public void AMouse_FindsTheGripOnTheBottomEdge(float y, HitRegion region, int row)
    {
        var hit = Grid().Hit(50, y);

        Assert.Equal((region, row), (hit.Region, hit.RowIndex));
    }

    [Fact]
    public void WithoutAllowRowResize_ThereIsNoGrip() => Assert.Equal(HitRegion.Cell, new InputGrid().Hit(50, 112).Region);

    [Fact]
    public void AFinger_FindsTheGripOnlyInTheDragHandleColumn()
    {
        Assert.Equal(HitRegion.Cell, Grid().Hit(50, 111, KumikoPointerDeviceType.Touch).Region);

        var g = Grid(more: x => x.Style.ShowRowDragHandle = true);
        Assert.Equal(HitRegion.RowResizeGrip, g.Hit(10, 103, KumikoPointerDeviceType.Touch).Region);
        Assert.Equal(HitRegion.RowDragHandle, g.Hit(10, 94, KumikoPointerDeviceType.Touch).Region);
        Assert.Equal(HitRegion.Cell, g.Hit(100, 111, KumikoPointerDeviceType.Touch).Region);
        Assert.Equal(HitRegion.RowResizeGrip, g.Hit(10, 111).Region); // the mouse resizes there too, instead of dragging
    }

    [Fact]
    public void GroupRows_HaveNoGrip()
    {
        var g = Grid(more: x => x.Source.AddGroupDescription(new GroupDescription("City")));
        float headerEdge = 40 + 40 + 36; // group panel, header, then the group header row

        Assert.Equal(HitRegion.GroupHeaderRow, g.Hit(150, headerEdge - 2).Region);
        Assert.Equal((HitRegion.RowResizeGrip, 1), (g.Hit(50, headerEdge + 34).Region, g.Hit(50, headerEdge + 34).RowIndex));
    }

    [Fact]
    public void AnOpenDetailsPanel_LeavesTheGripAtTheCells()
    {
        var g = Grid(more: x =>
        {
            x.Source.RowDetails.Renderer = new KumikoFieldListRowDetails();
            x.Source.RowDetails.SetExpanded(x.Items[1], true);
        });

        Assert.Equal((HitRegion.RowResizeGrip, 1), (g.Hit(50, 113).Region, g.Hit(50, 113).RowIndex));
        Assert.NotEqual(HitRegion.RowResizeGrip, g.Hit(50, 112 + 120).Region);

        Drag(g, 112, 132);
        Assert.Equal((56f, 176f), (g.Source.RowLayout.GetCellHeight(1, g.Style), Height(g, 1)));
    }

    // ── Dragging ──

    [Fact]
    public void ADrag_ResizesThatRowOnly_AndRaisesTheEventOnce()
    {
        var g = Grid();
        var events = new List<KumikoRowResizedEventArgs>();
        g.Input.RowResized += (_, e) => events.Add(e);

        Drag(g, 112, 152);

        Assert.Equal(new[] { 36f, 76f, 36f }, Enumerable.Range(0, 3).Select(r => Height(g, r)));
        Assert.Equal(152, Top(g, 2));
        var e = Assert.Single(events);
        Assert.Equal((1, (object)g.Items[1], 36f, 76f), (e.RowIndex, e.DataItem, e.OldHeight, e.NewHeight));
        Assert.Empty(g.Selection.SelectedRows);
        Assert.Equal(76f, g.Source.GetRowHeightOverride(g.Items[1]));
        Assert.Equal(152 + 18, g.RenderRecorded().SingleText("N02") is var op ? op.Rect.Y + op.Rect.Height / 2 : 0);
    }

    [Fact]
    public void AClickOnTheGrip_ChangesNothing()
    {
        var g = Grid();
        g.Input.RowResized += (_, _) => Assert.Fail("not resized");

        g.Tap(50, 112);

        Assert.Null(g.Source.GetRowHeightOverride(g.Items[1]));
        Assert.Empty(g.Selection.SelectedRows);
    }

    [Fact]
    public void APressBesideTheGrip_ThatEndsOnIt_IsATap()
    {
        var g = Grid();

        g.Press(50, 106);
        g.Release(50, 109);

        Assert.Equal(1, Assert.Single(g.Selection.SelectedRows));
    }

    [Fact]
    public void TheHeight_StaysWithinTheLimits()
    {
        var g = Grid(more: x => x.Style.MaxRowHeight = 60);

        Drag(g, 112, 300);
        Assert.Equal(60, Height(g, 1));
        Drag(g, 136, 60);
        float least = Height(g, 1);
        Assert.InRange(least, g.Style.CellFont.Size, 35);
        g.Style.MinRowHeight = 30;
        g.Render();
        Assert.Equal(30, Height(g, 1)); // the limits apply whenever they change
    }

    [Fact]
    public void ADoubleClick_FitsTheRowToItsContent()
    {
        var g = Grid(more: x =>
        {
            x.Name.TextWrap = KumikoTextWrap.Word;
            x.Items[1].Name = string.Join(' ', Enumerable.Repeat("word", 12));
            x.Input.AutoFitRowRequested += (_, e) =>
                e.Height = x.Renderer.MeasureRowContentHeight(e.RowIndex, x.Source, new RecordingDrawingContext(), x.Style);
        });
        var events = new List<KumikoRowResizedEventArgs>();
        g.Input.RowResized += (_, e) => events.Add(e);

        g.Tap(50, 112);
        g.Press(50, 112, clicks: 2);
        g.Release(50, 112, clicks: 2);

        float fitted = Height(g, 1);
        Assert.True(fitted > 50);
        Assert.Equal((36f, fitted), (Assert.Single(events).OldHeight, events[0].NewHeight));
        g.Style.RowHeightMode = KumikoRowHeightMode.Auto;
        g.Source.ClearRowHeightOverrides();
        g.Render();
        Assert.Equal(fitted, Height(g, 1));
    }

    [Fact]
    public void ResizingAFrozenRow_MovesTheScrollingRows()
    {
        var g = Grid(more: x => x.Source.FrozenRowCount = 1);
        g.Scroll.OffsetY = 100;

        Drag(g, 76, 96);

        Assert.Equal(56, Height(g, 0));
        Assert.Equal(96 - 100, Top(g, 1));
    }

    [Fact]
    public void ResizingTheLastRowAtTheEnd_FollowsThePointerWithoutRunningAway()
    {
        var g = Grid();
        g.Scroll.OffsetY = g.Scroll.MaxOffsetY;
        g.Render();
        // the edge of the last row but one
        g.Press(50, 220);
        for (int i = 1; i <= 10; i++)
        {
            g.Move(50, 220 - i);
            g.Render();
        }
        g.Release(50, 210);

        Assert.Equal(26, Height(g, 28));
    }

    [Fact]
    public void BelowTheRows_TheGridScrollsAndTheRowGrows()
    {
        var g = Grid();
        g.Press(50, 220); // row 4
        g.Move(50, 300);
        g.Render();
        Assert.True(g.Input.IsAutoScrolling);

        for (int i = 0; i < 5; i++)
        {
            Assert.True(g.Input.UpdateAutoScroll(g.Scroll));
            g.Render();
        }

        Assert.True(g.Scroll.OffsetY > 10);
        Assert.Equal(300, Top(g, 5), 0.01f); // the edge stays under the pointer
        g.Move(50, 200);
        Assert.False(g.Input.IsAutoScrolling);
        g.Release(50, 200);
    }

    [Fact]
    public void ARowThatLeavesTheView_EndsTheAutoscroll()
    {
        var g = Grid();
        g.Input.RowResized += (_, _) => Assert.Fail("the row is gone");
        g.Press(50, 220);
        g.Move(50, 300);
        g.Source.SetItems(g.Items.Take(3).ToList());
        g.Render();

        Assert.False(g.Input.UpdateAutoScroll(g.Scroll));
        Assert.False(g.Input.IsAutoScrolling);
        g.Release(50, 300);

        Assert.False(g.Source.HasRowHeightOverrides);
    }

    [Fact]
    public void ACanceledDrag_KeepsTheHeightAndReportsIt()
    {
        var g = Grid();
        int events = 0;
        g.Input.RowResized += (_, _) => events++;

        g.Press(50, 112);
        g.Move(50, 132);
        g.Pointer(InputAction.Cancelled, 50, 132);
        g.Hover(50, 190); // between two edges

        Assert.Equal((56f, 1), (Height(g, 1), events));
        Assert.Equal(KumikoCursor.Default, g.Cursors[^1]);
    }

    [Fact]
    public void TheCursor_IsUpDown_OverTheGripAndDuringTheDrag()
    {
        var g = Grid();

        g.Hover(50, 112);
        Assert.Equal(KumikoCursor.ResizeVertical, g.Cursors[^1]);
        g.Press(50, 112);
        g.Move(50, 150);
        g.Hover(50, 170);
        Assert.Equal(KumikoCursor.ResizeVertical, g.Cursors[^1]);
        g.Release(50, 150);
        g.Render();
        g.Hover(50, 170);
        Assert.Equal(KumikoCursor.Default, g.Cursors[^1]);
    }

    [Fact]
    public void AnOpenEdit_IsCommittedByThePress()
    {
        var g = Grid();
        g.Select(3, 0);
        g.Key(KumikoKey.F2);
        Assert.True(g.Edit.IsEditing);

        g.Press(50, 112);

        Assert.False(g.Edit.IsEditing);
        g.Release(50, 112);
    }

    [Fact]
    public void ARightClickOnTheGrip_IsForTheRow()
    {
        var g = Grid();
        KumikoContextRequestedEventArgs? context = null;
        g.Input.ContextRequested += (_, e) => context = e;

        g.Pointer(InputAction.Pressed, 50, 111, button: PointerButton.Secondary);
        g.Pointer(InputAction.Released, 50, 111, button: PointerButton.Secondary);

        Assert.Equal((HitRegion.Cell, 1), (context!.Region, context.RowIndex));
    }

    [Fact]
    public void EnsureVisible_UsesTheNewHeight()
    {
        var g = Grid();
        g.Source.SetRowHeight(g.Items[5], 100);
        g.Render();
        g.Select(4, 0);

        g.Key(KumikoKey.Down);
        g.Render();

        Assert.Equal(256, Top(g, 5) + 100);
    }

    // ── SetRowHeight ──

    [Fact]
    public void TheHeight_WinsOverResolverAndMode_AndNullGivesItBack()
    {
        var g = Grid(more: x =>
        {
            x.Style.RowHeightMode = KumikoRowHeightMode.Auto;
            x.Style.RowHeightResolver = (in KumikoRowHeightContext _) => 50;
        });
        Assert.Equal(50, Height(g, 1));

        g.Source.SetRowHeight(g.Items[1], 80);
        Assert.Equal(80, Height(g, 1)); // at once, not with the next frame
        g.Render();
        Assert.Equal((50f, 80f, 50f), (Height(g, 0), Height(g, 1), Height(g, 2)));
        g.Source.SetRowHeight(g.Items[1], null);
        g.Render();

        Assert.Equal(50, Height(g, 1));
        Assert.Null(g.Source.GetRowHeightOverride(g.Items[1]));
    }

    [Fact]
    public void Heights_SurviveSortAndFilter_AndGoWithTheirItems()
    {
        var items = new ObservableCollection<InputGrid.Item>(Enumerable.Range(0, 5).Select(i => new InputGrid.Item { Name = $"N{i}" }));
        var g = Grid();
        g.Source.SetItems(items);
        g.Source.SetRowHeight(items[1], 70);
        g.Source.SetRowHeight(items[2], 80);

        g.Source.ToggleSort(g.Name);
        g.Source.ToggleSort(g.Name);
        g.Render();
        Assert.Equal((80f, 70f), (Height(g, 2), Height(g, 3)));

        var gone = items[1];
        items.RemoveAt(1);
        Assert.Null(g.Source.GetRowHeightOverride(gone));
        items.Insert(0, gone);
        g.Render();
        Assert.Equal(5 * 36 + 44, Enumerable.Range(0, 5).Sum(r => Height(g, r)));
        items.Clear();
        Assert.False(g.Source.HasRowHeightOverrides);
    }

    [Fact]
    public void ClearRowHeightOverrides_MakesTheRowsUniformAgain()
    {
        var g = Grid();
        g.Source.SetRowHeight(g.Items[0], 70);
        g.Source.SetRowHeight(g.Items[29], 70);
        g.Render();
        Assert.Equal(40 + 30 * 36 + 68, g.Scroll.ContentHeight);

        g.Source.ClearRowHeightOverrides();
        g.Render();

        Assert.True(g.Source.RowLayout.IsUniform(g.Style));
        Assert.Equal(40 + 30 * 36, g.Scroll.ContentHeight);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void SetRowHeight_RejectsWhatIsNoHeight(float height)
    {
        var g = Grid();

        Assert.Throws<ArgumentOutOfRangeException>(() => g.Source.SetRowHeight(g.Items[0], height));
    }

    [Fact]
    public void SettingAHeightAboveTheViewport_KeepsTheRowsOnScreenStill()
    {
        var g = Grid();
        g.Scroll.OffsetY = 360;
        g.Render();

        g.Source.SetRowHeight(g.Items[2], 136);
        g.Render();

        Assert.Equal((460f, 40f), (g.Scroll.OffsetY, Top(g, 10)));
    }

    [Fact]
    public void AMillionRows_ResizeWithoutIndexingTheViewAgain()
    {
        var g = Grid(1_000_000, x => x.Source.BackgroundRebuildThreshold = int.MaxValue);
        g.Source.SetRowHeight(g.Items[500_000], 50);
        g.Render();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            g.Source.SetRowHeight(g.Items[500_000], 50 + i * 0.5f);
            _ = Top(g, 999_999);
        }

        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 100_000);
        Assert.Equal(149.5f, Height(g, 500_000));
    }
}
