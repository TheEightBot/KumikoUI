using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.RowDetails;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>The text scale (#367) on the parts added beside it: row heights, details panels, bands, the filter row, rule icons.</summary>
public class TextScaleWithNewerPartsTests
{
    /// <summary>The same grid drawn with a scaled copy of the style, as the engine does it.</summary>
    private sealed class Scaled
    {
        public InputGrid Grid { get; }
        public KumikoStyle Style { get; }

        public Scaled(float scale, Action<InputGrid>? configure = null)
        {
            Grid = new InputGrid(configure: configure);
            Style = Grid.Style.CreateScaled(scale);
            Render();
        }

        public RecordingDrawingContext Render()
        {
            var ctx = new RecordingDrawingContext();
            Grid.Renderer.Render(ctx, Grid.Source, Grid.Scroll, Grid.Selection, Style, editSession: Grid.Edit);
            return ctx;
        }

        public void Pointer(InputAction action, float x, float y) => Grid.Input.HandlePointer(
            new KumikoPointerEventArgs { X = x, Y = y, Action = action, Button = PointerButton.Primary, ClickCount = 1 },
            Grid.Scroll, Grid.Selection, Style, Grid.Source);
    }

    [Fact]
    public void AHeightSetForARow_IsMultiplied_AndKeptWithoutTheScale()
    {
        var s = new Scaled(2f, g => g.Style.AllowRowResize = true);
        var resized = new List<KumikoRowResizedEventArgs>();
        s.Grid.Input.RowResized += (_, e) => resized.Add(e);

        // Row 0 is 72 tall below the 80 px header; its edge goes 48 px further down
        s.Pointer(InputAction.Pressed, 50, 152);
        s.Pointer(InputAction.Moved, 50, 176);
        s.Render();
        s.Pointer(InputAction.Moved, 50, 200);
        s.Render();
        s.Pointer(InputAction.Released, 50, 200);
        s.Render();

        Assert.Equal(60f, s.Grid.Source.GetRowHeightOverride(s.Grid.Items[0])!.Value, 2);
        Assert.Equal(120f, s.Grid.Source.RowLayout.GetRowHeight(0, s.Style), 2);
        var e = Assert.Single(resized);
        Assert.Equal(36f, e.OldHeight, 2);
        Assert.Equal(60f, e.NewHeight, 2);

        // Drawn without the scale, the row has the height that was reported
        s.Grid.Render();
        Assert.Equal(60f, s.Grid.Source.RowLayout.GetRowHeight(0, s.Grid.Style), 2);
    }

    [Theory]
    [InlineData(KumikoRowDetailsHeightMode.Fixed, 240f)] // 120 at scale 2
    [InlineData(KumikoRowDetailsHeightMode.Auto, 160f)]  // measured 500, at most 80 at scale 2
    public void ADetailsPanel_GrowsWithTheText(KumikoRowDetailsHeightMode mode, float expected)
    {
        var s = new Scaled(2f, g =>
        {
            var details = g.Source.RowDetails;
            details.Renderer = new RowDetailsGridTests.ButtonPanel { HeightOf = _ => 500 };
            details.HeightMode = mode;
            details.MaxHeight = 80;
            details.SetExpanded(g.Items[0], true);
        });

        Assert.Equal(72f + expected, s.Grid.Source.RowLayout.GetRowHeight(0, s.Style), 2);
    }

    [Fact]
    public void TheFilterRowsButtons_AreWider_InDrawingAndHitTesting()
    {
        var cell = new KumikoRect(0, 0, 200, 60);
        var style = new KumikoStyle();
        var one = FilterRowCells.ClearRect(cell, true, style);
        var two = FilterRowCells.ClearRect(cell, true, style.CreateScaled(2f));

        Assert.Equal(one.Width * 2, two.Width);
        Assert.Equal(200f, two.Right);
    }

    [Fact]
    public void ABandsOwnFont_IsScaled()
    {
        var s = new Scaled(2f, g =>
        {
            g.Name.BandKey = g.Age.BandKey = "person";
            g.Source.SetColumnBands(new[]
            {
                new KumikoColumnBand { Key = "person", Header = "Person", HeaderCellStyle = new KumikoCellStyle { Font = new KumikoFont("Default", 10) } },
            });
        });

        Assert.Equal(20f, s.Render().SingleText("Person").Font!.Value.Size);
    }

    [Fact]
    public void ARulesIcon_GrowsWithTheText()
    {
        static float IconWidth(float scale)
        {
            var s = new Scaled(scale, g => g.Score.FormatRules.Add(new KumikoIconSetRule { IconSet = KumikoIconSet.Circles3, Minimum = 0, Maximum = 300 }));
            s.Grid.Scroll.OffsetX = 200;
            return s.Render().Ops.First(o => o.Kind == DrawOpKind.FillRoundRect && o.Rect.Width == o.Rect.Height).Rect.Width;
        }

        Assert.Equal(IconWidth(1f) * 2, IconWidth(2f), 2);
    }

    [Fact]
    public void ATooltipForCutText_CountsTheIconInFrontOfIt()
    {
        var g = new InputGrid(configure: x =>
        {
            x.Input.CellTooltipMode = KumikoTooltipMode.WhenTruncated;
            x.Name.Width = 3 * 8 + 2 * x.Style.CellPadding + 4; // "N01" fits with 4 pixels to spare
        });
        Assert.False(Hovered(g));

        g.Name.FormatRules.Add(new KumikoIconSetRule { Minimum = 0, Maximum = 10 });
        Assert.False(Hovered(g)); // a text has no level: no icon

        g.Age.Width = 2 * 8 + 2 * g.Style.CellPadding + 4;
        Assert.False(Hovered(g, g.Name.Width + 5));
        g.Age.FormatRules.Add(new KumikoIconSetRule { Minimum = 0, Maximum = 30 });
        Assert.True(Hovered(g, g.Name.Width + 5));
    }

    [Fact]
    public void ATooltipForACutHeader_CountsWrappedLines()
    {
        var g = new InputGrid(configure: x =>
        {
            x.Input.HeaderTooltipMode = KumikoTooltipMode.WhenTruncated;
            x.Name.Header = "First second";
            x.Name.AllowFiltering = false;
            x.Name.Width = 6 * 8 + 2 * x.Style.HeaderPadding + 2;
        });
        Assert.True(Hovered(g, 5, InputGrid.HeaderY));

        g.Style.HeaderTextWrap = KumikoTextWrap.Word; // two lines of 14 in a 40 pixel header
        Assert.False(Hovered(g, 5, InputGrid.HeaderY));

        g.Style.HeaderMaxLines = 1;
        Assert.True(Hovered(g, 5, InputGrid.HeaderY));
    }

    private static bool Hovered(InputGrid g, float x = 5, float? y = null)
    {
        g.Render();
        g.Hover(290, 250);
        g.Hover(x, y ?? g.RowY(1));
        g.Input.TooltipTimerElapsed();
        g.Render();
        return g.Input.Tooltip.IsVisible;
    }
}
