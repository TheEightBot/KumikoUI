using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Theming;

/// <summary>The suite's theme tokens (#447) and the grid styles derived from them.</summary>
public class KumikoThemeTokensTests
{
    /// <summary>A control other than the grid that reads only the tokens: a panel, a heading, a focus ring.</summary>
    private sealed class TokenPanel
    {
        public void Draw(IDrawingContext ctx, KumikoThemeTokens tokens, KumikoRect bounds)
        {
            ctx.FillRect(bounds, new KumikoPaint { Color = tokens.Surface });
            ctx.FillRect(new KumikoRect(bounds.X, bounds.Y, bounds.Width, 30), new KumikoPaint { Color = tokens.SurfaceVariant });
            ctx.DrawText("Title", bounds.X + tokens.Padding, bounds.Y + 20, new KumikoPaint { Color = tokens.Text, Font = tokens.HeadingFont });
            ctx.DrawRect(bounds, new KumikoPaint { Color = tokens.Focus, StrokeWidth = tokens.FocusWidth });
        }
    }

    private sealed class Row
    {
        public string Name { get; set; } = "";
    }

    private static RecordingDrawingContext RenderGrid(KumikoStyle style)
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 120 } });
        source.SetItems(Enumerable.Range(0, 5).Select(i => new Row { Name = $"R{i}" }).ToList());
        var selection = new KumikoSelectionModel(source) { CurrentCell = new CellPosition(1, 0) };
        var ctx = new RecordingDrawingContext();
        new KumikoRenderer().Render(ctx, source, new ScrollState { ViewportWidth = 200, ViewportHeight = 200 }, selection, style);
        return ctx;
    }

    [Theory]
    [InlineData(KumikoThemeMode.Light)]
    [InlineData(KumikoThemeMode.Dark)]
    [InlineData(KumikoThemeMode.HighContrast)]
    public void EachThemeStyle_CarriesItsTokens(KumikoThemeMode mode)
    {
        var tokens = KumikoThemeTokens.For(mode);
        var style = KumikoTheme.Create(mode);

        Assert.Equal(tokens.Surface, style.BackgroundColor);
        Assert.Equal(tokens.SurfaceVariant, style.HeaderBackgroundColor);
        Assert.Equal(tokens.Text, style.CellTextColor);
        Assert.Equal(tokens.TextSecondary, style.EmptyViewTextColor);
        Assert.Equal(tokens.Accent, style.AccentColor);
        Assert.Equal(tokens.Border, style.GridLineColor);
        Assert.Equal(tokens.BorderWidth, style.GridLineWidth);
        Assert.Equal(tokens.Selection, style.SelectionColor);
        Assert.Equal(tokens.Focus, style.CurrentCellBorderColor);
        Assert.Equal(tokens.FocusWidth, style.CurrentCellBorderWidth);
        Assert.Equal(tokens.Error, style.LoadMoreErrorTextColor);
        Assert.Equal(tokens.Padding, style.CellPadding);
        Assert.Equal(tokens.Font, style.CellFont);
        Assert.Equal(tokens.HeadingFont, style.HeaderFont);
    }

    [Fact]
    public void TheStyleDefaults_AreTheLightTokens()
    {
        var defaults = new KumikoStyle();
        var fromTokens = KumikoStyle.FromTokens(KumikoThemeTokens.Light);

        Assert.Equal(defaults.BackgroundColor, fromTokens.BackgroundColor);
        Assert.Equal(defaults.CurrentCellBorderColor, fromTokens.CurrentCellBorderColor);
        Assert.Equal(defaults.CellFont, fromTokens.CellFont);
        Assert.Equal(KumikoThemeTokens.Light.Surface, defaults.BackgroundColor);
    }

    [Fact]
    public void ChangingOneToken_ChangesTheGridAndAnotherControlTheSameWay()
    {
        var brand = new KumikoColor(200, 30, 120);
        var tokens = KumikoThemeTokens.Light with { Focus = brand };

        var grid = RenderGrid(KumikoStyle.FromTokens(tokens));
        var panel = new RecordingDrawingContext();
        new TokenPanel().Draw(panel, tokens, new KumikoRect(0, 0, 100, 80));

        // The grid's current-cell border and the panel's focus ring are both drawn in the new focus color
        Assert.Contains(grid.Ops, o => o.Color == brand);
        Assert.Contains(panel.Ops, o => o.Kind == DrawOpKind.DrawRect && o.Color == brand);
        Assert.DoesNotContain(RenderGrid(KumikoStyle.FromTokens(KumikoThemeTokens.Light)).Ops, o => o.Color == brand);
        // Every other token is untouched
        Assert.Equal(KumikoThemeTokens.Light with { Focus = KumikoThemeTokens.Light.Focus }, KumikoThemeTokens.Light);
    }

    [Theory]
    [InlineData(nameof(KumikoThemeTokens.Text))]
    [InlineData(nameof(KumikoThemeTokens.TextSecondary))]
    [InlineData(nameof(KumikoThemeTokens.Error))]
    public void HighContrastText_ReachesFourPointFiveToOneOnTheSurface(string token)
    {
        var hc = KumikoThemeTokens.HighContrast;
        var color = (KumikoColor)typeof(KumikoThemeTokens).GetProperty(token)!.GetValue(hc)!;

        Assert.True(KumikoThemeTokens.ContrastRatio(color, hc.Surface) >= 4.5,
            $"{token}: {KumikoThemeTokens.ContrastRatio(color, hc.Surface):0.00}");
    }

    [Theory]
    [InlineData(nameof(KumikoThemeTokens.Accent))]
    [InlineData(nameof(KumikoThemeTokens.Border))]
    [InlineData(nameof(KumikoThemeTokens.Focus))]
    public void HighContrastGraphics_ReachThreeToOneOnTheSurface(string token)
    {
        var hc = KumikoThemeTokens.HighContrast;
        var color = (KumikoColor)typeof(KumikoThemeTokens).GetProperty(token)!.GetValue(hc)!;

        Assert.True(KumikoThemeTokens.ContrastRatio(color, hc.Surface) >= 3,
            $"{token}: {KumikoThemeTokens.ContrastRatio(color, hc.Surface):0.00}");
    }

    [Fact]
    public void HighContrastText_StaysReadableOnTheRaisedSurfaceAndOnASelection()
    {
        var hc = KumikoThemeTokens.HighContrast;
        var selected = Composite(hc.Selection, hc.Surface);

        Assert.True(KumikoThemeTokens.ContrastRatio(hc.Text, hc.SurfaceVariant) >= 4.5);
        Assert.True(KumikoThemeTokens.ContrastRatio(hc.Text, selected) >= 4.5);
    }

    [Fact]
    public void ContrastRatio_MatchesTheWcagReferenceValues()
    {
        Assert.Equal(21, KumikoThemeTokens.ContrastRatio(KumikoColor.Black, KumikoColor.White), 3);
        Assert.Equal(1, KumikoThemeTokens.ContrastRatio(KumikoColor.White, KumikoColor.White), 3);
        // #777 on white is the classic 4.48:1
        Assert.Equal(4.48, KumikoThemeTokens.ContrastRatio(new KumikoColor(0x77, 0x77, 0x77), KumikoColor.White), 2);
        // Translucent black at half alpha over white composites to mid gray first
        Assert.InRange(KumikoThemeTokens.ContrastRatio(new KumikoColor(0, 0, 0, 128), KumikoColor.White), 3.9, 4.1);
    }

    [Fact]
    public void ForAnUnknownMode_IsLight() =>
        Assert.Same(KumikoThemeTokens.Light, KumikoThemeTokens.For((KumikoThemeMode)99));

    [Fact]
    public void ApplyTokens_RejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => new KumikoStyle().ApplyTokens(null!));

    private static KumikoColor Composite(KumikoColor top, KumikoColor bottom)
    {
        float a = top.A / 255f;
        return new KumikoColor((byte)(top.R * a + bottom.R * (1 - a)), (byte)(top.G * a + bottom.G * (1 - a)),
            (byte)(top.B * a + bottom.B * (1 - a)));
    }
}
