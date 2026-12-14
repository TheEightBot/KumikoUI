using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>Wrapped column headers and a header row that grows to fit them (#379).</summary>
/// <remarks>
/// The recording context draws 8 px per character, 14 px per line, 16 px from line to line. A header has 8 px of padding
/// and, when the column sorts and filters, keeps 26 px for the glyphs: a 120 px column has 78 px (9 characters) for text.
/// </remarks>
public class HeaderTextWrapTests
{
    private const string Long = "Expected delivery date"; // Expected / delivery / date

    private static InputGrid NewGrid(Action<InputGrid>? configure = null, float width = 600) =>
        new(viewportWidth: width, configure: g =>
        {
            g.Name.Header = Long;
            g.Style.HeaderTextWrap = KumikoTextWrap.Word;
            configure?.Invoke(g);
        });

    private static List<DrawOp> HeaderLines(InputGrid grid, float bottom = 200) =>
        grid.RenderRecorded().Texts.Where(t => t.Rect.X < 120 && t.Rect.Y < bottom && Long.Contains((t.Text ?? "").TrimEnd('…').Trim()) && t.Text!.Length > 2).ToList();

    private static float HeaderBottom(InputGrid grid) => KumikoGridGeometry.Compute(grid.Style, grid.Source).ViewportHeaderBottom;

    private static float LineBottom(DrawOp op) => op.Rect.Y + 14;

    [Fact]
    public void Off_AHeaderIsOneLine_AsBefore()
    {
        var grid = NewGrid(g => g.Style.HeaderTextWrap = KumikoTextWrap.None);
        var line = Assert.Single(HeaderLines(grid));
        Assert.Equal((Long, new KumikoRect(8, 0, 120 - 16 - 14, 40)), (line.Text, line.Rect));
    }

    [Fact]
    public void AWrappedHeader_ShowsHeaderMaxLines_CenteredInTheRow_AndCutsTheRest()
    {
        var lines = HeaderLines(NewGrid());
        Assert.Equal(2, lines.Count);
        Assert.Equal("Expected", lines[0].Text);
        Assert.EndsWith("…", lines[1].Text);
        Assert.Equal(5, lines[0].Rect.Y); // (40 - 30) / 2
        Assert.Equal(21, lines[1].Rect.Y);
    }

    [Fact]
    public void AColumnsOwnSetting_WinsOverTheStyles()
    {
        Assert.Single(HeaderLines(NewGrid(g => g.Name.HeaderTextWrap = KumikoTextWrap.None)));
        Assert.Equal(2, HeaderLines(NewGrid(g =>
        {
            g.Style.HeaderTextWrap = KumikoTextWrap.None;
            g.Name.HeaderTextWrap = KumikoTextWrap.Word;
        })).Count);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    [InlineData(3, 2)] // the 40 px row holds two lines
    public void WithoutAutoHeaderHeight_TheRowKeepsItsHeight(int maxLines, int shown)
    {
        var grid = NewGrid(g => g.Style.HeaderMaxLines = maxLines);
        Assert.Equal(shown, HeaderLines(grid).Count);
        Assert.Equal(40, HeaderBottom(grid));
    }

    [Theory]
    [InlineData(1, 40)] // 14 + 16 is less than the 40 of HeaderHeight
    [InlineData(2, 46)] // 30 + 16
    [InlineData(3, 62)]
    [InlineData(9, 62)] // three lines are enough
    public void AutoHeaderHeight_FitsTheTallestHeader_UpToHeaderMaxLines(int maxLines, float height)
    {
        var grid = NewGrid(g => { g.Style.AutoHeaderHeight = true; g.Style.HeaderMaxLines = maxLines; });
        Assert.Equal(height, HeaderBottom(grid));
        Assert.Equal(Math.Min(maxLines, 3), HeaderLines(grid).Count);
        Assert.Equal(HitRegion.HeaderCell, grid.Hit(40, height - 4).Region);
        Assert.Equal((HitRegion.Cell, 0), (grid.Hit(40, height + 4).Region, grid.Hit(40, height + 4).RowIndex));
        Assert.Equal(height + 30 * 36, grid.Scroll.ContentHeight);
    }

    [Fact]
    public void AutoHeaderHeight_ShrinksBack_WhenTheColumnGetsWider_OrIsHidden_OrTheSettingGoesOff()
    {
        var grid = NewGrid(g => { g.Style.AutoHeaderHeight = true; g.Style.HeaderMaxLines = 3; });
        grid.Name.Width = 300;
        grid.Render();
        Assert.Equal(40, HeaderBottom(grid));
        grid.Name.Width = 120;
        grid.Render();
        Assert.Equal(62, HeaderBottom(grid));
        grid.Name.IsVisible = false;
        grid.Render();
        Assert.Equal(40, HeaderBottom(grid));
        grid.Name.IsVisible = true;
        grid.Render();
        Assert.Equal(62, HeaderBottom(grid));
        grid.Style.AutoHeaderHeight = false;
        Assert.Equal(40, HeaderBottom(grid));
    }

    [Fact]
    public void AutoHeaderHeight_FollowsAChangedText_AndFont()
    {
        var grid = NewGrid(g => g.Style.AutoHeaderHeight = true);
        grid.Name.Header = "Due";
        grid.Render();
        Assert.Equal(40, HeaderBottom(grid));
        grid.Name.Header = Long;
        grid.Name.HeaderCellStyle = new KumikoCellStyle { Padding = 12 };
        grid.Render();
        Assert.Equal(30 + 24, HeaderBottom(grid));
    }

    [Fact]
    public void Sorting_DoesNotChangeTheHeight()
    {
        // "Expected d" needs 80 px: the arrow's room decides how many lines there are, so it is always left out
        var grid = NewGrid(g => { g.Style.AutoHeaderHeight = true; g.Name.Header = "Quantity on hand"; g.Name.Width = 130; });
        float before = HeaderBottom(grid);
        grid.Tap(40, 20);
        grid.Render();
        Assert.Equal(KumikoSortDirection.Ascending, grid.Name.SortDirection);
        Assert.Equal(before, HeaderBottom(grid));
    }

    [Fact]
    public void AutoHeaderHeight_FrozenPanesShareOneHeight_AndEverythingBelowFollows()
    {
        var grid = NewGrid(g =>
        {
            g.Style.AutoHeaderHeight = true;
            g.Style.HeaderMaxLines = 3;
            g.Style.ShowFilterRow = true;
            g.Name.FreezeMode = ColumnFreezeMode.Right;
            g.Age.FreezeMode = ColumnFreezeMode.Left;
            g.Source.AddGroupDescription(new GroupDescription("City"));
        });
        var bands = KumikoGridGeometry.Compute(grid.Style, grid.Source);
        Assert.Equal(40, bands.GroupPanelHeight);
        Assert.Equal(62, bands.ColumnHeaderBottom);
        var backgrounds = grid.RenderRecorded().Fills.Where(f => f.Rect.Y == 40 && f.Rect.Height == 62).ToList();
        Assert.Equal(3, backgrounds.Count); // one header background per pane
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(40, 40 + 62 + 4).Region);
    }

    [Fact]
    public void Glyphs_StayInTheMiddleOfATallerHeader()
    {
        var grid = NewGrid(g => { g.Style.AutoHeaderHeight = true; g.Style.HeaderMaxLines = 3; });
        var icons = new IconRecorder();
        grid.Style.IconProvider = icons;
        grid.Name.SortDirection = KumikoSortDirection.Ascending;
        grid.Render();
        Assert.Equal(31, icons.Drawn.First(i => i.Icon == KumikoIcon.SortAscending).Bounds.Center().Y);
        Assert.All(icons.Drawn.Where(i => i.Icon == KumikoIcon.Filter), i => Assert.Equal(31, i.Bounds.Center().Y));
        // and a press on the icon where it is drawn opens the filter
        var icon = icons.Drawn.First(i => i.Icon == KumikoIcon.Filter).Bounds;
        Assert.Equal(HitRegion.HeaderFilterIcon, grid.Hit(icon.X + 2, 31).Region);
    }

    [Fact]
    public void Bands_AColumnWithoutABand_HasTheirRowsForItsText()
    {
        var grid = NewGrid(g =>
        {
            g.Style.AutoHeaderHeight = true;
            g.Style.HeaderMaxLines = 3;
            g.City.BandKey = "place";
            g.Source.SetColumnBands([new KumikoColumnBand { Key = "place", Header = "Place" }]);
        });
        // 62 of header text in 32 of band and 40 of header
        Assert.Equal(72, HeaderBottom(grid));
        grid.Name.BandKey = "place";
        grid.Render();
        Assert.Equal(32 + 62, HeaderBottom(grid));
    }

    [Fact]
    public void TheDragGhost_ShowsTheWrappedHeader()
    {
        var grid = NewGrid(g => { g.Style.AutoHeaderHeight = true; g.Style.HeaderMaxLines = 3; });
        var ctx = new RecordingDrawingContext();
        grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, 0, 200f, editSession: null);
        Assert.Contains(ctx.Texts, t => t.Text == "delivery" && t.Rect.X >= 200 && t.Rect.X < 320);
    }

    // ── Column widths ──

    [Fact]
    public void AutoFit_MakesTheColumnAsNarrowAsItsLinesAllow_AndCutsNothing()
    {
        var grid = NewGrid(g => g.Style.AutoHeaderHeight = true);
        // Two lines: "Expected" / "delivery date" (13 characters)
        float two = new KumikoLayoutEngine().MeasureHeaderFitWidth(grid.Name, new RecordingDrawingContext(), grid.Style);
        Assert.Equal(13 * 8 + 46, two);
        grid.Style.HeaderMaxLines = 3;
        Assert.Equal(8 * 8 + 46, new KumikoLayoutEngine().MeasureHeaderFitWidth(grid.Name, new RecordingDrawingContext(), grid.Style));
        grid.Style.HeaderTextWrap = KumikoTextWrap.None;
        Assert.Equal(22 * 8 + 46, new KumikoLayoutEngine().MeasureHeaderFitWidth(grid.Name, new RecordingDrawingContext(), grid.Style));
    }

    [Fact]
    public void AutoFit_WithAFixedHeaderHeight_CountsOnlyTheLinesThatFitIt()
    {
        var grid = NewGrid(g => { g.Style.HeaderMaxLines = 3; g.Style.HeaderHeight = 20; });
        Assert.Equal(22 * 8 + 46, new KumikoLayoutEngine().MeasureHeaderFitWidth(grid.Name, new RecordingDrawingContext(), grid.Style));
    }

    [Fact]
    public void AColumnWithoutAWidth_KeepsTheDefaultWidth_WhenItsWrappedHeaderFits()
    {
        var column = new KumikoColumn { Header = Long, PropertyName = "Name", HeaderTextWrap = KumikoTextWrap.Word };
        var grid = NewGrid(g => { g.Style.HeaderMaxLines = 3; g.Style.AutoHeaderHeight = true; g.Source.SetColumns([column]); });
        Assert.Equal(8 * 8 + 46, column.HeaderFitWidth); // the longest word; one line would need 222
        Assert.Equal(KumikoColumn.DefaultWidth, column.Width);
        Assert.Equal(62, HeaderBottom(grid));
    }

    private sealed class IconRecorder : IKumikoIconProvider
    {
        public List<(KumikoIcon Icon, KumikoRect Bounds)> Drawn { get; } = [];
        public void DrawIcon(IDrawingContext ctx, KumikoIcon icon, KumikoRect bounds, KumikoPaint paint) => Drawn.Add((icon, bounds));
    }
}

internal static class RectCenter
{
    public static KumikoPoint Center(this KumikoRect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
}
