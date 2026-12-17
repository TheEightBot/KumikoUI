using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;
using static KumikoUI.Core.Tests.TestHelpers.RenderHarness;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// <see cref="KumikoRenderer"/>'s full-width layers: the grouping panel, group header and group
/// summary rows, table summary rows, column and row drag overlays, the editor and popups — plus
/// known defects pinned as skipped tests until their fixes land.
/// </summary>
public class KumikoRendererOverlayTests
{
    // ── Grouping panel ────────────────────────────────────────────

    [Fact]
    public void GroupingPanel_IsDrawnAboveTheHeader_AndShiftsTheGridDown()
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        Assert.Contains(ctx.Fills, f => f.Color == h.Style.GroupPanelBackgroundColor && f.Rect.Equals(new KumikoRect(0, 0, 600, 40)));
        Assert.Contains(ctx.Lines, l => l.Color == h.Style.GridLineColor && Near(l.Y1, 40) && Near(l.Y2, 40) && Near(l.X2, 600));
        // Everything below the panel is translated by its height.
        Assert.Contains(ctx.Fills, f => f.Color == h.Style.HeaderBackgroundColor && f.Rect.Equals(new KumikoRect(0, 40, 600, 40)));
        Assert.Equal(40, ctx.SingleText("Name").Rect.Y);
        Assert.Equal(40 + 40 + 36, ctx.SingleText("P00").Rect.Y);
    }

    [Fact]
    public void GroupingPanel_DrawsTheLabelThenAChipPerGroup()
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));
        h.Source.AddGroupDescription(new GroupDescription("Age", "Years"));

        var ctx = h.Render();

        var label = ctx.SingleText("Grouped by:");
        Assert.Equal(new KumikoRect(10, 0, 11 * RecordingDrawingContext.CharWidth, 40), label.Rect);
        Assert.Equal(h.Style.GroupPanelLabelColor, label.Color);

        // Chip text uses the column header unless the group names its own.
        var city = ctx.SingleText("City", h.Style.GroupPanelChipTextColor);
        var years = ctx.SingleText("Years", h.Style.GroupPanelChipTextColor);
        Assert.Equal(10 + 88 + 10 + 4 + 10, city.Rect.X);
        Assert.True(years.Rect.X > city.Rect.Right);
        Assert.Equal(2, ctx.Fills.Count(f => f.Kind == DrawOpKind.FillRoundRect && f.Color == h.Style.GroupPanelChipBackgroundColor));
        // One hierarchy chevron (one joined polyline) between the chips.
        Assert.Single(ctx.Polylines, l => l.Color == h.Style.GroupPanelLabelColor);
        Assert.Empty(ctx.Lines.Where(l => l.Color == h.Style.GroupPanelLabelColor));
    }

    [Theory]
    [InlineData(KumikoSortDirection.Ascending, 17f)]  // arrow head at the top of the 26 px chip (centre 20)
    [InlineData(KumikoSortDirection.Descending, 23f)] // arrow head at the bottom
    public void GroupingPanel_ChipArrow_ShowsTheGroupSortDirection(KumikoSortDirection direction, float headY)
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City") { GroupSortDirection = direction });

        var arrow = Assert.Single(h.Render().Polygons, o => o.Color == h.Style.GroupPanelChipAccentColor);

        // One filled triangle, the same shape as the header's sort arrow (#119): apex at the arrow head (top when
        // ascending), base on the other side.
        var apex = Assert.Single(arrow.Points!, p => Near(p.Y, headY));
        Assert.Equal(3, arrow.Points!.Length);
        Assert.Equal(2, arrow.Points.Count(p => Near(p.Y, Near(headY, 17f) ? 23f : 17f)));
        Assert.True(apex.X > arrow.Points.Min(p => p.X) && apex.X < arrow.Points.Max(p => p.X));
    }

    // ── Group header rows ─────────────────────────────────────────

    [Fact]
    public void GroupHeader_SpansTheViewport_WithTitleCountAndChevron()
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        // Row 0 is the Oslo header: below the 40 px panel and the 40 px header.
        Assert.Contains(ctx.Fills, f => f.Color == h.Style.GroupHeaderBackgroundColor && f.Rect.Equals(new KumikoRect(0, 80, 600, 36)));
        var title = Assert.Single(ctx.Texts, t => t.Color == h.Style.GroupHeaderTextColor && Near(t.Rect.Y, 80));
        Assert.Equal("City: Oslo", title.Text);
        Assert.Equal(8 + 14 + 8, title.Rect.X);
        var count = Assert.Single(ctx.Texts, t => t.Color == h.Style.GroupHeaderCountColor && Near(t.Rect.Y, 80));
        Assert.Equal(" (10)", count.Text);
        Assert.Equal(title.Rect.X + "City: Oslo".Length * RecordingDrawingContext.CharWidth, count.Rect.X);
        // The header's content is clipped to the part right of the chevron (#332), inside the data area below the header.
        Assert.Equal(new KumikoRect(30, 80, 562, 36), title.Clip);
        Assert.Contains(ctx.Fills, f => f.Kind == DrawOpKind.FillRoundRect && f.Color == h.Style.GroupChevronBackgroundColor && f.Rect.Top > 80 && f.Rect.Bottom < 116);
    }

    [Theory]
    [InlineData(false, true)]  // expanded (down): a horizontal top edge
    [InlineData(true, false)]  // collapsed (right): a vertical left edge
    public void GroupHeader_ChevronShape_FollowsExpansion(bool collapse, bool expectHorizontalEdge)
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));
        if (collapse) h.Source.ToggleGroupExpansion(0);

        var ctx = h.Render();
        var chevron = Assert.Single(ctx.Polygons, o => o.Color == h.Style.GroupChevronColor && o.Rect.Top >= 80 && o.Rect.Bottom <= 116);

        Assert.Equal(3, chevron.Points!.Length);
        bool horizontalEdge = chevron.Points.Count(p => Near(p.Y, chevron.Points.Min(q => q.Y))) == 2;
        bool verticalEdge = chevron.Points.Count(p => Near(p.X, chevron.Points.Min(q => q.X))) == 2;
        Assert.Equal(expectHorizontalEdge, horizontalEdge);
        Assert.Equal(!expectHorizontalEdge, verticalEdge);
        Assert.DoesNotContain(ctx.Lines, l => l.Color == h.Style.GroupChevronColor);
    }

    [Fact]
    public void GroupHeader_NestedLevel_IsIndented()
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));
        h.Source.AddGroupDescription(new GroupDescription("Age"));

        var titles = h.Render().Texts.Where(t => t.Color == h.Style.GroupHeaderTextColor).OrderBy(t => t.Rect.Y).ToList();

        Assert.StartsWith("City: Oslo", titles[0].Text);
        Assert.StartsWith("Age: ", titles[1].Text);
        Assert.Equal(titles[0].Rect.X + h.Style.GroupIndentWidth, titles[1].Rect.X);
    }

    [Fact]
    public void GroupHeader_AppendsTheCaptionSummary()
    {
        var h = Create();
        h.Source.CaptionSummary = new CaptionSummaryDescription { Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) } };
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var texts = h.Render().Texts;
        var caption = texts.First(t => t.Color == h.Style.CaptionSummaryTextColor);

        Assert.StartsWith("  —  ", caption.Text);
        Assert.EndsWith(h.Source.GetCaptionSummaryText(h.Source.GetGroupHeaderInfo(0)!.GroupPath)!, caption.Text);
        var count = texts.First(t => t.Color == h.Style.GroupHeaderCountColor);
        Assert.Equal(count.Rect.X + count.Text!.Length * RecordingDrawingContext.CharWidth, caption.Rect.X);
    }

    [Fact]
    public void GroupRows_AreSkippedByTheColumnPasses()
    {
        var h = Create(rows: 4);
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        // The Oslo header row (y 80) gets only the full-width group background, no data-row background.
        var atHeader = RowBackgrounds(ctx, 80, 600).ToList();
        Assert.Equal(new[] { h.Style.GroupHeaderBackgroundColor }, atHeader.Select(f => f.Color));
    }

    // ── Group summary rows ────────────────────────────────────────

    [Fact]
    public void GroupSummary_FollowsTheGroupsRows_WithTitleAndValueInItsColumn()
    {
        var h = Create(rows: 4);
        h.Source.AddGroupSummaryRow(new GroupSummaryRow("Sub") { Title = "Subtotal", Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        // Oslo header, P00, P02, then the summary at row 3: 80 + 3 × 36.
        const float y = 188;
        Assert.True(h.Source.IsGroupSummaryRow(3));
        Assert.Contains(ctx.Fills, f => f.Color == h.Style.GroupSummaryRowBackgroundColor && f.Rect.Equals(new KumikoRect(0, y, 600, 36)));
        // Each group gets its own summary: Oslo's at row 3, Rome's at row 7.
        var titles = ctx.TextsEqual("Subtotal").OrderBy(t => t.Rect.Y).ToList();
        Assert.Equal(2, titles.Count);
        Assert.Equal(new KumikoRect(16, y, 200, 36), titles[0].Rect);
        Assert.Equal(y + 4 * 36, titles[1].Rect.Y);
        var value = Assert.Single(ctx.Texts, t => t.Color == h.Style.GroupSummaryRowTextColor && Near(t.Rect.Y, y) && t.Text != "Subtotal");
        Assert.Equal(new KumikoRect(158, y, 84, 36), value.Rect);
    }

    [Fact]
    public void GroupSummary_ValueInANarrowColumn_OverflowsAfterTheTitle()
    {
        var h = Create(rows: 4);
        h.Column("Age").Width = 80;
        h.Source.AddGroupSummaryRow(new GroupSummaryRow("Sub") { Title = "Subtotal", Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        var overflow = ctx.Texts.Where(t => t.Text!.StartsWith("  |  ", StringComparison.Ordinal)).OrderBy(t => t.Rect.Y).ToList();
        Assert.Equal(2, overflow.Count);
        Assert.Equal(new KumikoRect(16 + 8 * RecordingDrawingContext.CharWidth, 188, 600 / 3f - 80 - 8, 36), overflow[0].Rect);
        Assert.Equal(h.Style.GroupSummaryRowTextColor, overflow[0].Color);
    }

    [Fact]
    public void GroupSummary_WithoutATitle_DrawsOnlyTheValues()
    {
        var h = Create(rows: 4);
        h.Column("Age").Width = 80;
        h.Source.AddGroupSummaryRow(new GroupSummaryRow("Sub") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum), new SummaryColumnDescription("Salary", SummaryType.Sum) } });
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render();

        // Age is too narrow and there is no title to flow after, so only Salary's value is drawn.
        var values = ctx.Texts.Where(t => t.Color == h.Style.GroupSummaryRowTextColor).ToList();
        Assert.Equal(2, values.Count);
        Assert.All(values, v => Assert.Equal(388, v.Rect.X));
    }

    // ── Table summary rows ────────────────────────────────────────

    [Fact]
    public void TopSummary_SitsBelowTheHeader_AndPushesRowsDown()
    {
        var h = Create();
        h.Source.AddTableSummaryRow(new TableSummaryRow("Totals", SummaryPosition.Top)
        {
            Title = "Totals",
            Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) },
        });

        var ctx = h.Render();

        var background = Assert.Single(ctx.Fills, f => f.Color == h.Style.SummaryRowBackgroundColor);
        Assert.Equal(new KumikoRect(0, 40, 600, 36), background.Rect);
        Assert.Equal(new KumikoRect(16, 40, 200, 36), ctx.SingleText("Totals").Rect);
        var value = ctx.SingleText(h.Source.ComputedTopSummaries[0].Values["Age"]);
        Assert.Equal(new KumikoRect(158, 40, 84, 36), value.Rect);
        Assert.Equal(h.Style.SummaryRowTextColor, value.Color);
        Assert.Equal(76, ctx.SingleText("P00").Rect.Y);
        Assert.True(background.Index > ctx.SingleText("P00").Index, "rows are painted over the top summary");
    }

    [Fact]
    public void Summary_ValueInANarrowColumn_OverflowsAfterTheTitle()
    {
        var h = Create();
        h.Column("Age").Width = 80; // 64 px usable: below the 70 px threshold
        h.Source.AddTableSummaryRow(new TableSummaryRow("Totals", SummaryPosition.Top)
        {
            Title = "Totals",
            Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) },
        });

        var ctx = h.Render();

        string value = h.Source.ComputedTopSummaries[0].Values["Age"];
        Assert.Empty(ctx.TextsEqual(value));
        var overflow = ctx.SingleText("  |  " + value);
        Assert.Equal(16 + 6 * RecordingDrawingContext.CharWidth, overflow.Rect.X);
        Assert.Equal(40, overflow.Rect.Y);
    }

    // ── Column drag overlay ───────────────────────────────────────

    [Fact]
    public void ColumnDrag_DrawsAGhostHeaderAtThePointer_OverTheHeader()
    {
        var h = Create();

        var ctx = h.Render(dragColumnIndex: 1, dragColumnScreenX: 220);

        var ghost = Assert.Single(ctx.Fills, f => f.Color == h.Style.HeaderBackgroundColor.WithAlpha(180));
        Assert.Equal(new KumikoRect(220, 0, 100, 40), ghost.Rect);
        Assert.Contains(ctx.Ops, o => o.Kind == DrawOpKind.DrawRect && o.Color == h.Style.CurrentCellBorderColor && o.Rect.Equals(ghost.Rect) && Near(o.StrokeWidth, 2));
        var titles = ctx.TextsEqual("Age").OrderBy(t => t.Index).ToList();
        Assert.Equal(2, titles.Count);
        Assert.Equal(228, titles[1].Rect.X);
        Assert.True(ghost.Index > titles[0].Index);
    }

    [Fact]
    public void ColumnDrag_OutOfRangeIndex_DrawsNothing()
    {
        var h = Create();

        var ctx = h.Render(dragColumnIndex: 9, dragColumnScreenX: 220);

        Assert.DoesNotContain(ctx.Fills, f => f.Color == h.Style.HeaderBackgroundColor.WithAlpha(180));
    }

    // ── Row drag overlay ──────────────────────────────────────────

    [Fact]
    public void RowDrag_DrawsAGhostRowAndADropIndicatorAtTheInsertionPoint()
    {
        var h = Create();

        var ctx = h.Render(dragRowIndex: 2, dragRowScreenY: 150);

        var ghost = Assert.Single(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.Equal(new KumikoRect(0, 150, 600, 36), ghost.Rect);
        Assert.Contains(ctx.Ops, o => o.Kind == DrawOpKind.DrawRect && o.Color == h.Style.RowDragBorderColor && o.Rect.Equals(ghost.Rect));
        var ghostText = Assert.Single(ctx.TextsEqual("P02"), t => Near(t.Rect.Y, 150));
        Assert.Equal(h.Style.CellTextColor.WithAlpha(200), ghostText.Color);

        // Ghost centre 168 lies in row 3 (148–184): row 2 moves down to index 3, so the line marks row 3's bottom edge.
        var indicator = ctx.Lines.Where(l => l.Color == h.Style.RowDropIndicatorColor).ToList();
        Assert.Contains(indicator, l => Near(l.Y1, 184) && Near(l.Y2, 184) && Near(l.X1, 0) && Near(l.X2, 600));
        Assert.Equal(2, indicator.Count(l => Near(l.X1, l.X2))); // end caps
    }

    [Fact]
    public void RowDrag_OverTheFrozenBand_DropsBetweenFrozenRows()
    {
        var h = Create();
        h.Source.FrozenRowCount = 3;
        h.Scroll.OffsetY = 100;

        var ctx = h.Render(dragRowIndex: 5, dragRowScreenY: 60);

        // Ghost centre 78 lies in frozen row 1 (76–112): the indicator marks its top edge, ignoring the scroll.
        Assert.Contains(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor && Near(l.Y1, 76) && Near(l.Y2, 76) && Near(l.X2, 600));
        Assert.Single(ctx.TextsEqual("P05"), t => Near(t.Rect.Y, 60));
    }

    [Fact]
    public void RowDrag_GroupRow_DrawsNoGhost()
    {
        // A group header is never dragged; a stale index pointing at one draws nothing.
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render(dragRowIndex: 0, dragRowScreenY: 150);

        Assert.DoesNotContain(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.DoesNotContain(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor);
    }

    [Fact]
    public void RowDrag_MovingUp_MarksTheTopOfTheTargetRow()
    {
        var h = Create();

        var ctx = h.Render(dragRowIndex: 6, dragRowScreenY: 80); // ghost centre 98 in row 1 (76–112)

        Assert.Contains(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor && Near(l.Y1, 76) && Near(l.Y2, 76));
    }

    [Fact]
    public void RowDrag_OverItself_DrawsNoIndicator()
    {
        var h = Create();

        var ctx = h.Render(dragRowIndex: 2, dragRowScreenY: 116); // ghost centre 134 in row 2

        Assert.Single(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.DoesNotContain(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor);
    }

    [Fact]
    public void RowDrag_UnderGrouping_GhostAndIndicatorStayInViewportCoordinates()
    {
        // Grouping panel 40 + header 40: rows start at 80. Rows: 0 [Oslo], 1 P00, 2 P02, 3 P04, 4 [Rome], ... The
        // drag position is in viewport coordinates, so the ghost is drawn exactly there despite the panel's offset.
        var h = Create(rows: 6);
        h.Source.AddGroupDescription(new GroupDescription("City"));

        var ctx = h.Render(dragRowIndex: 1, dragRowScreenY: 162); // ghost centre 180 in row 2 (152–188)

        var ghost = Assert.Single(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.Equal(162, ghost.Rect.Y);
        Assert.Single(ctx.TextsEqual("P00"), t => Near(t.Rect.Y, 162));
        Assert.Contains(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor && Near(l.Y1, 188) && Near(l.Y2, 188));
    }

    [Fact]
    public void RowDrag_OverAnotherGroup_DrawsNoIndicator()
    {
        var h = Create(rows: 6);
        h.Source.AddGroupDescription(new GroupDescription("City"));
        int lastRow = h.Source.RowCount - 1; // a row of the second group

        var ctx = h.Render(dragRowIndex: 1, dragRowScreenY: 80f + 36f * lastRow);

        Assert.Single(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.DoesNotContain(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor);
    }

    [Fact]
    public void RowDrag_WithLeftDragHandle_StartsTheGhostAfterTheHandle()
    {
        var h = Create();
        h.Style.ShowRowDragHandle = true;

        var ctx = h.Render(dragRowIndex: 2, dragRowScreenY: 150);

        var ghost = Assert.Single(ctx.Fills, f => f.Color == h.Style.RowDragOverlayColor);
        Assert.Equal(new KumikoRect(32, 150, 568, 36), ghost.Rect);
        Assert.Contains(ctx.Lines, l => l.Color == h.Style.RowDropIndicatorColor && Near(l.Y1, l.Y2) && Near(l.X1, 32) && Near(l.X2, 600));
    }

    // ── Editor and popups ─────────────────────────────────────────

    [Fact]
    public void PopupsAreDrawnLast_AboveTheEditor_Unclipped()
    {
        var h = Create();
        h.Source.AddGroupDescription(new GroupDescription("City"));
        var edit = new EditSession { Style = h.Style };
        Assert.True(edit.BeginEdit(1, 0, h.Column("Name"), h.Source, new KumikoRect(0, 116, 150, 36)));
        var popups = new PopupManager();
        var probe = new ProbeComponent { Bounds = new KumikoRect(0, 0, 80, 60) };
        popups.Show(probe, new KumikoRect(100, 100, 50, 20));

        var ctx = h.Render(editSession: edit, popupManager: popups);

        var popup = ctx.Ops[^1];
        Assert.Equal(ProbeComponent.ProbeColor, popup.Color);
        Assert.Equal(new KumikoRect(100, 120, 80, 60), popup.Rect);
        Assert.Null(popup.Clip);
        int editorBackground = ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.FillRect && o.Rect.Equals(edit.ActiveEditor!.Bounds));
        Assert.True(editorBackground > 0 && editorBackground < popup.Index);
        // The editor is drawn in viewport coordinates, outside the grouping panel's translation.
        Assert.Equal(116, ctx.Ops[editorBackground].Rect.Y);
    }

    // ── Known defects (un-skip when the fix lands) ────────────────

    [Fact]
    public void RowStyleTextOverride_DoesNotLeakIntoTheColumnStyleOrOtherRows()
    {
        var h = Create();
        var name = h.Column("Name");
        name.CellStyle = new KumikoCellStyle { Padding = 4 };
        var red = new KumikoColor(255, 0, 0);
        h.Style.RowStyleResolver = item => ((RenderHarness.Person)item!).Name == "P00" ? new KumikoRowStyle { TextColor = red } : null;

        var ctx = h.Render();

        Assert.Equal(red, ctx.SingleText("P00").Color);
        Assert.Equal(h.Style.CellTextColor, ctx.SingleText("P01").Color);
        Assert.Null(name.CellStyle.TextColor);
    }

    [Fact]
    public void Resolvers_NeverModifyTheColumnStyleOrTheirOwnResults_AcrossFrames()
    {
        // #22: a resolver returning a (cached) style for row 0 leaves rows 1..n, col.CellStyle and the
        // resolver's own instances unchanged across two frames.
        var h = Create();
        var name = h.Column("Name");
        var city = h.Column("City");
        name.CellStyle = new KumikoCellStyle { Padding = 4 };
        var red = new KumikoColor(255, 0, 0);
        var blue = new KumikoColor(0, 0, 255);
        var cachedCellStyle = new KumikoCellStyle { BackgroundColor = blue };
        var cachedRowStyle = new KumikoRowStyle { TextColor = red };
        h.Style.CellStyleResolver = (item, col) => ((RenderHarness.Person)item).Name == "P00" ? cachedCellStyle : null;
        h.Style.RowStyleResolver = item => ((RenderHarness.Person)item!).Name == "P00" ? cachedRowStyle : null;

        for (int frame = 0; frame < 2; frame++)
        {
            var ctx = h.Render();

            Assert.Equal(red, ctx.SingleText("P00").Color);
            Assert.Equal(h.Style.CellTextColor, ctx.SingleText("P01").Color);
            Assert.DoesNotContain(ctx.Fills, f => f.Color == blue && RenderHarness.Near(f.Rect.Y, h.RowTop(1)));
            Assert.Contains(ctx.Fills, f => f.Color == blue && RenderHarness.Near(f.Rect.Y, h.RowTop(0)));
        }

        Assert.Null(name.CellStyle.TextColor);
        Assert.Equal(4, name.CellStyle.Padding);
        Assert.Null(city.CellStyle);
        Assert.Null(cachedCellStyle.TextColor);
        Assert.Null(cachedCellStyle.Font);
        Assert.Null(cachedCellStyle.Padding);
        Assert.Equal(blue, cachedCellStyle.BackgroundColor);
    }

    [Fact(Skip = "CORE-25, fixed by #27: summary values of scrollable columns are drawn outside the scroll clip.")]
    public void TableSummary_ScrollableColumnValue_NeverOverlapsTheFrozenPane()
    {
        // Name frozen (0–150); scrolled 50 px, Age spans 100–200 and slides under the frozen pane.
        var h = Create(width: 300);
        h.Column("Name").FreezeMode = ColumnFreezeMode.Left;
        h.Source.AddTableSummaryRow(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        h.Scroll.OffsetX = 50;

        var ctx = h.Render();

        var value = ctx.SingleText(h.Source.ComputedBottomSummaries[0].Values["Age"]);
        Assert.Equal(0, RectMath.HorizontalOverlap(value.Visible ?? KumikoRect.Empty, 0, 150));
    }

    [Fact(Skip = "CORE-25, fixed by #27: group summary values of scrollable columns are drawn outside the scroll clip.")]
    public void GroupSummary_ScrollableColumnValue_NeverOverlapsTheFrozenPane()
    {
        var h = Create(rows: 4, width: 300);
        h.Column("Name").FreezeMode = ColumnFreezeMode.Left;
        h.Source.AddGroupSummaryRow(new GroupSummaryRow("Sub") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        h.Source.AddGroupDescription(new GroupDescription("City"));
        h.Scroll.OffsetX = 50;

        var ctx = h.Render();

        var values = ctx.Texts.Where(t => t.Color == h.Style.GroupSummaryRowTextColor).ToList();
        Assert.NotEmpty(values);
        Assert.All(values, v => Assert.Equal(0, RectMath.HorizontalOverlap(v.Visible ?? KumikoRect.Empty, 0, 150)));
    }
}

internal static class ColoredTextAssertions
{
    /// <summary>The single text op with this text drawn in <paramref name="color"/>.</summary>
    public static DrawOp SingleText(this RecordingDrawingContext ctx, string text, KumikoColor color) =>
        Assert.Single(ctx.TextsEqual(text), o => o.Color == color);
}
