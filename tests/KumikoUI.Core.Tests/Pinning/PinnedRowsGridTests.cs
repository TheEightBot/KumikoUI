using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Pinning;

/// <summary>
/// Pinned and frozen bottom rows on screen (#356): where they are drawn, what they clip, and what the pointer, the
/// keyboard, scrolling and row drag do with them.
/// </summary>
/// <remarks>
/// <see cref="InputGrid"/> geometry: header 40 px, rows 36 px, 300 x 256 viewport (6 rows). <see cref="Pinned"/> pins N05
/// to the top (40 to 76) and N02 to the bottom (220 to 256), which leaves 76 to 220 (4 rows) to the scrolling rows.
/// </remarks>
public class PinnedRowsGridTests
{
    private static InputGrid Pinned(int rows = 30, float width = InputGrid.ViewportWidth, Action<InputGrid>? more = null) =>
        new(rows, viewportWidth: width, configure: g =>
        {
            if (rows > 5) g.Source.SetPinnedItems(new object[] { g.Items[5] }, new object[] { g.Items[2] });
            more?.Invoke(g);
        });

    private static DrawOp NameOp(RecordingDrawingContext ctx, string name) => ctx.SingleText(name);

    // ── Rendering ──

    [Fact]
    public void TheBands_AreDrawnAtTheEnds_WhateverTheScrollOffset()
    {
        var g = Pinned();
        foreach (float offset in new[] { 0f, 50f, 400f, 864f })
        {
            g.Scroll.OffsetY = offset;
            var ctx = g.RenderRecorded();

            Assert.Equal(40 + 18, Center(NameOp(ctx, "N05")));
            Assert.Equal(220 + 18, Center(NameOp(ctx, "N02")));
        }

        static float Center(DrawOp op) => op.Rect.Y + op.Rect.Height / 2;
    }

    [Fact]
    public void ScrollingRows_AreClippedBetweenTheBands()
    {
        var g = Pinned();
        g.Scroll.OffsetY = 20;

        var ctx = g.RenderRecorded();

        // The bands are drawn after the rows, so a row may reach under the top one; nothing reaches into the bottom one
        var rows = ctx.Texts.Where(o => o.Text.StartsWith('N') && o.Text is not ("N05" or "N02" or "Name")).ToList();
        Assert.NotEmpty(rows);
        Assert.All(rows, op => Assert.True(op.Clip!.Value.Bottom <= 220, $"{op.Text} reaches into the bottom band"));
        Assert.True(ctx.Ops.IndexOf(NameOp(ctx, "N05")) > ctx.Ops.IndexOf(rows[^1]));
    }

    [Fact]
    public void TheLastRow_ScrollsClearOfTheBottomBand()
    {
        var g = Pinned();
        Assert.Equal(864, g.Scroll.MaxOffsetY); // the same extent as without pins

        g.Scroll.OffsetY = g.Scroll.MaxOffsetY;

        Assert.Equal(220, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 28) + 36);
        Assert.Equal("N29", g.NameAt(g.Hit(50, 219, KumikoPointerDeviceType.Touch).RowIndex));
        Assert.Equal("N02", g.NameAt(g.Hit(50, 220).RowIndex));
    }

    [Fact]
    public void AShortList_KeepsTheBottomRowsRightBelowTheOthers()
    {
        var g = Pinned(rows: 3, more: x => x.Source.Pin(x.Items[0], KumikoPinPosition.Bottom));

        Assert.Equal(40 + 2 * 36, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 2));
        Assert.Equal(2, g.Hit(50, 130).RowIndex);
        Assert.Equal(-1, g.Hit(50, 160).RowIndex);
    }

    [Fact]
    public void Dividers_SeparateTheBands()
    {
        var h = RenderHarness.Create(configure: x =>
        {
            x.Source.SetPinnedItems(new object[] { x.People[3] }, new object[] { x.People[1] });
            x.Source.FrozenRowCount = 1;
            x.Source.FrozenBottomRowCount = 1;
        });

        var ctx = h.Render();

        float[] pinned = ctx.Lines.Where(l => l.Color == h.Style.PinnedRowDividerColor).Select(l => l.Y1).ToArray();
        float[] frozen = ctx.Lines.Where(l => l.Color == h.Style.FrozenRowDividerColor).Select(l => l.Y1).ToArray();
        Assert.Equal(new[] { 76f, 364f }, pinned);  // below the pinned top row, above the pinned bottom row
        Assert.Equal(new[] { 112f, 328f }, frozen); // below the whole top band, above the frozen bottom row
    }

    [Fact]
    public void PinnedRows_HaveTheirOwnBackground()
    {
        var h = RenderHarness.Create(configure: x =>
        {
            x.Style.AlternateRowBackground = false;
            x.Source.SetPinnedItems(new object[] { x.People[3] }, new object[] { x.People[1] });
            x.Source.FrozenBottomRowCount = 1;
        });

        var ctx = h.Render();

        Assert.Equal(h.Style.PinnedRowBackgroundColor, RenderHarness.RowBackgrounds(ctx, 40, 600).Last().Color);
        Assert.Equal(h.Style.PinnedRowBackgroundColor, RenderHarness.RowBackgrounds(ctx, 364, 600).Last().Color);
        Assert.Equal(h.Style.FrozenRowBackgroundColor, RenderHarness.RowBackgrounds(ctx, 328, 600).Last().Color);
    }

    [Fact]
    public void ThePinnedCurrentCell_KeepsItsBorder()
    {
        var g = Pinned();
        g.Select(0, 1);

        var ctx = g.RenderRecorded();

        int fill = ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.FillRect && o.Rect.Y == 40 && o.Rect.Width >= 300);
        int border = ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.DrawRect && o.Rect.Equals(new KumikoRect(120, 40, 80, 36)));
        Assert.True(border > fill, "the row's fill covers the current cell's border");
    }

    [Fact]
    public void FrozenPanes_DrawTheBands()
    {
        var g = Pinned(width: 450, more: x =>
        {
            x.Name.FreezeMode = ColumnFreezeMode.Left;
            x.Score.FreezeMode = ColumnFreezeMode.Right;
        });

        var ctx = g.RenderRecorded();

        Assert.Single(ctx.TextsEqual("N05"));
        Assert.Single(ctx.TextsEqual("N02"));
        Assert.Contains(ctx.TextsEqual("50"), o => o.Rect.Y >= 40 && o.Rect.Bottom <= 76);   // N05's score
        Assert.Contains(ctx.TextsEqual("20"), o => o.Rect.Y >= 220 && o.Rect.X >= 200);      // N02's score
    }

    [Fact]
    public void APinnedFooter_IsBelowTheBottomBand()
    {
        var g = Pinned(more: x =>
        {
            x.Style.PinBottomSummaryRows = true;
            x.Source.AddTableSummaryRow(new TableSummaryRow
            {
                Position = SummaryPosition.Bottom,
                Columns = { new SummaryColumnDescription("Score", SummaryType.Sum) },
            });
        });

        Assert.Equal(184, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 29));
        Assert.Equal("N02", g.NameAt(g.Hit(50, 200).RowIndex));
        Assert.Equal(-1, g.Hit(50, 230).RowIndex);
    }

    [Fact]
    public void TooManyPinnedRows_AreCutOff_AndNothingThrows()
    {
        var g = new InputGrid(30, configure: x =>
            x.Source.SetPinnedItems(x.Items.Take(8), x.Items.Skip(10).Take(8)));

        g.RenderRecorded();
        g.Scroll.OffsetY = g.Scroll.MaxOffsetY;
        g.RenderRecorded();

        for (float y = 41; y < 256; y += 20) Assert.InRange(g.Hit(50, y).RowIndex, -1, 29);
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.End, InputModifiers.Control);
        g.Render();
    }

    // ── Hit testing, keyboard, scrolling ──

    [Fact]
    public void APointOnABand_IsItsRow_NeverTheRowBeneath()
    {
        var g = Pinned();
        g.Scroll.OffsetY = 100;

        Assert.Equal(0, g.Hit(50, 41).RowIndex);
        Assert.Equal(0, g.Hit(50, 75).RowIndex);
        Assert.Equal(29, g.Hit(50, 221).RowIndex);
        Assert.Equal(29, g.Hit(50, 255).RowIndex);
        Assert.Equal(1 + (100 + 4) / 36, g.Hit(50, 80).RowIndex);
        Assert.Equal(1 + (100 + 219 - 76) / 36, g.Hit(50, 219, KumikoPointerDeviceType.Touch).RowIndex);
    }

    [Fact]
    public void Tapping_ABottomRow_SelectsIt_WithoutScrolling()
    {
        var g = Pinned();
        g.Scroll.OffsetY = 100;

        g.Tap(50, 238);

        Assert.Equal(29, g.Selection.CurrentCell.Row);
        Assert.Equal(100, g.Scroll.OffsetY);
    }

    [Fact]
    public void Arrows_WalkThroughTheBands_AndKeepBodyRowsBetweenThem()
    {
        var g = Pinned();
        g.Select(0, 0);

        for (int row = 1; row < 29; row++)
        {
            g.Key(KumikoKey.Down);
            float y = KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, row);
            Assert.Equal(row, g.Selection.CurrentCell.Row);
            Assert.InRange(y, 76, 220 - 36);
        }
        float end = g.Scroll.OffsetY;
        g.Key(KumikoKey.Down);
        Assert.Equal(29, g.Selection.CurrentCell.Row);
        Assert.Equal(end, g.Scroll.OffsetY);

        g.Key(KumikoKey.Up);
        Assert.Equal(28, g.Selection.CurrentCell.Row);
    }

    [Fact]
    public void PageDown_KeepsTheRowAboveTheBottomBand()
    {
        var g = Pinned();
        g.Select(1, 0);

        g.Key(KumikoKey.PageDown);

        float y = KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, g.Selection.CurrentCell.Row);
        Assert.True(g.Selection.CurrentCell.Row > 1);
        Assert.InRange(y, 76, 220 - 36);
    }

    [Fact]
    public void ScrollingToARow_PlacesItBetweenTheBands_AndABandRowNeedsNone()
    {
        var g = Pinned();

        g.Scroll.OffsetY = KumikoScroller.GetRowOffsetY(g.Source, g.Style, g.Scroll, 15, KumikoScrollPosition.End);
        Assert.Equal(220 - 36, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 15));
        g.Scroll.OffsetY = KumikoScroller.GetRowOffsetY(g.Source, g.Style, g.Scroll, 15, KumikoScrollPosition.Start);
        Assert.Equal(76, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 15));

        float before = g.Scroll.OffsetY;
        Assert.Equal(before, KumikoScroller.GetRowOffsetY(g.Source, g.Style, g.Scroll, 29, KumikoScrollPosition.Start));
        Assert.Equal(before, KumikoScroller.GetRowOffsetY(g.Source, g.Style, g.Scroll, 0, KumikoScrollPosition.Center));
    }

    [Fact]
    public void ScrollBars_EndAboveTheBottomBand()
    {
        var plain = new InputGrid();
        var pinned = Pinned();

        var a = ScrollBarGeometry.Compute(plain.Scroll, plain.Style, plain.Source.Columns, plain.Source);
        var b = ScrollBarGeometry.Compute(pinned.Scroll, pinned.Style, pinned.Source.Columns, pinned.Source);

        Assert.True(b.Vertical.Track.Bottom <= 220);
        Assert.True(a.Vertical.Track.Bottom > 220);
    }

    // ── Editing ──

    [Fact]
    public void AnEditor_InABandRow_IsPlacedThere_AndStaysWhileScrolling()
    {
        var g = Pinned();
        g.Select(29, 0);
        g.Key(KumikoKey.F2);
        Assert.True(g.Edit.IsEditing);
        g.Render();
        var bounds = g.Edit.ActiveEditor!.Bounds;
        Assert.InRange(bounds.Y, 220, 256);
        Assert.True(g.Edit.ActiveEditor.IsVisible);

        g.Scroll.OffsetY = 300;
        g.Render();
        Assert.Equal(bounds.Y, g.Edit.ActiveEditor.Bounds.Y);
        Assert.True(g.Edit.ActiveEditor.IsVisible);
    }

    [Fact]
    public void AnOpenEditor_FollowsItsItem_WhenItIsPinned()
    {
        var g = Pinned();
        g.Select(1, 0); // N00
        g.Key(KumikoKey.F2);

        g.Source.Pin(g.Items[0], KumikoPinPosition.Bottom);
        g.Render();

        Assert.True(g.Edit.IsEditing);
        Assert.Equal(29, g.Edit.EditCell.Row);
        Assert.InRange(g.Edit.ActiveEditor!.Bounds.Y, 220, 256);
    }

    // ── Row drag ──

    [Fact]
    public void DraggingAPinnedRow_MovesItAmongThePinnedRowsOnly()
    {
        var g = new InputGrid(30, configure: x =>
        {
            x.Style.AllowRowDragDrop = true;
            x.Source.SetPinnedItems(new object[] { x.Items[5], x.Items[6], x.Items[7] }, null);
        });
        var results = new List<RowReorderedEventArgs>();
        g.Input.RowReordered += (_, e) => results.Add(e);

        g.Press(150, 58);
        g.Move(150, 74);
        g.Move(150, 240); // far below the band: the drop stays on its last row
        Assert.False(g.Input.UpdateAutoScroll(g.Scroll, 16f)); // and the grid does not scroll for it
        g.Release(150, 240);

        Assert.Equal(new object[] { g.Items[6], g.Items[7], g.Items[5] }, g.Source.PinnedTopItems);
        Assert.Equal((0, 2), (Assert.Single(results).OldIndex, results[0].NewIndex));
    }

    [Fact]
    public void DraggingABodyRow_StopsAtTheBands()
    {
        var g = Pinned(more: x => x.Style.AllowRowDragDrop = true);
        var dragged = g.Source.GetItem(2);

        g.Press(150, 130);
        g.Move(150, 110);
        g.Move(150, 50); // over the top band
        g.Release(150, 50);

        Assert.Same(dragged, g.Source.GetItem(1));
        Assert.Equal(new object[] { g.Items.Single(i => i.Name == "N05") }, g.Source.PinnedTopItems);
    }

    // ── Grouping, load more, variable heights ──

    [Fact]
    public void StickyGroupHeaders_StartBelowTheTopBand()
    {
        var g = Pinned(more: x =>
        {
            x.Style.StickyGroupHeaders = true;
            x.Style.GroupPanelHeight = 0;
            x.Source.SetGroupDescriptions(new[] { new GroupDescription("Dept") });
        });
        Assert.True(g.Source.IsGroupHeaderRow(1));
        g.Scroll.OffsetY = 100;
        var ctx = g.RenderRecorded();

        var hit = g.Hit(150, 80);
        Assert.Equal(1, hit.RowIndex); // the pinned copy of the first group's header
        Assert.Equal("N05", g.NameAt(0));
        Assert.Equal(0, g.Hit(50, 50).RowIndex);
        Assert.Equal(g.Source.RowCount - 1, g.Hit(50, 250).RowIndex);
        Assert.NotEmpty(ctx.Ops);
    }

    [Fact]
    public void MixedHeights_InBothBands()
    {
        var g = Pinned(more: x =>
        {
            x.Style.RowHeightResolver = (in KumikoRowHeightContext c) => ((InputGrid.Item)c.DataItem).Name switch
            {
                "N05" => 50f,
                "N02" => 60f,
                "N00" => 80f,
                _ => (float?)null,
            };
        });
        g.Render();

        Assert.Equal(40 + 50, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 1));
        Assert.Equal(256 - 60, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 29));
        Assert.Equal(29, g.Hit(50, 197).RowIndex);
        Assert.Equal(0, g.Hit(50, 89).RowIndex);
        Assert.Equal(1, g.Hit(50, 91).RowIndex);

        g.Scroll.OffsetY = 1e6f;
        g.Render();
        g.Scroll.OffsetY = g.Scroll.MaxOffsetY;
        g.Render();
        Assert.Equal(256 - 60, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 28) + 36, 0.01f);
    }

    [Fact]
    public void TheRowViewport_ReportsTheBands()
    {
        var g = Pinned(more: x => x.Source.FrozenBottomRowCount = 1);
        g.Scroll.OffsetY = 36;
        g.Render();
        var rows = g.Renderer.RowViewport;

        Assert.Equal((1, 2), (rows.FrozenRowCount, rows.FixedBottomRowCount));
        Assert.Equal(256 - 72, rows.ScrollingRowsBottom);
        Assert.Equal(256, rows.RowsBottom);
        Assert.Equal(220, rows.GetRowTop(29));
        Assert.Equal(184, rows.GetRowTop(28));
        Assert.Equal(40, rows.GetRowTop(0));
        Assert.True(rows.LastRow < 28);
    }

    [Fact]
    public void AMillionRows_KeepTheBandStill_FromTheFirstToTheLastOffset()
    {
        var g = Pinned(rows: 1_000_000, more: x =>
        {
            x.Source.BackgroundRebuildThreshold = int.MaxValue;
            x.Style.RowHeight = 35.3f;
        });
        for (int i = 0; i <= 20; i++)
        {
            g.Scroll.ScrollTo(0, g.Scroll.MaxOffsetY / 20 * i);
            g.Render();
            Assert.Equal(256 - 35.3f, KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 999_999), 0.01f);
            Assert.Equal(999_999, g.Hit(50, 240).RowIndex);
        }
    }

    [Fact]
    public void ASwipedPinnedRow_UncoversItsItems()
    {
        var g = Pinned(more: x =>
        {
            x.Input.AllowSwiping = true;
            x.Input.TrailingSwipeItems.Add(new KumikoUI.Core.Rendering.ActionButtonDefinition { Label = "Delete" });
        });
        g.Pointer(InputAction.Pressed, 250, 238, deviceType: KumikoPointerDeviceType.Touch);
        for (int x = 240; x >= 150; x -= 10)
            g.Pointer(InputAction.Moved, x, 238, timestampMs: 400 + 20 * (250 - x), deviceType: KumikoPointerDeviceType.Touch);
        var ctx = g.RenderRecorded();

        var label = ctx.SingleText("Delete");
        Assert.InRange(label.Rect.Y, 220, 256);
        g.Pointer(InputAction.Released, 150, 238, timestampMs: 3000, deviceType: KumikoPointerDeviceType.Touch);
        while (g.Input.UpdateAnimations()) { }
        var hit = g.Input.HitTester.HitTest(290, 238, g.Scroll, g.Style, g.Source.Columns, g.Source.RowCount, g.Source);
        Assert.Equal((HitRegion.SwipeItem, 29), (hit.Region, hit.RowIndex));
    }

    [Fact]
    public void TheLoadMoreRow_FollowsTheBottomBand()
    {
        var g = new IncrementalLoading.LoadMoreGrid(20, configure: x => x.Source.SetPinnedItems(null, new object[] { x.Items[3] }));
        g.Frame(); // 20 rows, 10 on screen: the next batch is asked for
        g.Frame();
        g.ScrollToEnd();
        g.Frame();
        Assert.True(g.Style.EffectiveLoadMoreRowHeight > 0);

        float more = g.Style.EffectiveLoadMoreRowHeight;
        float band = KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 19);
        float last = KumikoScroller.GetRowY(g.Source, g.Style, g.Scroll, 18) + 36;

        Assert.Equal(IncrementalLoading.LoadMoreGrid.Height - 36 - more, band);
        Assert.Equal(last, band);
        Assert.Equal(19, g.Hit(50, band + 5).RowIndex);
        Assert.Equal(HitRegion.LoadMoreRow, g.Hit(50, band + 36 + more / 2).Region);

        g.Fake.Complete(5);
        g.Frame();
        Assert.Equal(25, g.Source.RowCount);
        Assert.Same(g.Items[3], g.Source.GetItem(24));
    }

    [Fact]
    public void TheEmptyView_ShowsOnlyWhenNoRowIsPinned()
    {
        var g = Pinned(more: x => x.Renderer.EmptyViewText = "Nothing here");
        g.Source.SetFilter(_ => false);
        Assert.Equal(2, g.Source.RowCount); // the pinned rows stay
        Assert.Empty(g.RenderRecorded().TextsEqual("Nothing here"));

        g.Source.FilterPinnedItems = true;
        Assert.Single(g.RenderRecorded().TextsEqual("Nothing here"));
    }

    [Fact]
    public void FrozenBottomRows_StayWhenTheSortChanges()
    {
        var g = new InputGrid(configure: x => x.Source.FrozenBottomRowCount = 2);
        Assert.Equal("N29", g.NameAt(g.Hit(50, 250).RowIndex));
        Assert.Equal("N28", g.NameAt(g.Hit(50, 190).RowIndex));

        g.Source.SetSort(g.Name, KumikoSortDirection.Descending);
        g.Render();

        Assert.Equal("N00", g.NameAt(g.Hit(50, 250).RowIndex));
    }

    [Fact]
    public void ACoveredBottomRowEditor_IsLiftedAboveTheKeyboard()
    {
        var g = Pinned();
        g.Select(29, 0);
        g.Key(KumikoKey.F2);
        g.Render();

        float moved = KumikoKeyboardAvoidance.ScrollEditorIntoView(g.Scroll, g.Source, g.Style, g.Edit, 100, applyInset: true);

        Assert.True(moved > 0);
        Assert.True(g.Edit.ActiveEditor!.Bounds.Bottom <= 156, $"the editor ends at {g.Edit.ActiveEditor.Bounds.Bottom}");
    }
}
