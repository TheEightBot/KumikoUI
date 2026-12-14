using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// How selected cells are drawn (#336): the fill and text of each cell, whole rows in the row-or-cell unit, and the
/// outline of the active range across panes and frozen rows.
/// </summary>
[Collection(nameof(RenderAllocationCollection))]
public class CellSelectionRenderTests
{
    // Name 0-150, Age 150-250, City 250-400, Salary 400-550; rows 36 px from y 40
    private static RenderHarness Grid(KumikoSelectionUnit unit = KumikoSelectionUnit.Cell, float width = 600,
        Action<RenderHarness>? configure = null)
    {
        var h = RenderHarness.Create(width: width, configure: configure);
        h.Selection.Unit = unit;
        h.Style.SelectionBorderColor = new KumikoColor(9, 8, 7);
        return h;
    }

    private static List<KumikoRect> Fills(RenderHarness h, RecordingDrawingContext ctx) =>
        ctx.Ops.Where(o => o.Kind == DrawOpKind.FillRect && o.Color == h.Style.SelectionColor)
            .Where(o => o.Visible is { Width: > 0, Height: > 0 }).Select(o => o.Rect).OrderBy(r => r.Y).ThenBy(r => r.X).ToList();

    private static List<KumikoRect> Outline(RecordingDrawingContext ctx) =>
        ctx.Ops.Where(o => o.Kind == DrawOpKind.Line && o.Color == new KumikoColor(9, 8, 7)).Select(o => o.Rect).ToList();

    [Fact]
    public void SelectedCells_AreFilled_WithTheSelectedTextColor_AndTheRowIsNot()
    {
        var h = Grid();
        h.Selection.SelectRange(new CellPosition(1, 1), new CellPosition(2, 2));

        var ctx = h.Render();

        Assert.Equal(new[]
        {
            new KumikoRect(150, 76, 100, 36), new KumikoRect(250, 76, 150, 36),
            new KumikoRect(150, 112, 100, 36), new KumikoRect(250, 112, 150, 36),
        }, Fills(h, ctx));
        Assert.Equal(h.Style.SelectionTextColor, ctx.SingleText("21", row: 1, h).Color);
        Assert.Equal(h.Style.CellTextColor, ctx.SingleText("P01").Color);
    }

    [Fact]
    public void RowUnit_DrawsNoCellFills_AndNoOutline()
    {
        var h = Grid(KumikoSelectionUnit.Row);
        h.Selection.SelectRange(1, 2);

        var ctx = h.Render();

        Assert.Equal(2, Fills(h, ctx).Count);
        Assert.Empty(Outline(ctx));
    }

    [Fact]
    public void AWholeRow_IsFilledAsARow_OnlyInTheRowOrCellUnit()
    {
        var h = Grid(KumikoSelectionUnit.RowOrCell);
        h.Selection.SelectRows(1, 1, add: false);
        h.Selection.AddRange(new KumikoCellRange(3, 3, 0, 0));
        Assert.Equal(new[] { new KumikoRect(0, 76, 600, 36), new KumikoRect(0, 148, 150, 36) }, Fills(h, h.Render()));

        h.Selection.Unit = KumikoSelectionUnit.Cell;
        h.Selection.SelectRows(1, 1, add: false);
        Assert.Equal(new[] { 150f, 100f, 150f, 150f }, Fills(h, h.Render()).Select(r => r.Width));
    }

    [Fact]
    public void TheActiveRange_IsOutlined_AndASingleCellIsNot()
    {
        var h = Grid();
        h.Selection.SelectRange(new CellPosition(1, 1), new CellPosition(2, 2));
        Assert.Equal(4, Outline(h.Render()).Count);

        h.Selection.AddRange(new KumikoCellRange(5, 5, 0, 0));
        Assert.Empty(Outline(h.Render()));

        h.Selection.SelectAll();
        h.Style.SelectionBorderWidth = 0;
        Assert.Empty(Outline(h.Render()));
    }

    [Fact]
    public void AcrossTheFrozenDivider_TheOutlineHasNoEdgeAtThePane()
    {
        var h = Grid(configure: g => g.Column("Name").FreezeMode = ColumnFreezeMode.Left);
        h.Selection.SelectRange(new CellPosition(1, 0), new CellPosition(2, 1));

        var lines = Outline(h.Render());

        // Frozen pane: left, top, bottom. Scrolling pane: right, top, bottom.
        Assert.Equal(6, lines.Count);
        Assert.Equal(new[] { 0f, 250f }, lines.Where(l => l.Width == 0).Select(l => l.X).Order());
    }

    [Fact]
    public void AcrossFrozenRows_TheOutlineHasNoEdgeBetweenTheBands()
    {
        var h = Grid(configure: g => g.Source.FrozenRowCount = 2);
        h.Scroll.OffsetY = 36;
        h.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(6, 0));

        var lines = Outline(h.Render());

        Assert.Equal(new[] { 40f, 40f + 7 * 36 - 36 }, lines.Where(l => l.Height == 0).Select(l => l.Y).Order());
        Assert.Equal(4, lines.Count(l => l.Width == 0));
    }

    [Fact]
    public void GroupRows_AndUnselectableRows_AreNotFilled()
    {
        var h = Grid();
        h.Selection.CanSelectItem = item => ((RenderHarness.Person)item).Name != "P02";
        h.Source.AddGroupDescription(new GroupDescription("City"));
        h.Selection.SelectColumns(0, 0, add: false);

        // The grouping panel (40 px) is above the header
        var rows = Fills(h, h.Render()).Select(r => (int)((r.Y - 80) / 36)).ToList();
        Assert.Equal(new[] { 1, 3, 4, 5 }, rows.Take(4)); // row 0 is the group header, row 2 the locked P02
        Assert.DoesNotContain(rows, h.Source.IsNonDataRow);
    }

    [Fact]
    public void HidingAColumn_MovesTheFillBeforeTheFrame_AndReportsIt()
    {
        var h = Grid();
        h.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(0, 1));
        int changes = 0;
        h.Selection.SelectionChanged += (_, _) => changes++;

        h.Column("Name").IsVisible = false;
        var ctx = h.Render();

        Assert.Equal(new KumikoRect(0, 40, 100, 36), Assert.Single(Fills(h, ctx)));
        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Cell)]
    [InlineData(KumikoSelectionUnit.RowOrCell)]
    public void SteadyState_RangesAcrossPanesAndFrozenRows_AllocatesNothing(KumikoSelectionUnit unit)
    {
        var h = Grid(unit, configure: g =>
        {
            g.Column("Name").FreezeMode = ColumnFreezeMode.Left;
            g.Column("Salary").FreezeMode = ColumnFreezeMode.Right;
            g.Source.FrozenRowCount = 1;
        });
        h.Selection.SelectRows(4, 6, add: false);
        for (int row = 0; row < 18; row += 3) h.Selection.AddRange(new KumikoCellRange(row, row, row % 4, 3));
        h.Selection.AddRange(new KumikoCellRange(0, 12, 0, 2));

        var ctx = new NoOpDrawingContext();
        void Frames(int count)
        {
            for (int i = 0; i < count; i++) h.Renderer.Render(ctx, h.Source, h.Scroll, h.Selection, h.Style);
        }
        Frames(20);
        long least = long.MaxValue;
        for (int attempt = 0; attempt < 3 && least > 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Frames(100);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(0, least);
    }
}
