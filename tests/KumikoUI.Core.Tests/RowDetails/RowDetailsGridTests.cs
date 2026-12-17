using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.RowDetails;

/// <summary>
/// Details panels on screen (#341): where they are drawn and measured, what the pointer and the keyboard do, and how
/// scrolling, grouping, pinned rows, drag and swipe treat them.
/// </summary>
/// <remarks>
/// <see cref="InputGrid"/> geometry: header 40 px, rows 36 px, 300 x 256 viewport. Panels are 60 px tall, so with row 1 open
/// its cells are at 76 to 112, its panel at 112 to 172, and row 2 starts at 172.
/// </remarks>
public class RowDetailsGridTests
{
    /// <summary>Draws "panel N01" at the top of the panel, with a button over its left 50 pixels.</summary>
    internal sealed class ButtonPanel : IKumikoInteractiveRowDetailsRenderer
    {
        private readonly KumikoPaint _paint = new();
        public Func<object, float> HeightOf { get; set; } = _ => 60;
        public int Measured { get; private set; }
        public List<KumikoRowDetailsContext> Drawn { get; } = new();
        public List<(object Item, float X, float Y)> Taps { get; } = new();
        public Action? Tapped { get; set; }

        public float Measure(IDrawingContext ctx, in KumikoRowDetailsContext context)
        {
            Measured++;
            return HeightOf(context.DataItem);
        }

        public void Render(IDrawingContext ctx, in KumikoRowDetailsContext context)
        {
            Drawn.Add(context);
            ctx.DrawTextInRect($"panel {((InputGrid.Item)context.DataItem).Name}",
                new KumikoRect(context.Bounds.X + 60, context.Bounds.Y, 100, 14), _paint);
        }

        public bool OnTap(in KumikoRowDetailsContext context, float x, float y)
        {
            Taps.Add((context.DataItem, x - context.Bounds.X, y - context.Bounds.Y));
            Tapped?.Invoke();
            return true;
        }

        public bool HasControlAt(in KumikoRowDetailsContext context, float x, float y) => x < context.Bounds.X + 50;
        public string? GetAccessibleText(in KumikoRowDetailsContext context) => "read me";
        public event EventHandler? RedrawRequested;
        public void RequestRedraw() => RedrawRequested?.Invoke(this, EventArgs.Empty);
    }

    private static InputGrid Grid(int rows = 30, Action<InputGrid>? more = null, params int[] open) =>
        new(rows, configure: g =>
        {
            g.Source.RowDetails.Renderer = new ButtonPanel();
            g.Source.RowDetails.Height = 60;
            g.Source.RowDetails.ScrollIntoViewOnExpand = false;
            more?.Invoke(g);
            foreach (int i in open) g.Source.RowDetails.SetExpanded(g.Items[i], true);
        });

    private static ButtonPanel Panel(InputGrid g) => (ButtonPanel)g.Source.RowDetails.Renderer!;

    private static void Open(InputGrid g, int item, bool open = true) => g.Source.RowDetails.SetExpanded(g.Items[item], open);

    private static float RowTop(InputGrid g, int row) => KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, row);

    /// <summary>A grid whose first column holds the chevrons (44 px).</summary>
    private static InputGrid ToggleGrid(Action<InputGrid>? more = null, params int[] open) => Grid(30, g =>
    {
        g.Source.SetColumns(new[] { new KumikoRowDetailsColumn(), g.Name, g.Age, g.City, g.Dept, g.Score });
        more?.Invoke(g);
    }, open);

    // ── Layout and drawing ──

    [Fact]
    public void AGridWithoutOpenRows_DrawsWhatItDrewWithoutTheFeature()
    {
        static string[] Ops(InputGrid g) => g.RenderRecorded().Ops.Select(o => o.ToString()).ToArray();
        var plain = new InputGrid();

        Assert.Equal(Ops(plain), Ops(Grid()));
        var closedAgain = Grid(open: 1);
        Open(closedAgain, 1, false);
        Assert.Equal(Ops(plain), Ops(closedAgain));
        var off = Grid(open: 1);
        off.Source.RowDetails.Renderer = null;
        Assert.Equal(Ops(plain), Ops(off));
    }

    [Fact]
    public void APanel_IsBelowTheCellsOfItsRow_AndPushesTheNextRowsDown()
    {
        var g = Grid(open: 1);
        var ctx = g.RenderRecorded();

        Assert.Equal(new[] { 40f, 76f, 172f, 208f }, Enumerable.Range(0, 4).Select(r => RowTop(g, r)));
        Assert.Equal(76 + 18, Middle(ctx.SingleText("N01"))); // centered in the cells, not the whole row
        Assert.Equal(172 + 18, Middle(ctx.SingleText("N02")));
        var panel = Assert.Single(Panel(g).Drawn.Skip(Panel(g).Drawn.Count - 1));
        Assert.Equal(new KumikoRect(0, 112, 300, 60), panel.Bounds);
        Assert.Equal((1, (object)g.Items[1]), (panel.RowIndex, panel.DataItem));
        Assert.Equal(112, ctx.SingleText("panel N01").Rect.Y);
        Assert.Contains(ctx.Fills, o => o.Rect.Equals(new KumikoRect(0, 112, 3, 60))); // the bar at its left edge

        static float Middle(DrawOp op) => op.Rect.Y + op.Rect.Height / 2;
    }

    [Fact]
    public void APanel_DoesNotScrollSideways()
    {
        var g = Grid(open: 1);
        g.Scroll.OffsetX = 150;

        var ctx = g.RenderRecorded();

        Assert.Equal(60, ctx.SingleText("panel N01").Rect.X);
    }

    [Fact]
    public void TheScrollExtent_IncludesThePanels()
    {
        var g = Grid();
        float before = g.Scroll.MaxOffsetY;

        Open(g, 1);
        Open(g, 20);
        g.Render();

        Assert.Equal(before + 120, g.Scroll.MaxOffsetY);
    }

    [Fact]
    public void AutoHeight_MeasuresEachOpenPanelOnce_WithinTheLimits()
    {
        var g = Grid(more: x =>
        {
            x.Source.RowDetails.HeightMode = KumikoRowDetailsHeightMode.Auto;
            x.Source.RowDetails.MinHeight = 30;
            x.Source.RowDetails.MaxHeight = 90;
            Panel(x).HeightOf = o => ((InputGrid.Item)o).Name switch { "N00" => 10, "N01" => 500, _ => 50 };
        }, open: new[] { 0, 1, 2 });
        for (int i = 0; i < 5; i++) g.Render();

        Assert.Equal(new[] { 40f, 106f, 232f }, Enumerable.Range(0, 3).Select(r => RowTop(g, r)));
        Assert.Equal(3, Panel(g).Measured);

        g.Source.RowDetails.MaxHeight = null;
        Panel(g).HeightOf = _ => 40;
        g.Source.RowDetails.InvalidateHeights();
        g.Render();
        Assert.Equal(40 + 76, RowTop(g, 1));
        Panel(g).HeightOf = _ => 44;
        g.Source.RowDetails.InvalidateHeight(g.Items[0]);
        g.Render();
        Assert.Equal((40 + 80f, 40 + 80 + 76f), (RowTop(g, 1), RowTop(g, 2)));
    }

    [Fact]
    public void AutoHeight_MeasuresAgain_WhenTheWidthChanges()
    {
        var g = Grid(more: x => x.Source.RowDetails.HeightMode = KumikoRowDetailsHeightMode.Auto, open: 0);
        g.Render();
        int measured = Panel(g).Measured;

        g.Scroll.ViewportWidth = 280;
        g.Render();

        Assert.Equal(measured + 1, Panel(g).Measured);
    }

    [Fact]
    public void WithAutoRowHeights_TheCellsKeepTheirMeasuredHeight()
    {
        var g = Grid(more: x =>
        {
            x.Style.RowHeightMode = KumikoRowHeightMode.Auto;
            x.Name.TextWrap = KumikoTextWrap.Word;
            x.Items[1].Name = string.Join(' ', Enumerable.Repeat("word", 12));
        });
        float cells = RowTop(g, 2) - RowTop(g, 1);
        Assert.True(cells > 50);

        Open(g, 1);
        g.Render();

        Assert.Equal(cells + 60, RowTop(g, 2) - RowTop(g, 1));
        Assert.Equal(cells, g.Source.RowLayout.GetCellHeight(1, g.Style));
        Open(g, 1, false);
        g.Render();
        Assert.Equal(cells, RowTop(g, 2) - RowTop(g, 1));
    }

    // ── Anchoring and scrolling ──

    [Fact]
    public void OpeningAndClosingAboveTheViewport_KeepsTheRowsOnScreenStill()
    {
        var g = Grid();
        g.Scroll.OffsetY = 10 * 36 + 10;
        g.Render();
        float before = RowTop(g, 12);

        Open(g, 3);
        g.Render();
        Assert.Equal(before, RowTop(g, 12));
        Assert.Equal(370 + 60, g.Scroll.OffsetY);
        Open(g, 3, false);
        g.Render();
        Assert.Equal((before, 370f), (RowTop(g, 12), g.Scroll.OffsetY));
    }

    [Fact]
    public void OpeningBelowTheFirstVisibleRow_LeavesTheOffset()
    {
        var g = Grid();
        g.Scroll.OffsetY = 370;
        g.Render();

        Open(g, 12);
        g.Render();

        Assert.Equal(370, g.Scroll.OffsetY);
    }

    [Fact]
    public void ClosingThePanelThatFillsTheTop_ShowsItsRow()
    {
        var g = Grid(open: 10);
        g.Scroll.OffsetY = 10 * 36 + 80; // only the panel of row 10 is left at the top
        g.Render();

        Open(g, 10, false);
        g.Render();

        Assert.Equal(360, g.Scroll.OffsetY);
    }

    [Fact]
    public void OpeningARowNearTheBottom_ScrollsItsPanelIntoView_Once()
    {
        var g = Grid(more: x => x.Source.RowDetails.ScrollIntoViewOnExpand = true);

        Open(g, 5); // its cells end at the bottom of the viewport
        g.Render();
        Assert.Equal(60, g.Scroll.OffsetY);
        Assert.Equal(256, RowTop(g, 6));

        g.Scroll.OffsetY = 0;
        g.Render();
        Assert.Equal(0, g.Scroll.OffsetY);
    }

    [Fact]
    public void APanelTallerThanTheViewport_ScrollsItsRowToTheTop()
    {
        var g = Grid(more: x =>
        {
            x.Source.RowDetails.ScrollIntoViewOnExpand = true;
            x.Source.RowDetails.Height = 900;
        });

        Open(g, 2);
        g.Render();

        Assert.Equal(40, RowTop(g, 2));
    }

    [Fact]
    public void OpeningARowThatIsNotOnScreen_DoesNotScrollToIt()
    {
        var g = Grid(more: x => x.Source.RowDetails.ScrollIntoViewOnExpand = true);

        Open(g, 25);
        g.Render();

        Assert.Equal(0, g.Scroll.OffsetY);
    }

    [Fact]
    public void ScrollToRow_CountsThePanelsAboveIt()
    {
        var g = Grid(open: new[] { 2, 4 });

        KumikoScroller.ScrollToRow(g.Scroll, g.Source, g.Style, 20, KumikoScrollPosition.Start);
        g.Render();

        Assert.Equal(40, RowTop(g, 20));
        Assert.Equal(20 * 36 + 120, g.Scroll.OffsetY);
    }

    [Fact]
    public void AMillionRows_StayExact_AndOpenFast()
    {
        var g = Grid(1_000_000, x => x.Source.BackgroundRebuildThreshold = int.MaxValue, 0, 500_000, 999_999);

        KumikoScroller.ScrollToRow(g.Scroll, g.Source, g.Style, 500_000, KumikoScrollPosition.Start);
        g.Render();
        Assert.Equal(96, RowTop(g, 500_001) - RowTop(g, 500_000));
        Assert.Equal(500_000, g.Hit(50, RowTop(g, 500_000) + 60).RowIndex);

        Open(g, 9); // the first one indexes the items
        _ = RowTop(g, 500_000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            Open(g, 10 + i);
            _ = RowTop(g, 500_000);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 200_000, $"{allocated} bytes: opening a row must not index the view again");
    }

    // ── Pointer ──

    [Fact]
    public void HitTesting_TellsThePanelFromTheCells()
    {
        var g = Grid(open: 1);

        Assert.Equal((HitRegion.Cell, 1), (g.Hit(50, 111).Region, g.Hit(50, 111).RowIndex));
        var hit = g.Hit(50, 113);
        Assert.Equal((HitRegion.RowDetails, 1, -1), (hit.Region, hit.RowIndex, hit.ColumnIndex));
        Assert.Equal(new KumikoRect(0, 112, 300, 60), hit.DetailsBounds);
        Assert.Equal((HitRegion.Cell, 2), (g.Hit(50, 173).Region, g.Hit(50, 173).RowIndex));
        Assert.Equal(default, g.Hit(50, 173).DetailsBounds);
    }

    [Fact]
    public void ATapOnAChevron_TogglesWithoutSelecting()
    {
        var g = ToggleGrid();
        var toggled = new List<bool>();
        g.Input.RowDetailsToggled += (_, e) => toggled.Add(e.IsExpanded);
        Assert.Equal(HitRegion.RowDetailsToggle, g.Hit(20, g.RowY(1)).Region);

        g.Tap(20, g.RowY(1));
        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));
        g.Render();
        g.Tap(20, g.RowY(1));

        Assert.False(g.Source.RowDetails.IsExpanded(g.Items[1]));
        Assert.Equal(new[] { true, false }, toggled);
        Assert.Empty(g.Selection.SelectedRows);
    }

    [Fact]
    public void APressThatEndsElsewhere_DoesNotToggle()
    {
        var g = ToggleGrid();

        g.Press(20, g.RowY(1));
        g.Release(20, g.RowY(2));

        Assert.Equal(0, g.Source.RowDetails.ExpandedCount);
    }

    [Fact]
    public void TheChevron_IsDrawnOnlyForRowsWithDetails_AndFollowsTheState()
    {
        var g = ToggleGrid(x => x.Source.RowDetails.HasDetails = o => ((InputGrid.Item)o).Name is "N00" or "N02", 2);

        var glyphs = g.RenderRecorded().Polygons.Where(p => p.Rect.X < 44 && p.Rect.Y > 40).ToList();

        Assert.Equal(2, glyphs.Count);
        Assert.True(glyphs[0].Rect.Height > glyphs[0].Rect.Width); // points right
        Assert.True(glyphs[1].Rect.Width > glyphs[1].Rect.Height); // points down
        Assert.Equal(HitRegion.Cell, g.Hit(20, g.RowY(1)).Region);
    }

    [Fact]
    public void WithoutARenderer_TheColumnIsEmpty()
    {
        var g = ToggleGrid(x => x.Source.RowDetails.Renderer = null);

        Assert.DoesNotContain(g.RenderRecorded().Polygons, p => p.Rect.X < 44 && p.Rect.Y > 40);
        Assert.Equal(HitRegion.Cell, g.Hit(20, g.RowY(1)).Region);
    }

    [Fact]
    public void ATapOnThePanel_GoesToItsRenderer_AndSelectsNothing()
    {
        var g = Grid(open: 1);
        int tapped = 0;
        g.Input.RowTapped += (_, _) => tapped++;

        g.Tap(20, 130);

        Assert.Equal(((object)g.Items[1], 20f, 18f), Assert.Single(Panel(g).Taps));
        Assert.Empty(g.Selection.SelectedRows);
        Assert.Equal(0, tapped);
    }

    [Fact]
    public void APanelTap_MayRemoveItsRow()
    {
        var g = Grid(open: 1);
        Panel(g).Tapped = () => g.Source.RemoveItems(new object[] { g.Items[1] });

        g.Tap(20, 130);
        g.Render();

        Assert.Equal((29, 0), (g.Source.RowCount, g.Source.RowDetails.ExpandedCount));
    }

    [Fact]
    public void TheCursor_IsAHand_OverChevronsAndControls()
    {
        var g = ToggleGrid(null, 1);

        g.Hover(20, g.RowY(0));
        Assert.Equal(KumikoCursor.Hand, g.Cursors[^1]);
        g.Hover(150, 130);
        Assert.Equal(KumikoCursor.Default, g.Cursors[^1]);
        g.Hover(20, 130);
        Assert.Equal(KumikoCursor.Hand, g.Cursors[^1]);
    }

    [Fact]
    public void RowTapTrigger_TogglesARowThatIsSelectedAlready()
    {
        var g = Grid(more: x => x.Source.RowDetails.Triggers = KumikoRowDetailsTriggers.RowTap);

        g.Tap(50, g.RowY(1));
        Assert.Equal(0, g.Source.RowDetails.ExpandedCount); // the first tap selects
        g.Tap(50, g.RowY(1));
        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));
        g.Render();
        g.Tap(50, g.RowY(1), InputModifiers.Control);
        g.Tap(50, g.RowY(1), clicks: 2);

        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));
    }

    [Fact]
    public void RowTapTrigger_TogglesWithTheFirstTap_WhenNothingIsSelectable()
    {
        var g = Grid(more: x =>
        {
            x.Source.RowDetails.Triggers = KumikoRowDetailsTriggers.RowTap;
            x.Selection.Mode = KumikoSelectionMode.None;
        });

        g.Tap(50, g.RowY(1));

        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));
    }

    // ── Keyboard ──

    [Fact]
    public void AltDownAndAltUp_OpenAndCloseTheCurrentRow()
    {
        var g = Grid();
        g.Select(1, 0);

        Assert.True(g.Key(KumikoKey.Down, InputModifiers.Alt).Handled);
        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));
        Assert.True(g.Key(KumikoKey.Down, InputModifiers.Alt).Handled); // open already: stays, and does not move
        Assert.Equal(1, g.Selection.CurrentCell.Row);
        g.Key(KumikoKey.Up, InputModifiers.Alt);
        Assert.Equal(0, g.Source.RowDetails.ExpandedCount);

        g.Key(KumikoKey.Down, InputModifiers.Alt | InputModifiers.Control);
        Assert.Equal(30, g.Source.RowDetails.ExpandedCount);
        g.Key(KumikoKey.Up, InputModifiers.Alt | InputModifiers.Control);
        Assert.Equal(0, g.Source.RowDetails.ExpandedCount);
    }

    [Theory]
    [InlineData(KumikoKey.Enter)]
    [InlineData(KumikoKey.Space)]
    public void EnterAndSpace_ToggleOnTheChevronOnly(KumikoKey key)
    {
        var g = ToggleGrid();
        g.Select(1, 0);
        g.Key(key);
        Assert.True(g.Source.RowDetails.IsExpanded(g.Items[1]));

        g.Select(2, 1);
        g.Key(key);

        Assert.Equal(1, g.Source.RowDetails.ExpandedCount);
    }

    [Fact]
    public void Keys_DoNothingNew_WhileDetailsAreOff()
    {
        var plain = new InputGrid();
        var g = Grid(more: x => x.Source.RowDetails.Renderer = null);
        foreach (var grid in new[] { plain, g })
        {
            grid.Select(1, 0);
            grid.Key(KumikoKey.Down, InputModifiers.Alt);
        }

        Assert.Equal(plain.Selection.CurrentCell, g.Selection.CurrentCell);
        Assert.Equal(0, g.Source.RowDetails.ExpandedCount);
    }

    [Fact]
    public void DownArrow_SkipsThePanel()
    {
        var g = Grid(open: 1);
        g.Select(1, 0);

        g.Key(KumikoKey.Down);

        Assert.Equal(2, g.Selection.CurrentCell.Row);
    }

    // ── Editing ──

    [Fact]
    public void AnEditorAndTheCellBounds_CoverTheCellsOnly()
    {
        var g = Grid(open: 1);

        var bounds = KumikoInputController.GetCellScreenBounds(1, 0, g.Scroll, g.Style, g.Source.Columns, 0, 0, g.Source);

        Assert.Equal(new KumikoRect(0, 76, 120, 36), bounds);
    }

    // ── Frozen and pinned rows, groups ──

    [Fact]
    public void FrozenAndPinnedRows_ShowTheirPanelsInTheirBands()
    {
        var g = Grid(more: x =>
        {
            x.Source.SetPinnedItems(new object[] { x.Items[5] }, new object[] { x.Items[2] });
        }, open: new[] { 5, 2, 3 });
        g.Scroll.ViewportHeight = 400;
        g.Scroll.OffsetY = 30;
        Panel(g).Drawn.Clear();
        var ctx = g.RenderRecorded();

        Assert.Equal(76, ctx.SingleText("panel N05").Rect.Y);
        Assert.Equal(400 - 60, ctx.SingleText("panel N02").Rect.Y);
        var scrolling = ctx.SingleText("panel N03");
        Assert.True(scrolling.Clip!.Value.Y >= 136 && scrolling.Clip.Value.Bottom <= 304, scrolling.ToString());
        Assert.Equal((HitRegion.RowDetails, 0), (g.Hit(50, 100).Region, g.Hit(50, 100).RowIndex));
        Assert.Equal((HitRegion.RowDetails, 29), (g.Hit(50, 390).Region, g.Hit(50, 390).RowIndex));
    }

    [Fact]
    public void Grouping_IndexesPanelsByTheViewRow_AndStickyHeadersCoverThem()
    {
        var g = Grid(more: x => x.Source.AddGroupDescription(new GroupDescription("City")), open: 2);
        float panelTop = g.RenderRecorded().SingleText("panel N02").Rect.Y;
        // panel and header bands: 40 + 40, the header row, N00, then the cells of N02
        Assert.Equal(80 + 3 * 36, panelTop);
        Assert.Equal((HitRegion.RowDetails, 2), (g.Hit(50, panelTop + 5).Region, g.Hit(50, panelTop + 5).RowIndex));
        Assert.Equal(new KumikoRect(0, panelTop, 300, 60), g.Hit(50, panelTop + 5).DetailsBounds);

        g.Style.StickyGroupHeaders = true;
        g.Scroll.OffsetY = 3 * 36 - 20; // the panel starts under the sticky header
        var ctx = g.RenderRecorded();
        int panel = ctx.Ops.IndexOf(ctx.SingleText("panel N02"));
        int header = ctx.Ops.FindLastIndex(o => o.IsText && o.Text!.StartsWith("City: Oslo", StringComparison.Ordinal));
        Assert.True(header > panel);

        g.Source.CollapseAllGroups();
        Assert.DoesNotContain(g.RenderRecorded().Texts, o => o.Text == "panel N02");
        g.Source.ExpandAllGroups();
        g.Scroll.OffsetY = 0;
        Assert.Equal(panelTop, g.RenderRecorded().SingleText("panel N02").Rect.Y);
    }

    [Fact]
    public void AFilteredOutRow_ShowsItsPanelAgainWhenItReturns()
    {
        var g = Grid(open: 1);

        g.Source.SetColumnFilter(g.Name, new FilterDescription(g.Name) { SelectedValues = new HashSet<string> { "N00", "N02" } });
        Assert.DoesNotContain(g.RenderRecorded().Texts, o => o.Text == "panel N01");
        g.Source.SetColumnFilter(g.Name, null);

        Assert.Equal(112, g.RenderRecorded().SingleText("panel N01").Rect.Y);
    }

    // ── Drag and swipe ──

    [Fact]
    public void TheDragHandleColumn_StaysBesideThePanel()
    {
        var g = Grid(more: x =>
        {
            x.Style.AllowRowDragDrop = true;
            x.Style.ShowRowDragHandle = true;
        }, open: 1);
        g.Render();
        float handle = g.Style.RowDragHandleWidth;

        Assert.Equal(new KumikoRect(handle, 112, 300 - handle, 60), g.Hit(handle + 10, 130).DetailsBounds);
        Assert.Equal(HitRegion.RowDragHandle, g.Hit(handle / 2, 130).Region);
    }

    [Fact]
    public void DraggingARowPastAnOpenOne_DropsItBelowThePanel()
    {
        var g = Grid(more: x =>
        {
            x.Style.AllowRowDragDrop = true;
            x.Style.ShowRowDragHandle = true;
        }, open: 1);
        float x = g.Style.RowDragHandleWidth / 2;

        g.Press(x, g.RowY(0));
        g.Move(x, g.RowY(0) + 20);
        g.Move(x, 165); // the lower half of row 1 with its panel
        g.Render();
        g.Release(x, 165);

        Assert.Equal(new[] { "N01", "N00", "N02" }, Enumerable.Range(0, 3).Select(g.NameAt));
    }

    [Fact]
    public void ASwipedRow_UncoversItsItemsBesideTheCells_AndThePanelStays()
    {
        var g = Grid(more: x =>
        {
            x.Input.AllowSwiping = true;
            x.Input.TrailingSwipeItems.Add(new ActionButtonDefinition { Label = "Delete" });
        }, open: 1);
        g.Pointer(InputAction.Pressed, 250, 94, deviceType: KumikoPointerDeviceType.Touch);
        for (int x = 240; x >= 150; x -= 10)
            g.Pointer(InputAction.Moved, x, 94, timestampMs: 400 + 20 * (250 - x), deviceType: KumikoPointerDeviceType.Touch);

        var ctx = g.RenderRecorded();

        Assert.InRange(ctx.SingleText("Delete").Rect.Y, 76, 112);
        Assert.Equal(new KumikoPoint(60, 112), new KumikoPoint(ctx.SingleText("panel N01").Rect.X, ctx.SingleText("panel N01").Rect.Y));
    }

    // ── The built-in panel ──

    [Fact]
    public void TheFieldList_ShowsHiddenColumns_AndFitsThem()
    {
        var g = Grid(more: x =>
        {
            x.City.IsVisible = x.Score.IsVisible = false;
            x.Source.RowDetails.Renderer = new KumikoFieldListRowDetails { LabelWidth = 100 };
            x.Source.RowDetails.HeightMode = KumikoRowDetailsHeightMode.Auto;
        }, open: 1);
        var ctx = g.RenderRecorded();

        var city = ctx.SingleText("City");
        var rome = ctx.Texts.Single(o => o.Text == "Rome");
        Assert.Equal((12f, 112f + 12, 120f), (city.Rect.X, city.Rect.Y, rome.Rect.X));
        // two lines of 16 (the line height), the space between them and the padding
        Assert.Equal(112 + 24 + 2 * 16 + 4, RowTop(g, 2));
        var context = new KumikoRowDetailsContext(g.Items[1], 1, new KumikoRect(0, 0, 300, 60), false, g.Style, g.Source);
        Assert.Equal("City: Rome, Score: 10", g.Source.RowDetails.Renderer!.GetAccessibleText(in context));
    }

    [Fact]
    public void TheFieldList_FillsColumns_AndUsesFewerWhereTheyDoNotFit()
    {
        var g = Grid();
        var list = new KumikoFieldListRowDetails { Columns = new[] { g.Name, g.Age, g.City }, FieldColumns = 2 };
        var ctx = new RecordingDrawingContext();
        KumikoRowDetailsContext At(float width) =>
            new(g.Items[1], 1, new KumikoRect(0, 0, width, 100), false, g.Style, g.Source);

        Assert.Equal(24 + 2 * 16 + 4, list.Measure(ctx, At(600)));
        Assert.Equal(24 + 3 * 16 + 2 * 4, list.Measure(ctx, At(260)));
        Assert.Empty(ctx.Texts);
    }

    [Fact]
    public void AnnouncementsAndChevronNames_UseTheStrings()
    {
        var strings = new KumikoStrings();

        Assert.Equal("Details expanded. City: Rome", KumikoAnnouncements.RowDetailsChanged(strings, true, "City: Rome"));
        Assert.Equal("Details expanded", KumikoAnnouncements.RowDetailsChanged(strings, true));
        Assert.Equal("Details collapsed", KumikoAnnouncements.RowDetailsChanged(strings, false, "x"));
        Assert.Equal("Expand details", KumikoAnnouncements.RowDetailsToggle(strings, false));
        Assert.Equal("Collapse details", KumikoAnnouncements.RowDetailsToggle(strings, true));

        var source = Grid().Source;
        Assert.Equal("2 rows. Press Alt+Down to open the details of a row", KumikoAnnouncements.WithRowDetailsHint("2 rows", source));
        source.RowDetails.Triggers = KumikoRowDetailsTriggers.RowTap;
        Assert.Equal("2 rows", KumikoAnnouncements.WithRowDetailsHint("2 rows", source));
    }
}
