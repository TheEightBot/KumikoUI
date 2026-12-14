using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>Border color, width and sides on cell, row and header styles (#400).</summary>
public class KumikoRendererBorderTests
{
    private static readonly KumikoColor Red = new(200, 10, 10);
    private static readonly KumikoColor Blue = new(10, 10, 200);
    private const float EdgeTolerance = 0.01f;

    private static RenderHarness Grid(Action<RenderHarness>? configure = null) =>
        RenderHarness.Create(rows: 10, width: 600, height: 400, configure: configure);

    private static List<DrawOp> Strips(RecordingDrawingContext ctx, KumikoColor color) =>
        ctx.Ops.Where(o => o.Kind == DrawOpKind.FillRect && o.Color == color).ToList();

    private static bool Near(float a, float b) => Math.Abs(a - b) < EdgeTolerance;

    private static bool Has(IEnumerable<DrawOp> ops, float x, float y, float w, float h) =>
        ops.Any(o => Near(o.Rect.X, x) && Near(o.Rect.Y, y) && Near(o.Rect.Width, w) && Near(o.Rect.Height, h));

    // ── Cell borders ──

    [Fact]
    public void NoBorderStyle_DrawsNoBorderOps_AndStyleMembersAloneDoNothing()
    {
        var baseline = Grid().Render();
        var h = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderWidth = 4, BorderSides = KumikoBorderSides.Left });

        var ctx = h.Render();

        Assert.Equal(baseline.Ops.Count, ctx.Ops.Count);
    }

    [Fact]
    public void ABorderColor_DrawsAllFourSidesOnePixelInsideTheCell()
    {
        var h = Grid(g => g.Style.CellStyleResolver = (item, col) =>
            col.PropertyName == "Age" && ((RenderHarness.Person)item).Name == "P02" ? new KumikoCellStyle { BorderColor = Red } : null);

        var strips = Strips(h.Render(), Red);

        // Age is the second column: x 150..250; row 2: y 40 + 2 * 36 (header 40, rows 36)
        float x = 150, y = h.RowTop(2), w = 100, ht = h.Style.RowHeight;
        Assert.Equal(4, strips.Count);
        Assert.True(Has(strips, x, y, w, 1), "top");
        Assert.True(Has(strips, x, y + ht - 1, w, 1), "bottom");
        Assert.True(Has(strips, x, y + 1, 1, ht - 2), "left");
        Assert.True(Has(strips, x + w - 1, y + 1, 1, ht - 2), "right");
    }

    [Fact]
    public void Sides_AreHonored()
    {
        var h = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle
        {
            BorderColor = Red, BorderSides = KumikoBorderSides.Left | KumikoBorderSides.Bottom,
        });

        var strips = Strips(h.Render(), Red);

        Assert.All(strips, s => Assert.True(Near(s.Rect.X, 150) && (Near(s.Rect.Width, 1) || Near(s.Rect.Height, 1))));
        Assert.Equal(10 * 2, strips.Count); // two sides, ten rows
        Assert.DoesNotContain(strips, s => Near(s.Rect.X, 249));
    }

    [Fact]
    public void SidesNone_AndZeroWidth_DrawNothing()
    {
        var none = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red, BorderSides = KumikoBorderSides.None });
        var zero = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red, BorderWidth = 0 });
        var negative = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red, BorderWidth = -2 });

        Assert.Empty(Strips(none.Render(), Red));
        Assert.Empty(Strips(zero.Render(), Red));
        Assert.Empty(Strips(negative.Render(), Red));
    }

    [Fact]
    public void Width_SetsTheStripThickness_AndIsCutToHalfTheCell()
    {
        var wide = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red, BorderWidth = 3, BorderSides = KumikoBorderSides.Top });
        var huge = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red, BorderWidth = 500, BorderSides = KumikoBorderSides.Top });

        Assert.All(Strips(wide.Render(), Red), s => Assert.Equal(3, s.Rect.Height, 2));
        Assert.All(Strips(huge.Render(), Red), s => Assert.Equal(h18(huge), s.Rect.Height, 2));

        static float h18(RenderHarness h) => h.Style.RowHeight / 2f;
    }

    [Fact]
    public void ABorderOnAnEveryRowColumn_ShowsOnEveryRow()
    {
        var h = Grid(g => g.Column("City").CellStyle = new KumikoCellStyle { BorderColor = Blue, BorderSides = KumikoBorderSides.Bottom });

        var strips = Strips(h.Render(), Blue);

        Assert.Equal(10, strips.Count);
        for (int row = 0; row < 10; row++)
            Assert.True(Has(strips, 250, h.RowTop(row) + h.Style.RowHeight - 1, 150, 1));
    }

    [Fact]
    public void TheResolverWinsMemberByMember_OverTheColumnStyle()
    {
        var h = Grid(g =>
        {
            g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Blue, BorderWidth = 2, BorderSides = KumikoBorderSides.Top };
            g.Style.CellStyleResolver = (item, col) =>
                col.PropertyName == "Age" && ((RenderHarness.Person)item).Name == "P01"
                    ? new KumikoCellStyle { BorderColor = Red } // color from the cell resolver; width and sides from the column
                    : null;
        });

        var ctx = h.Render();

        var red = Strips(ctx, Red);
        var redStrip = Assert.Single(red);
        Assert.Equal(2, redStrip.Rect.Height, 2);
        Assert.Equal(9, Strips(ctx, Blue).Count);
    }

    [Fact]
    public void ABorder_IsDrawnOverTheGridLines_AndUnderTheCurrentCellBorderDrawnAgain()
    {
        var h = Grid(g =>
        {
            g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = Red };
            g.Selection.CurrentCell = new CellPosition(2, 1);
        });

        var ctx = h.Render();

        int lastGridLine = ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.Line && o.Color == h.Style.GridLineColor);
        int firstBorder = ctx.Ops.FindIndex(o => o.Kind == DrawOpKind.FillRect && o.Color == Red);
        Assert.True(firstBorder > lastGridLine, "borders come after the grid lines");

        var currents = ctx.Ops.Where(o => o.Kind == DrawOpKind.DrawRect && o.Color == h.Style.CurrentCellBorderColor).ToList();
        Assert.True(currents.Count >= 1);
        Assert.True(currents[^1].Index > ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.FillRect && o.Color == Red),
            "the current cell's border is last");
    }

    [Fact]
    public void TheBorderStrips_NeverOverlap_SoATranslucentColorIsNotDoubled()
    {
        var h = Grid(g => g.Column("Age").CellStyle = new KumikoCellStyle { BorderColor = new KumikoColor(200, 10, 10, 90), BorderWidth = 3 });

        var strips = Strips(h.Render(), new KumikoColor(200, 10, 10, 90)).Where(s => Near(s.Rect.X, 150) || s.Rect.X > 150).Take(4).ToList();

        for (int i = 0; i < strips.Count; i++)
            for (int j = i + 1; j < strips.Count; j++)
                Assert.Null(RectMath.Intersect(strips[i].Rect, strips[j].Rect) is { Width: > 0.001f, Height: > 0.001f } r ? r : (KumikoRect?)null);
    }

    [Fact]
    public void ABorder_IsClippedWithItsPane_ScrolledColumnsDoNotBleedIntoTheFrozenPane()
    {
        var h = Grid(g =>
        {
            g.Column("Name").FreezeMode = ColumnFreezeMode.Left;
            g.Column("City").CellStyle = new KumikoCellStyle { BorderColor = Red };
            g.Scroll.ScrollTo(100, 0);
        });

        var ctx = h.Render();

        Assert.All(Strips(ctx, Red), s => Assert.NotNull(s.Clip));
        Assert.All(Strips(ctx, Red), s => Assert.True(s.Clip!.Value.X >= 150 - 0.01f));
    }

    // ── Row borders ──

    [Fact]
    public void ARowBorder_SpansTheRow_FromTheFirstToTheLastColumn()
    {
        var h = Grid(g => g.Style.RowStyleResolver = item =>
            ((RenderHarness.Person)item).Name == "P03" ? new KumikoRowStyle { BorderColor = Red } : null);

        var strips = Strips(h.Render(), Red);

        float y = h.RowTop(3), ht = h.Style.RowHeight;
        Assert.Equal(4, strips.Count);
        Assert.True(Has(strips, 0, y, 550, 1), "top");        // Name 150 + Age 100 + City 150 + Salary 150
        Assert.True(Has(strips, 0, y + ht - 1, 550, 1), "bottom");
        Assert.True(Has(strips, 0, y + 1, 1, ht - 2), "left");
        Assert.True(Has(strips, 549, y + 1, 1, ht - 2), "right");
    }

    [Fact]
    public void ARowBorder_CanBeASeparatorAfterEveryFifthRow()
    {
        var h = Grid(g => g.Style.RowStyleResolver = item =>
            int.Parse(((RenderHarness.Person)item).Name[1..]) % 5 == 4
                ? new KumikoRowStyle { BorderColor = Red, BorderWidth = 2, BorderSides = KumikoBorderSides.Bottom }
                : null);

        var strips = Strips(h.Render(), Red);

        Assert.Equal(2, strips.Count);
        Assert.True(Has(strips, 0, h.RowTop(4) + h.Style.RowHeight - 2, 550, 2));
        Assert.True(Has(strips, 0, h.RowTop(9) + h.Style.RowHeight - 2, 550, 2));
    }

    [Fact]
    public void ARowBorder_LeftAccentBar_OnlyAtTheRowsOuterEnd_WithFrozenPanes()
    {
        var h = Grid(g =>
        {
            g.Column("Name").FreezeMode = ColumnFreezeMode.Left;
            g.Column("Salary").FreezeMode = ColumnFreezeMode.Right;
            g.Style.RowStyleResolver = item =>
                ((RenderHarness.Person)item).Name == "P01"
                    ? new KumikoRowStyle { BorderColor = Red, BorderWidth = 3, BorderSides = KumikoBorderSides.Left | KumikoBorderSides.Right }
                    : null;
        });

        var strips = Strips(h.Render(), Red);

        // The left bar is on the frozen-left pane's first column, the right bar on the right pane's last column; the
        // scrolling pane in between draws neither
        Assert.Equal(2, strips.Count);
        Assert.Contains(strips, s => Near(s.Rect.X, 0) && Near(s.Rect.Width, 3));
        Assert.Contains(strips, s => Near(s.Rect.Right, 600) && Near(s.Rect.Width, 3));
    }

    [Fact]
    public void ARowBorder_OnAFrozenRow_IsDrawnOverItsGridLine()
    {
        var h = Grid(g =>
        {
            g.Source.FrozenRowCount = 1;
            g.Style.RowStyleResolver = item =>
                ((RenderHarness.Person)item).Name == "P00" ? new KumikoRowStyle { BorderColor = Red, BorderSides = KumikoBorderSides.Bottom } : null;
        });

        var ctx = h.Render();

        var strip = Assert.Single(Strips(ctx, Red));
        Assert.Equal(550, strip.Rect.Width, 2);
        int lastLineBefore = ctx.Ops.Take(strip.Index).ToList().FindLastIndex(o => o.Kind == DrawOpKind.Line && o.Color == h.Style.GridLineColor);
        Assert.True(lastLineBefore >= 0 && strip.Index > lastLineBefore);
    }

    // ── Header borders ──

    [Fact]
    public void AHeaderStyleBorder_OutlinesTheHeaderCell()
    {
        var h = Grid(g => g.Column("Age").HeaderCellStyle = new KumikoCellStyle { BorderColor = Red, BorderSides = KumikoBorderSides.Bottom | KumikoBorderSides.Left, BorderWidth = 2 });

        var strips = Strips(h.Render(), Red);

        Assert.Equal(2, strips.Count);
        Assert.True(Has(strips, 150, h.Style.HeaderHeight - 2, 100, 2));
        Assert.Contains(strips, s => Near(s.Rect.X, 150) && Near(s.Rect.Width, 2));
    }

    // ── The style types ──

    [Fact]
    public void HasOverrides_CountsTheBorderMembers()
    {
        Assert.False(new KumikoCellStyle().HasOverrides);
        Assert.True(new KumikoCellStyle { BorderColor = Red }.HasOverrides);
        Assert.True(new KumikoCellStyle { BorderWidth = 2 }.HasOverrides);
        Assert.True(new KumikoCellStyle { BorderSides = KumikoBorderSides.Top }.HasOverrides);
        Assert.False(new KumikoRowStyle().HasOverrides);
        Assert.True(new KumikoRowStyle { BorderColor = Red }.HasOverrides);
        Assert.True(new KumikoRowStyle { BorderWidth = 2 }.HasOverrides);
        Assert.True(new KumikoRowStyle { BorderSides = KumikoBorderSides.Top }.HasOverrides);
    }

    [Fact]
    public void Merge_TakesTheBorderMembersFromThePrimaryFirst()
    {
        var primary = new KumikoCellStyle { BorderColor = Red, BorderSides = KumikoBorderSides.Top };
        var fallback = new KumikoCellStyle { BorderColor = Blue, BorderWidth = 4, BorderSides = KumikoBorderSides.All };

        var merged = KumikoCellStyle.Merge(primary, fallback)!;

        Assert.Equal(Red, merged.BorderColor);
        Assert.Equal(4f, merged.BorderWidth);
        Assert.Equal(KumikoBorderSides.Top, merged.BorderSides);
    }

    [Fact]
    public void BorderSides_ParsesAsFlags()
    {
        Assert.Equal(KumikoBorderSides.Left | KumikoBorderSides.Bottom, Enum.Parse<KumikoBorderSides>("Left,Bottom"));
        Assert.Equal(KumikoBorderSides.All, KumikoBorderSides.Left | KumikoBorderSides.Top | KumikoBorderSides.Right | KumikoBorderSides.Bottom);
    }

    [Fact]
    public void TheColumnsOwnStyle_IsNeverWrittenInto()
    {
        var columnStyle = new KumikoCellStyle { BorderColor = Blue };
        var h = Grid(g =>
        {
            g.Column("Age").CellStyle = columnStyle;
            g.Style.CellStyleResolver = (_, col) => col.PropertyName == "Age" ? new KumikoCellStyle { BorderColor = Red, BorderWidth = 2 } : null;
        });

        h.Render();

        Assert.Equal(Blue, columnStyle.BorderColor);
        Assert.Null(columnStyle.BorderWidth);
    }
}
