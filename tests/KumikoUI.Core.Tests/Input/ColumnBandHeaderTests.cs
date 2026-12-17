using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// The stacked column headers (#346) on screen: what is drawn, what a point hits, and resizing, fitting and dragging
/// bands and the columns in them.
/// </summary>
/// <remarks>
/// Name has no band; Age and City are in Q1, Dept and Score in Q2, both in Sales. The band rows are 32 px each, so the
/// column headers are at y 64 to 104 and row 0 starts at 104. Columns: Name 0, Age 120, City 200, Dept 300, Score 400.
/// </remarks>
public class ColumnBandHeaderTests
{
    private const float SalesY = 16f, QuarterY = 48f, HeaderY = 84f;

    private static InputGrid NewGrid(float width = 600f, Action<InputGrid>? configure = null) =>
        new(30, viewportWidth: width, configure: g =>
        {
            g.Age.BandKey = g.City.BandKey = "q1";
            g.Dept.BandKey = g.Score.BandKey = "q2";
            g.Source.SetColumnBands(
            [
                new KumikoColumnBand { Key = "sales", Header = "Sales" },
                new KumikoColumnBand { Key = "q1", Header = "Q1", ParentKey = "sales" },
                new KumikoColumnBand { Key = "q2", Header = "Q2", ParentKey = "sales" },
            ]);
            // What both hosts do
            g.Input.ColumnReordered += (_, e) => g.Source.ApplyColumnReorder(e);
            configure?.Invoke(g);
        });

    private static bool Same(KumikoRect a, KumikoRect b) => (a.X, a.Y, a.Width, a.Height) == (b.X, b.Y, b.Width, b.Height);

    private static string Order(InputGrid grid) => string.Join(",", grid.Source.Columns.Select(c => c.Header));

    private static void Drag(InputGrid grid, float fromX, float y, float toX)
    {
        grid.Press(fromX, y);
        grid.Move(fromX + (toX > fromX ? 8 : -8), y);
        grid.Move(toX, y);
        grid.Release(toX, y);
        grid.Render();
    }

    /// <summary>A frame with the dragged header's ghost, as the engine renders it.</summary>
    private static RecordingDrawingContext RenderDrag(InputGrid grid)
    {
        var ctx = new RecordingDrawingContext();
        grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style,
            grid.Input.DragColumnIndex, grid.Input.DragColumnScreenX);
        return ctx;
    }

    // ── Geometry and drawing ─────────────────────────────────────

    [Fact]
    public void EverythingBelowTheHeader_MovesDownByTheBandRows()
    {
        var grid = NewGrid(configure: g => g.Style.ShowFilterRow = true);

        var bands = KumikoGridGeometry.Compute(grid.Style, grid.Source);
        Assert.Equal((64f, 104f, 140f, 140f), (bands.ColumnHeaderTop, bands.ColumnHeaderBottom, bands.HeaderBottom, bands.DataAreaTop));
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(60, 120).Region);
        Assert.Equal((HitRegion.Cell, 0), (grid.Hit(60, 141).Region, grid.Hit(60, 141).RowIndex));
        Assert.InRange(grid.RenderRecorded().SingleText("N00").Rect.Y, 140, 176);
    }

    [Fact]
    public void ScrollingToTheLastRow_LeavesItAboveTheBottom()
    {
        var grid = NewGrid();
        grid.Key(KumikoKey.End, InputModifiers.Control);
        grid.Select(0, 0);
        grid.Key(KumikoKey.End, InputModifiers.Control);
        grid.Render();

        var last = grid.RenderRecorded().SingleText("N29").Rect;
        Assert.InRange(last.Y, 104, grid.Scroll.ViewportHeight - grid.Style.RowHeight + 1);
    }

    [Fact]
    public void BandCells_AreDrawnOverTheirColumns_AndUnbandedHeadersReachUp()
    {
        var drawn = NewGrid().RenderRecorded();

        Assert.Equal(new KumikoRect(128, 0, 364, 32), drawn.SingleText("Sales").Rect);
        Assert.Equal(new KumikoRect(128, 32, 164, 32), drawn.SingleText("Q1").Rect);
        Assert.Equal(new KumikoRect(308, 32, 184, 32), drawn.SingleText("Q2").Rect);

        var name = drawn.SingleText("Name").Rect;
        Assert.Equal((0f, 104f), (name.Y, name.Height));
        var age = drawn.SingleText("Age").Rect;
        Assert.Equal((64f, 40f), (age.Y, age.Height));
    }

    [Fact]
    public void ABandsStyle_OverridesTheGrids()
    {
        var red = new KumikoColor(200, 0, 0);
        var blue = new KumikoColor(0, 0, 200);
        var grid = NewGrid();
        grid.Source.ColumnBands[1].HeaderCellStyle = new KumikoCellStyle { BackgroundColor = red, TextColor = blue };

        var drawn = grid.RenderRecorded();
        Assert.Contains(drawn.Fills, f => f.Color == red && Same(f.Rect, new KumikoRect(120, 32, 180, 32)));
        Assert.Equal(blue, drawn.SingleText("Q1").Color);
        Assert.Equal(grid.Style.BandHeaderTextColor, drawn.SingleText("Q2").Color);
    }

    [Fact]
    public void SortAndFilterGlyphs_StayInTheColumnHeaderRow()
    {
        var grid = NewGrid();
        grid.Source.SetSort(grid.Name, KumikoSortDirection.Ascending);
        grid.Render();

        var icon = InteractionGeometry.FilterIconRect(0, grid.Name, grid.Style);
        Assert.Equal(HitRegion.HeaderFilterIcon, grid.Hit(icon.X + 5, HeaderY).Region);
        Assert.Equal(HitRegion.HeaderCell, grid.Hit(icon.X + 5, QuarterY).Region);
        // Nothing but text, backgrounds and lines is drawn over the band rows
        Assert.DoesNotContain(grid.RenderRecorded().Ops.Where(o => o.Kind is DrawOpKind.FillPolygon or DrawOpKind.Polyline),
            o => o.Rect.Y < 64);
    }

    [Fact]
    public void AScrolledBand_KeepsItsLabelInTheVisiblePart_OfItsPane()
    {
        var grid = NewGrid(width: 300f, configure: g => g.Name.IsFrozen = true);
        grid.Scroll.OffsetX = 100; // Age is gone and City is cut at the frozen pane, x 120
        var drawn = grid.RenderRecorded();

        Assert.Equal(128, drawn.SingleText("Sales").Rect.X);
        Assert.Equal(292, drawn.SingleText("Sales").Rect.Right);
        Assert.Equal((128f, 192f), (drawn.SingleText("Q1").Rect.X, drawn.SingleText("Q1").Rect.Right));
        Assert.All(drawn.TextsEqual("Q2"), t => Assert.True(t.Visible!.Value.Right <= 300));
    }

    [Fact]
    public void ABandAcrossPanes_IsDrawnAndHitInEachOfThem()
    {
        var grid = NewGrid(width: 450f, configure: g =>
        {
            g.Age.IsFrozen = true;
            g.Score.IsFrozenRight = true;
        });

        // On screen: Age | Name City Dept | Score
        var drawn = grid.RenderRecorded();
        Assert.Equal(3, drawn.TextsEqual("Sales").Count());
        Assert.Equal(2, drawn.TextsEqual("Q1").Count());
        Assert.Equal(2, drawn.TextsEqual("Q2").Count());
        Assert.Equal(("sales", 1), (grid.Hit(40, SalesY).Band!.Key, grid.Hit(40, SalesY).ColumnIndex));
        Assert.Same(grid.Name, grid.Hit(100, SalesY).Column);
        Assert.Equal(("q2", 4), (grid.Hit(400, QuarterY).Band!.Key, grid.Hit(400, QuarterY).ColumnIndex));
    }

    [Fact]
    public void AHiddenColumn_LeavesItsBand_AndAnEmptyBandIsNotDrawn()
    {
        var grid = NewGrid();
        grid.Age.IsVisible = false;
        grid.Render();
        Assert.Equal(new KumikoRect(128, 32, 84, 32), grid.RenderRecorded().SingleText("Q1").Rect);

        grid.City.IsVisible = false;
        grid.Render();
        Assert.Empty(grid.RenderRecorded().TextsEqual("Q1"));
        Assert.Equal(64, KumikoGridGeometry.Compute(grid.Style, grid.Source).ColumnHeaderTop);
    }

    [Fact]
    public void TheDragHandlesHeader_CoversTheBandRows()
    {
        var grid = NewGrid(configure: g => g.Style.ShowRowDragHandle = true);
        float handle = grid.Style.RowDragHandleWidth;

        Assert.Contains(grid.RenderRecorded().Fills,
            f => f.Color == grid.Style.RowDragHandleHeaderBackgroundColor && Same(f.Rect, new KumikoRect(0, 0, handle, 104)));
        Assert.Equal(HitRegion.EmptyArea, grid.Hit(handle / 2, QuarterY).Region);
        Assert.Equal("q1", grid.Hit(handle + 130, QuarterY).Band!.Key);
    }

    // ── Hit testing ──────────────────────────────────────────────

    [Fact]
    public void EveryHeaderRow_IsHitAsItIsDrawn()
    {
        var grid = NewGrid();

        var sales = grid.Hit(350, SalesY);
        Assert.Equal((HitRegion.BandHeader, "sales", 0, 1), (sales.Region, sales.Band!.Key, sales.HeaderLevel, sales.ColumnIndex));
        Assert.Null(sales.Column);
        var q2 = grid.Hit(350, QuarterY);
        Assert.Equal((HitRegion.BandHeader, "q2", 1, 3), (q2.Region, q2.Band!.Key, q2.HeaderLevel, q2.ColumnIndex));
        var dept = grid.Hit(350, HeaderY);
        Assert.Equal((HitRegion.HeaderCell, 2), (dept.Region, dept.HeaderLevel));
        Assert.Null(dept.Band);
        Assert.Same(grid.Dept, dept.Column);

        foreach (float y in new[] { SalesY, QuarterY, HeaderY })
        {
            var name = grid.Hit(60, y);
            Assert.Equal((HitRegion.HeaderCell, 2), (name.Region, name.HeaderLevel));
            Assert.Same(grid.Name, name.Column);
        }
        Assert.Equal(HitRegion.EmptyArea, grid.Hit(550, QuarterY).Region);
        Assert.Equal(-1, grid.Hit(60, 120).HeaderLevel);
    }

    [Fact]
    public void TheGroupPanel_StaysAboveTheBands()
    {
        var grid = NewGrid(configure: g => g.Source.AddGroupDescription(new GroupDescription("City")));
        float panel = grid.Style.GroupPanelHeight;

        Assert.Equal(HitRegion.EmptyArea, grid.Hit(550, panel / 2).Region);
        Assert.Equal("sales", grid.Hit(350, panel + SalesY).Band!.Key);
        Assert.Equal(panel, grid.RenderRecorded().SingleText("Sales").Rect.Y);
    }

    [Theory]
    [InlineData(298, QuarterY, HitRegion.BandResizeGrip, "q1")]
    [InlineData(302, QuarterY, HitRegion.BandResizeGrip, "q1")]
    [InlineData(298, SalesY, HitRegion.BandHeader, "sales")] // the edge of Q1 is not one of Sales
    [InlineData(498, SalesY, HitRegion.BandResizeGrip, "sales")]
    [InlineData(502, QuarterY, HitRegion.BandResizeGrip, "q2")]
    [InlineData(118, SalesY, HitRegion.HeaderResizeGrip, null)] // Name's header reaches up here
    [InlineData(122, QuarterY, HitRegion.HeaderResizeGrip, null)]
    public void TheEdgeOfACell_IsItsGrip(float x, float y, HitRegion region, string? band)
    {
        var grid = NewGrid();

        Assert.Equal((region, band), (grid.Hit(x, y).Region, grid.Hit(x, y).Band?.Key));
        grid.Hover(x, y);
        Assert.Equal(region == HitRegion.BandHeader ? KumikoCursor.Default : KumikoCursor.ResizeHorizontal, grid.Input.Cursor);
    }

    [Fact]
    public void ABandThatCannotResize_HasNoGrip()
    {
        var grid = NewGrid();
        grid.Source.ColumnBands[1].AllowResize = false;
        Assert.Equal(HitRegion.BandHeader, grid.Hit(298, QuarterY).Region);

        grid.Dept.AllowResize = grid.Score.AllowResize = false;
        Assert.Equal(HitRegion.BandHeader, grid.Hit(498, QuarterY).Region);
        Assert.Equal(HitRegion.BandResizeGrip, grid.Hit(498, SalesY).Region); // through Q1's columns
    }

    [Fact]
    public void ATapOnABand_NeitherSortsNorSelects()
    {
        var grid = NewGrid();
        grid.Tap(250, QuarterY);

        Assert.All(grid.Source.Columns, c => Assert.Equal(KumikoSortDirection.None, c.SortDirection));
        Assert.False(grid.Selection.CurrentCell.IsValid);
        grid.Tap(60, QuarterY); // Name's own header
        Assert.Equal(KumikoSortDirection.Ascending, grid.Name.SortDirection);
    }

    // ── Width ────────────────────────────────────────────────────

    [Fact]
    public void ALongBandText_WidensItsColumnsWithoutAnExplicitWidth()
    {
        var first = new KumikoColumn { Header = "Aa", PropertyName = "Name", AllowFiltering = false, AllowSorting = false };
        var second = new KumikoColumn { Header = "Bb", PropertyName = "City", AllowFiltering = false, AllowSorting = false };
        var fixedWidth = new KumikoColumn { Header = "Cc", PropertyName = "Dept", Width = 50 };
        var grid = NewGrid(configure: g =>
        {
            first.BandKey = second.BandKey = fixedWidth.BandKey = "long";
            g.Source.SetColumns([first, second, fixedWidth]);
            g.Source.SetColumnBands([new KumikoColumnBand { Key = "long", Header = new string('x', 60) }]);
        });

        // 60 characters of 8 px, the padding on both sides and the 4 px margin
        float needed = 480 + grid.Style.HeaderPadding * 2 + 4;
        Assert.Equal(50, fixedWidth.Width);
        Assert.Equal(needed, first.Width + second.Width + 50, 2);
        Assert.Equal(first.Width, second.Width, 2);

        grid.Render(); // the same again, not a little wider every frame
        Assert.Equal(needed, first.Width + second.Width + 50, 2);
    }

    [Fact]
    public void DraggingABandsEdge_ResizesItsColumnsInProportion()
    {
        var grid = NewGrid();
        var resized = new List<string>();
        grid.Input.ColumnResized += (_, e) => resized.Add($"{e.ColumnIndex}{e.Column.Header}");

        grid.Press(298, QuarterY);
        grid.Move(343, QuarterY); // 45 px over 80 + 100
        Assert.Equal((100f, 125f), (grid.Age.Width, grid.City.Width));
        grid.Release(343, QuarterY);

        Assert.Equal(["1Age", "2City"], resized);
        Assert.Equal((120f, 100f, 100f), (grid.Name.Width, grid.Dept.Width, grid.Score.Width));
    }

    [Fact]
    public void WhatAColumnCannotTake_GoesToTheOthers()
    {
        var grid = NewGrid();
        grid.Age.MaxWidth = 90;
        grid.Press(298, QuarterY);
        grid.Move(388, QuarterY);
        Assert.Equal((90f, 180f), (grid.Age.Width, grid.City.Width));

        grid.Age.MinWidth = 70;
        grid.City.MinWidth = 60;
        grid.Move(-500, QuarterY); // narrower than both can be
        Assert.Equal((70f, 60f), (grid.Age.Width, grid.City.Width));

        grid.Move(298, QuarterY); // back where it started
        Assert.Equal((80f, 100f), (grid.Age.Width, grid.City.Width));
    }

    [Fact]
    public void AColumnThatCannotResize_KeepsItsWidth()
    {
        var grid = NewGrid();
        grid.Age.AllowResize = false;
        var resized = new List<KumikoColumn>();
        grid.Input.ColumnResized += (_, e) => resized.Add(e.Column);

        grid.Press(298, QuarterY);
        grid.Move(328, QuarterY);
        grid.Release(328, QuarterY);

        Assert.Equal((80f, 130f), (grid.Age.Width, grid.City.Width));
        Assert.Same(grid.City, Assert.Single(resized));
    }

    [Fact]
    public void ADoubleClickOnABandsEdge_AsksToFitTheBand()
    {
        var grid = NewGrid();
        AutoFitColumnEventArgs? asked = null;
        grid.Input.AutoFitColumnRequested += (_, e) => asked = e;

        grid.Tap(298, QuarterY, clicks: 2);

        Assert.Equal(("q1", 1), (asked!.Band!.Key, asked.ColumnIndex));
        Assert.Same(grid.Age, asked.Column);

        asked.Band.Header = new string('x', 40);
        grid.Renderer.AutoFitBand(asked.Band, asked.ColumnIndex, grid.Source, new RecordingDrawingContext(), grid.Style);
        Assert.Equal(320 + grid.Style.HeaderPadding * 2 + 4, grid.Age.Width + grid.City.Width, 2);
        Assert.Equal(100, grid.Dept.Width);
    }

    // ── Reordering ───────────────────────────────────────────────

    [Theory]
    [InlineData(150, 290, "Name,City,Age,Dept,Score")]
    [InlineData(150, 490, "Name,City,Age,Dept,Score")] // the end of its band, however far right
    [InlineData(250, 10, "Name,City,Age,Dept,Score")]
    [InlineData(250, 260, "Name,Age,City,Dept,Score")]
    [InlineData(450, 310, "Name,Age,City,Score,Dept")]
    public void AColumn_MovesWithinItsBand(float fromX, float toX, string expected)
    {
        var grid = NewGrid();
        Drag(grid, fromX, HeaderY, toX);
        Assert.Equal(expected, Order(grid));
    }

    [Fact]
    public void AnUnbandedColumn_MovesPastWholeBands()
    {
        var grid = NewGrid();
        Drag(grid, 60, HeaderY, 250); // over the left half of Sales (120 to 500)
        Assert.Equal("Name,Age,City,Dept,Score", Order(grid));
        Drag(grid, 60, QuarterY, 350);
        Assert.Equal("Age,City,Dept,Score,Name", Order(grid));
    }

    [Fact]
    public void ABand_MovesWithItsColumns_InOneEvent()
    {
        var grid = NewGrid();
        var moves = new List<KumikoColumnReorderedEventArgs>();
        grid.Input.ColumnReordered += (_, e) => moves.Add(e);

        Drag(grid, 250, QuarterY, 480);

        Assert.Equal("Name,Dept,Score,Age,City", Order(grid));
        var move = Assert.Single(moves);
        Assert.Equal(("q1", 2, 1, 3), (move.Band!.Key, move.ColumnCount, move.OldIndex, move.NewIndex));
        Assert.Same(grid.Age, move.Column);

        // MoveColumns does the same from the event's numbers
        var other = new KumikoSource();
        other.SetColumns(new[] { "Name", "Age", "City", "Dept", "Score" }.Select(h => new KumikoColumn { Header = h }));
        other.MoveColumns(move.OldIndex, move.ColumnCount, move.NewIndex);
        Assert.Equal(Order(grid), string.Join(",", other.Columns.Select(c => c.Header)));
    }

    [Fact]
    public void ABand_StaysInItsParent()
    {
        var grid = NewGrid();
        Drag(grid, 450, QuarterY, 5);
        Assert.Equal("Name,Dept,Score,Age,City", Order(grid));
        Drag(grid, 400, SalesY, 5);
        Assert.Equal("Dept,Score,Age,City,Name", Order(grid));
    }

    [Fact]
    public void ABandDroppedOnItself_OrNotAllowedToMove_Stays()
    {
        var grid = NewGrid();
        int moves = 0;
        grid.Input.ColumnReordered += (_, _) => moves++;

        Drag(grid, 250, QuarterY, 280);
        grid.Source.ColumnBands[1].AllowReorder = false;
        Drag(grid, 250, QuarterY, 480);

        Assert.Equal(0, moves);
        Assert.Equal("Name,Age,City,Dept,Score", Order(grid));
    }

    [Fact]
    public void ABandsHiddenColumns_MoveWithIt()
    {
        var grid = NewGrid();
        grid.City.IsVisible = false;
        grid.Score.IsVisible = false;
        grid.Render(); // Name 0, Age 120, Dept 200 to 300

        Drag(grid, 150, QuarterY, 290);

        Assert.Equal("Name,Dept,Score,Age,City", Order(grid));
    }

    [Fact]
    public void ABandsMove_LeavesTheOtherPanesInOrder()
    {
        // Between Q1's two columns in the source, but in the frozen pane on screen
        var grid = NewGrid(configure: g =>
        {
            g.Name.IsFrozen = true;
            g.Source.SetColumns([g.Age, g.Name, g.City, g.Dept, g.Score]);
        });

        Drag(grid, 250, QuarterY, 480);

        Assert.Equal("Name,Dept,Score,Age,City", string.Join(",", grid.Source.DisplayColumns.Select(c => c.Header)));
        Assert.Equal("Name,Dept,Score,Age,City", Order(grid));
    }

    [Fact]
    public void ABandInTheFrozenPane_StaysThere()
    {
        var grid = NewGrid(configure: g => g.Age.IsFrozen = g.City.IsFrozen = g.Name.IsFrozen = true);
        // On screen: Name Age City | Dept Score, so Sales is in both panes
        Drag(grid, 200, SalesY, 5);
        Assert.Equal("Age,City,Name,Dept,Score", string.Join(",", grid.Source.DisplayColumns.Select(c => c.Header)));
        Drag(grid, 90, SalesY, 450);
        Assert.Equal("Name,Age,City,Dept,Score", string.Join(",", grid.Source.DisplayColumns.Select(c => c.Header)));
    }

    [Fact]
    public void ADraggedBandsGhost_ShowsItsHeadersFromItsOwnRowDown()
    {
        var grid = NewGrid();
        grid.Press(250, QuarterY);
        grid.Move(270, QuarterY);

        var drawn = RenderDrag(grid);
        Assert.Contains(drawn.Ops, o => o.Kind == DrawOpKind.DrawRect && Same(o.Rect, new KumikoRect(140, 32, 180, 72)));
        Assert.Equal(2, drawn.TextsEqual("Q1").Count());
        Assert.Equal(2, drawn.TextsEqual("City").Count());
        Assert.Single(drawn.TextsEqual("Sales"));

        grid.Pointer(InputAction.Cancelled, 270, QuarterY);
        Assert.Equal("Name,Age,City,Dept,Score", Order(grid));
    }

    [Fact]
    public void AColumnsGhost_StartsBelowItsBands()
    {
        var grid = NewGrid();
        grid.Press(150, HeaderY);
        grid.Move(170, HeaderY);
        Assert.Contains(RenderDrag(grid).Ops, o => o.Kind == DrawOpKind.DrawRect && Same(o.Rect, new KumikoRect(140, 64, 80, 40)));
    }

    [Fact]
    public void AHeldBand_IsDraggedByTouch()
    {
        var grid = NewGrid();
        grid.Pointer(InputAction.Pressed, 250, QuarterY, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.LongPress, 250, QuarterY, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Moved, 480, QuarterY, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Released, 480, QuarterY, deviceType: KumikoPointerDeviceType.Touch);
        Assert.Equal("Name,Dept,Score,Age,City", Order(grid));
    }

    [Fact]
    public void ABandSplitByCode_ShowsItsTextOnEveryPart()
    {
        var grid = NewGrid();
        grid.Source.ReorderColumn(0, 2); // Age City... becomes Age, City, Name after the move of Name
        grid.Source.ReorderColumn(2, 1);
        grid.Render();

        Assert.Equal("Age,Name,City,Dept,Score", Order(grid));
        Assert.Equal(2, grid.RenderRecorded().TextsEqual("Q1").Count());
    }
}
