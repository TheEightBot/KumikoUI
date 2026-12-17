using System.Reflection;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Theming;

/// <summary>A grid drawn at the system's text size and contrast (#367).</summary>
[Collection(nameof(RenderAllocationCollection))]
public class TextScalingTests
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
    }

    private static readonly PropertyInfo[] StyleProperties =
        typeof(KumikoStyle).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetSetMethod() != null).ToArray();

    private static (KumikoGridEngine Engine, FakeEngineHost Host, KumikoStyle Style) Create(int rows = 50)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name), Width = 150 },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Item.Age), Width = 100, ColumnType = KumikoColumnType.Numeric },
        });
        source.SetItems(Enumerable.Range(0, rows).Select(i => new Item { Name = $"N{i:D2}", Age = 20 + i }).ToList());
        var engine = new KumikoGridEngine(source);
        var style = new KumikoStyle();
        engine.Style = style;
        var host = new FakeEngineHost(engine);
        host.Attach();
        host.Paint();
        return (engine, host, style);
    }

    // ── Contrast ──

    [Theory]
    [InlineData(false, false, true, KumikoThemeMode.Light)]
    [InlineData(true, false, true, KumikoThemeMode.Dark)]
    [InlineData(false, true, true, KumikoThemeMode.HighContrast)]
    [InlineData(true, true, true, KumikoThemeMode.HighContrast)]
    [InlineData(true, true, false, KumikoThemeMode.Dark)]
    [InlineData(false, true, false, KumikoThemeMode.Light)]
    public void SystemTheme_IsHighContrast_OnlyWhenAskedForAndFollowed(bool dark, bool contrast, bool follow, KumikoThemeMode expected) =>
        Assert.Equal(expected, KumikoAppearance.SystemTheme(dark, contrast, follow));

    [Fact]
    public void Contrast_SwitchesWhileFollowing_AndLeavesAnExplicitThemeAlone()
    {
        var a = new KumikoAppearance();
        Assert.Equal(KumikoThemeMode.HighContrast, a.SystemThemeChanged(KumikoAppearance.SystemTheme(true, true, true)));
        Assert.Equal(KumikoThemeMode.Dark, a.SystemThemeChanged(KumikoAppearance.SystemTheme(true, false, true)));

        a.ThemeAssigned(KumikoThemeMode.Light);
        Assert.Null(a.SystemThemeChanged(KumikoAppearance.SystemTheme(true, true, true)));
    }

    // ── CreateScaled ──

    [Fact]
    public void CreateScaled_MultipliesEveryFont()
    {
        var style = new KumikoStyle { LoadMoreFont = new("Default", 10), EmptyViewFont = new("Default", 12), PagerFont = new("Default", 11) };
        var scaled = style.CreateScaled(1.5f);

        var fonts = StyleProperties.Where(p => p.PropertyType == typeof(KumikoFont) || p.PropertyType == typeof(KumikoFont?)).ToList();
        Assert.True(fonts.Count >= 12);
        foreach (var p in fonts)
        {
            var font = (KumikoFont)p.GetValue(style)!;
            Assert.Equal(font with { Size = font.Size * 1.5f }, (KumikoFont)p.GetValue(scaled)!);
        }
    }

    [Fact]
    public void CreateScaled_MultipliesTheHeights_AndKeepsTheRest()
    {
        var style = new KumikoStyle { MinRowHeight = 20, MaxRowHeight = 100, LoadMoreRowHeight = 30 };
        var scaled = style.CreateScaled(2f);

        string[] heights =
        {
            nameof(KumikoStyle.RowHeight), nameof(KumikoStyle.MinRowHeight), nameof(KumikoStyle.MaxRowHeight),
            nameof(KumikoStyle.HeaderHeight), nameof(KumikoStyle.SummaryRowHeight), nameof(KumikoStyle.GroupPanelHeight),
            nameof(KumikoStyle.LoadMoreRowHeight), nameof(KumikoStyle.GroupChevronSize), nameof(KumikoStyle.GroupIndentWidth),
            nameof(KumikoStyle.BandHeaderHeight), nameof(KumikoStyle.FilterRowHeight), nameof(KumikoStyle.FilterPanelHeight),
            nameof(KumikoStyle.PagerHeight), nameof(KumikoStyle.TooltipMaxWidth),
        };
        foreach (var p in StyleProperties)
        {
            if (p.PropertyType == typeof(KumikoFont) || p.PropertyType == typeof(KumikoFont?)) continue;
            if (heights.Contains(p.Name)) Assert.Equal((float)p.GetValue(style)! * 2, (float)p.GetValue(scaled)!);
            else Assert.Equal(p.GetValue(style), p.GetValue(scaled));
        }
    }

    [Fact]
    public void CreateScaled_DoesNotChangeTheSource_AndTheCopyIsIndependent()
    {
        var style = new KumikoStyle();
        var before = StyleProperties.Select(p => p.GetValue(style)).ToList();
        int version = style.Version;

        var scaled = style.CreateScaled(2f);
        scaled.RowHeight = 11;

        Assert.Equal(before, StyleProperties.Select(p => p.GetValue(style)));
        Assert.Equal(version, style.Version);
        Assert.Equal(1f, style.TextScale);
    }

    [Fact]
    public void CreateScaled_OfAScaledStyle_Multiplies_AndAnUnsetLoadMoreHeightStaysUnset()
    {
        var twice = new KumikoStyle().CreateScaled(2f).CreateScaled(1.5f);

        Assert.Equal(3f, twice.TextScale);
        Assert.Equal(new KumikoStyle().RowHeight * 3, twice.RowHeight);
        Assert.True(float.IsNaN(twice.LoadMoreRowHeight));
        Assert.Null(twice.MinRowHeight);
        Assert.Null(twice.LoadMoreFont);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void CreateScaled_RejectsAnUnusableFactor(float scale) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoStyle().CreateScaled(scale));

    [Fact]
    public void CreateScaled_AsksAResolverWithUnscaledHeights_AndScalesItsAnswer()
    {
        var seen = 0f;
        var style = new KumikoStyle { RowHeight = 30 };
        style.RowHeightResolver = (in KumikoRowHeightContext row) => { seen = row.DefaultHeight; return row.DefaultHeight + 10; };
        var resolver = style.CreateScaled(2f).RowHeightResolver!;

        Assert.Equal(80f, resolver(new KumikoRowHeightContext(new object(), 0, KumikoRowHeightMode.Fixed, 60, null)));
        Assert.Equal(30f, seen);

        style.RowHeightResolver = (in KumikoRowHeightContext _) => null;
        Assert.Null(style.CreateScaled(2f).RowHeightResolver!(new KumikoRowHeightContext(new object(), 0, KumikoRowHeightMode.Fixed, 60, null)));

        style.RowHeightResolver = (in KumikoRowHeightContext row) => row.MeasureContentHeight();
        Assert.Equal(90f, style.CreateScaled(2f).RowHeightResolver!(
            new KumikoRowHeightContext(new object(), 0, KumikoRowHeightMode.Fixed, 60, new FixedMeasurer(90))));
    }

    private sealed class FixedMeasurer(float height) : IRowContentMeasurer
    {
        public float MeasureContentHeight(int row, object item) => height;
    }

    // ── The scale of a grid ──

    [Theory]
    [InlineData(1.0, 1.0, 1.0)]
    [InlineData(1.5, 2.0, 3.0)]
    [InlineData(2.0, 2.0, 3.0)] // clamped
    [InlineData(0.5, 0.5, 0.5)]
    [InlineData(double.NaN, 1.2, 1.2)]
    [InlineData(1.2, double.NaN, 1.2)]
    [InlineData(0, -1, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0, 1.0)]
    public void Scale_IsTheProduct_WithinTheLimits(double system, double app, double expected)
    {
        var scaler = new KumikoTextScaler();
        scaler.SetScale(system, app);
        Assert.Equal(expected, scaler.Scale, 6);
    }

    [Fact]
    public void AtScaleOne_TheAppsOwnStyleIsDrawn()
    {
        var (engine, _, style) = Create();
        Assert.Same(style, engine.Style);
        Assert.False(engine.SetTextScale(1, 1));

        Assert.True(engine.SetTextScale(2, 1));
        Assert.NotSame(style, engine.Style);
        Assert.Same(engine.Style, engine.EditSession.Style);
        Assert.Same(style, engine.AppStyle);

        Assert.True(engine.SetTextScale(1, 1));
        Assert.Same(style, engine.Style);
        Assert.Same(style, engine.EditSession.Style);
    }

    [Fact]
    public void Scale_DrawsLargerRowsAndText_WithoutTouchingTheAppsStyle()
    {
        var (engine, host, style) = Create();
        float row = style.RowHeight, font = style.CellFont.Size;
        int invalidations = host.Invalidations;

        engine.SetTextScale(2, 1);
        var ctx = host.Paint();

        Assert.True(host.Invalidations > invalidations);
        Assert.Equal(font * 2, ctx.TextsEqual("N01").First().Font!.Value.Size);
        Assert.Equal((row, font), (style.RowHeight, style.CellFont.Size));
        host.Pointer(InputAction.Pressed, 50, engine.Style.HeaderHeight + row * 2 * 1.5f);
        host.Pointer(InputAction.Released, 50, engine.Style.HeaderHeight + row * 2 * 1.5f);
        Assert.Equal(1, engine.Selection.CurrentCell.Row);
    }

    [Fact]
    public void Scale_FollowsChangesToTheAppsStyle_AndANewStyle()
    {
        var (engine, host, style) = Create();
        engine.SetTextScale(2, 1);
        var scaled = engine.Style;
        Assert.Same(scaled, engine.Style); // made once

        style.RowHeight = 50;
        Assert.Equal(100, engine.Style.RowHeight);

        engine.Style = new KumikoStyle { RowHeight = 20 };
        Assert.Equal(40, engine.Style.RowHeight);

        // What a host read back and assigns again is not scaled twice.
        engine.Style = engine.Style;
        Assert.Equal(40, engine.Style.RowHeight);
        host.Paint();
    }

    [Fact]
    public void Scale_KeepsTheResolverInstance_WhileItAndTheScaleStay()
    {
        var (engine, _, style) = Create();
        style.RowHeightResolver = (in KumikoRowHeightContext row) => row.DefaultHeight * 2;
        engine.SetTextScale(2, 1);
        var first = engine.Style.RowHeightResolver;

        style.AccentColor = new KumikoColor(1, 2, 3);
        Assert.Same(first, engine.Style.RowHeightResolver);
        engine.SetTextScale(1.5, 1);
        Assert.NotSame(first, engine.Style.RowHeightResolver);
    }

    [Fact]
    public void Scale_KeepsThePlace_AndTheCurrentCellInView()
    {
        var (engine, host, style) = Create(rows: 200);
        engine.Selection.CurrentCell = new CellPosition(105, 0);
        engine.Scroll.ScrollTo(0, 100 * style.RowHeight);
        host.Paint();

        foreach (double scale in new[] { 2, 3, 1.25, 1 })
        {
            engine.SetTextScale(scale, 1);
            host.Paint();
            float y = KumikoScroller.GetRowY(engine.Source, engine.Style, engine.Scroll, 105);
            Assert.InRange(y, engine.Style.HeaderHeight - 1, engine.Scroll.ViewportHeight - engine.Style.RowHeight + 1);
        }
    }

    [Fact]
    public void Scale_LeavesACurrentCellOutOfView_WhereItIs()
    {
        var (engine, host, style) = Create(rows: 200);
        engine.Selection.CurrentCell = new CellPosition(0, 0);
        engine.Scroll.ScrollTo(0, 100 * style.RowHeight);
        host.Paint();

        engine.SetTextScale(2, 1);

        Assert.Equal(200 * style.RowHeight, engine.Scroll.OffsetY, 1);
    }

    [Fact]
    public void Scale_AppliesToTheFontsOfColumnAndHeaderStyles_Once()
    {
        var (engine, host, _) = Create();
        engine.Source.Columns[0].CellStyle = new KumikoCellStyle { Font = new KumikoFont("Default", 10) };
        engine.Source.Columns[0].HeaderCellStyle = new KumikoCellStyle { Font = new KumikoFont("Default", 9) };
        engine.SetTextScale(2, 1);

        var ctx = host.Paint();

        Assert.Equal(20, ctx.TextsEqual("N00").First().Font!.Value.Size);
        Assert.Equal(18, ctx.TextsEqual("Name").First().Font!.Value.Size);
    }

    [Fact]
    public void Scale_AppliesToAnOpenEditor()
    {
        var (engine, host, style) = Create();
        engine.Source.Columns[0].CellStyle = new KumikoCellStyle { Font = new KumikoFont("Default", 10) };
        Assert.True(engine.EditSession.BeginEdit(0, 0, engine.Source.Columns[0], engine.Source, new KumikoRect(0, 40, 150, 36), null));
        var box = Assert.IsType<DrawnTextBox>(engine.EditSession.ActiveEditor);
        Assert.Equal(10, box.Font.Size);

        engine.SetTextScale(2, 1);
        host.Paint();

        Assert.Equal(20, box.Font.Size);
    }

    [Fact]
    public void ScaledFrames_AllocateNothing()
    {
        var (engine, _, _) = Create(rows: 200);
        engine.SetTextScale(1.5, 1);
        var ctx = new NoOpDrawingContext();
        for (int i = 0; i < 20; i++) engine.Render(ctx, 400, 600);

        long least = long.MaxValue;
        for (int attempt = 0; attempt < 3 && least > 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) engine.Render(ctx, 400, 600);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(0, least);
    }

    // ── Popups ──

    [Fact]
    public void Popups_GrowWithTheText_AndTwoThemesDoNotAddUp()
    {
        var source = new KumikoSource();
        var column = new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name) };
        source.SetColumns(new[] { column });
        source.SetItems(new List<Item> { new() { Name = "A" }, new() { Name = "B" } });
        var style = new KumikoStyle().CreateScaled(2f);

        var filter = new DrawnFilterPopup(column, source);
        var plain = filter.Bounds;
        filter.ApplyTheme(new KumikoStyle());
        Assert.Equal(plain, filter.Bounds);
        filter.ApplyTheme(style);
        filter.ApplyTheme(style);
        Assert.Equal(22, filter.SmallFont.Size);
        Assert.Equal(plain.Width * 2, filter.Bounds.Width);
        Assert.True(filter.Bounds.Height > plain.Height * 1.5f);

        var menu = new DrawnMenu { ItemHeight = 44 };
        menu.ApplyTheme(style);
        menu.ApplyTheme(style);
        Assert.Equal(88, menu.ItemHeight);

        var combo = new DrawnComboBox();
        combo.ApplyTheme(style);
        Assert.Equal(56, combo.ItemHeight);

        var chooser = new DrawnColumnChooser(source);
        float width = chooser.Bounds.Width;
        chooser.ApplyTheme(new KumikoStyle());
        Assert.Equal(width, chooser.Bounds.Width);
        chooser.ApplyTheme(style);
        Assert.Equal(width * 2, chooser.Bounds.Width);
    }

    [Fact]
    public void FilterPopup_OnASmallGrid_GrowsOnlyAsFarAsItFits()
    {
        var grid = new InputGrid(viewportWidth: 300, viewportHeight: 900);
        var style = grid.Style.CreateScaled(3f);
        var popup = new DrawnFilterPopup(grid.Name, grid.Source);
        popup.MaxTextScale = PopupLayout.MaxScale(popup.Bounds, 300, 900);

        popup.ApplyTheme(style);

        Assert.Equal(300, popup.Bounds.Width, 1);
        Assert.Equal(1f, PopupLayout.MaxScale(popup.Bounds, 0, 0));
    }

    [Fact]
    public void FilterPopup_ScaledConditions_StayInsideThePopup()
    {
        var grid = new InputGrid();
        var popup = new DrawnFilterPopup(grid.Age, grid.Source);
        popup.ApplyTheme(new KumikoStyle().CreateScaled(2f));
        popup.Mode = KumikoFilterPopupMode.Conditions;

        var ctx = new RecordingDrawingContext();
        popup.OnDraw(ctx);

        Assert.Equal(0, ctx.SaveDepth);
        Assert.All(ctx.Texts, t => Assert.Equal(22, t.Font!.Value.Size));
    }
}
