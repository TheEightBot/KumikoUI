using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;
using KumikoUI.SkiaSharp;
using Grid = KumikoUI.Core.Tests.Localization.TranslatedLabelFitTests.Grid;
using Row = KumikoUI.Core.Tests.Localization.TranslatedLabelFitTests.Row;

namespace KumikoUI.Core.Tests.Localization;

/// <summary>
/// How wide the filter popup and the search panel get, measured with real fonts: for their labels only, within the grid,
/// and measured once. <see cref="TranslatedLabelFitTests"/> checks that the labels then fit.
/// </summary>
[Collection("SkiaFontSeam")]
public sealed class PopupWidthTests : IDisposable
{
    public PopupWidthTests() => TextFitContext.RegisterFonts();

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static DrawnSemanticItem Item(DrawnFilterPopup popup, string name)
    {
        var semantics = (IDrawnSemantics)popup;
        var parts = new List<int>();
        semantics.GetSemanticItems(parts);
        foreach (int part in parts)
            if (semantics.TryGetSemanticItem(part, out var item) && item.Name == name) return item;
        Assert.Fail($"No part is named {name}");
        return default;
    }

    private static void SetNames(Grid grid, params string[] names) =>
        grid.Source.SetItems(names.Select(n => new Row { Name = n }).ToList());

    private static void AssertInside(KumikoRect inner, float width, float height)
    {
        Assert.InRange(inner.X, 0, width);
        Assert.InRange(inner.Right, 0, width + 0.01f);
        Assert.InRange(inner.Y, 0, height);
        Assert.InRange(inner.Bottom, 0, height + 0.01f);
    }

    // ── Filter popup ─────────────────────────────────────────────

    [Fact]
    public void InEnglish_ATextColumnsPopup_KeepsItsWidth()
    {
        using var grid = new Grid("en", 800);
        Assert.Equal(220, grid.OpenFilter().Bounds.Width);
    }

    [Fact]
    public void ItIsAsWideAsItsLabelsNeed_AndTheSameOnBothPages()
    {
        using var grid = new Grid("es", 800);
        var popup = grid.OpenFilter();
        float width = popup.Bounds.Width;

        Assert.InRange(width, 300, 400); // twice "Anular la selección de todo"
        popup.Mode = KumikoFilterPopupMode.Conditions;
        grid.Frame();
        Assert.Equal(width, popup.Bounds.Width);
        Assert.Empty(grid.Context.Cut);
    }

    [Fact]
    public void LongValues_DoNotWidenIt_AndTheirFullTextIsAccessible()
    {
        string name = string.Join(' ', Enumerable.Repeat("a long value", 30));
        using var grid = new Grid("en", 800, configure: g => SetNames(g, name, "B"));

        var popup = grid.OpenFilter();

        Assert.Equal(220, popup.Bounds.Width);
        Assert.Equal(name, Item(popup, name).Name);
    }

    [Fact]
    public void ALongPredefinedFilter_WidensItOnlySoFar()
    {
        string name = string.Join(' ', Enumerable.Repeat("a long filter", 30));
        using var grid = new Grid("en", 800, configure: g => g.Column.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "long", Text = name, Predicate = _ => true }));

        var popup = grid.OpenFilter();

        Assert.Equal(360 + 12, popup.Bounds.Width);
        Assert.Equal(name, Item(popup, name).Name);
    }

    [Theory]
    [InlineData(800f)]
    [InlineData(300f)]
    [InlineData(230f)]
    [InlineData(150f)]
    public void AtTheRightEdge_ItStaysInTheGrid(float width)
    {
        using var grid = new Grid("es", width, configure: g =>
        {
            g.Column.Width = 120;
            g.Other.Width = width - 60;
            g.Source.SetColumns(new[] { g.Other, g.Column });
        });

        var popup = grid.OpenFilter();

        AssertInside(popup.Bounds, width, 700);
        var strings = grid.Source.Strings;
        foreach (string label in new[] { strings.FilterOk, strings.FilterCancel, strings.FilterClear, strings.FilterDeselectAll })
            AssertInside(Item(popup, label).Bounds, popup.Bounds.Right, popup.Bounds.Bottom);
    }

    [Fact]
    public void WithoutRoomForTwoLabelsSideBySide_TheyGoBelowEachOther_AndBothWork()
    {
        using var grid = new Grid("es", 300);
        var popup = grid.OpenFilter();
        var strings = grid.Source.Strings;
        var all = Item(popup, strings.FilterSelectAll).Bounds;
        var none = Item(popup, strings.FilterDeselectAll).Bounds;

        Assert.Equal((all.X, all.Bottom), (none.X, none.Y));
        Assert.Empty(grid.Context.Cut);

        Assert.Equal(DrawnCheckState.Checked, popup.SelectAllState);
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
            grid.Input.HandlePointer(new KumikoPointerEventArgs { X = none.X + 10, Y = none.Y + 10, Action = action, Button = PointerButton.Primary },
                grid.Scroll, grid.Selection, grid.Style, grid.Source);
        Assert.Equal(DrawnCheckState.Unchecked, popup.SelectAllState);
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void AtAZoomFactor_ItStaysOnScreen(float zoom)
    {
        const float Width = 800, Height = 900;
        var source = new KumikoSource { Strings = KumikoStrings.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("fr")) };
        var number = new KumikoColumn { Header = "N", PropertyName = nameof(Row.Amount), Width = 100, ColumnType = KumikoColumnType.Numeric };
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = Width / zoom - 100 }, number });
        source.SetItems(new List<Row> { new() { Name = "A", Amount = 1 } });
        var engine = new KumikoGridEngine(source);
        engine.InputController.ZoomFactor = zoom;
        engine.Render(new RecordingDrawingContext(), Width, Height);

        engine.InputController.BuildColumnMenuItems(number, 1, engine.Scroll, engine.Selection, engine.Style, source)
            .Single(i => i.Key == KumikoColumnMenuItems.Filter).Action!();
        engine.Render(new RecordingDrawingContext(), Width, Height);

        var bounds = engine.InputController.PopupManager.TopPopup!.Bounds;
        Assert.True(bounds.Width > 220);
        AssertInside(bounds, Width / zoom, Height / zoom); // in grid units, which the zoom magnifies
    }

    [Theory]
    [InlineData(1.25f)]
    [InlineData(1.75f)]
    public void WithATextScale_ItGrowsWithTheText(float scale)
    {
        using var grid = new Grid("de", 1000, textScale: scale);
        var popup = grid.OpenFilter();

        Assert.True(popup.Bounds.Width > 220 * scale);
        Assert.Empty(grid.Context.Cut);
    }

    [Fact]
    public void WhenTheGridGetsNarrower_ItFollows_AndComesBack()
    {
        using var grid = new Grid("es", 800);
        var popup = grid.OpenFilter();
        var wide = popup.Bounds;

        grid.Scroll.ViewportWidth = 280;
        grid.Frame();
        AssertInside(popup.Bounds, 280, 700);
        Assert.True(popup.Bounds.Height > wide.Height); // labels below each other

        grid.Scroll.ViewportWidth = 800;
        grid.Frame();
        Assert.Equal((wide.Width, wide.Height), (popup.Bounds.Width, popup.Bounds.Height));
    }

    [Fact]
    public void ItIsMeasuredOnce_AndAgainWhenTheFontOrTheLanguageChanges()
    {
        using var grid = new Grid("de", 800);
        var popup = new DrawnFilterPopup(grid.Column, grid.Source);
        var measured = (IMeasuredPopup)popup;
        using var context = new TextFitContext(800);
        int Count()
        {
            context.Clear();
            measured.Measure(context);
            return context.MeasureCount;
        }

        Assert.True(Count() > 0);
        float german = popup.Bounds.Width;
        Assert.Equal(0, Count());
        popup.Mode = KumikoFilterPopupMode.Conditions;
        Assert.Equal(0, Count());

        popup.SmallFont = popup.SmallFont with { Size = 14 };
        Assert.True(Count() > 0);
        Assert.True(popup.Bounds.Width > german);

        popup.SmallFont = popup.SmallFont with { Size = 11 };
        Assert.True(Count() > 0);
        grid.Source.Strings = KumikoStrings.Default;
        Assert.True(Count() > 0);
        Assert.Equal(220, popup.Bounds.Width);
    }

    [Fact]
    public void WithoutAPopupManager_ItMeasuresWhenItIsDrawn()
    {
        using var grid = new Grid("de", 800);
        var popup = new DrawnFilterPopup(grid.Column, grid.Source);
        using var context = new TextFitContext(800);

        popup.OnDraw(context);

        Assert.True(popup.Bounds.Width > 220);
        Assert.Empty(context.Cut);
    }

    // ── Search panel ─────────────────────────────────────────────

    private static DrawnComponent OpenSearch(Grid grid)
    {
        grid.Input.ShowSearchPanel(grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Frame();
        return grid.Input.PopupManager.TopPopup!;
    }

    [Fact]
    public void TheSearchPanel_InEnglish_KeepsItsWidth()
    {
        using var grid = new Grid("en", 800);
        Assert.Equal(new KumikoRect(800 - 300 - 12, 46, 300, 38), OpenSearch(grid).Bounds);
    }

    [Theory]
    [InlineData(800f)]
    [InlineData(375f)]
    [InlineData(250f)]
    public void TheSearchPanel_StaysInTheGrid_AndKeepsItsWidthWhileTyping(float width)
    {
        using var grid = new Grid("pt-BR", width, rows: 200);
        var panel = OpenSearch(grid);
        AssertInside(panel.Bounds, width, 700);
        var bounds = panel.Bounds;

        foreach (string text in new[] { "zzz", "A", "" })
        {
            grid.Source.SearchText = text;
            grid.Frame();
            Assert.Equal(bounds, panel.Bounds);
        }
    }

    [Fact]
    public void TheSearchPanel_OnAVeryNarrowGrid_ShortensTheCount_ClearOfTheBox()
    {
        using var grid = new Grid("pt-BR", 250);
        var panel = OpenSearch(grid);
        grid.Source.SearchText = "zzz";
        var frame = new RecordingDrawingContext();
        grid.Input.PopupManager.DrawPopups(frame);

        Assert.True(((IDrawnSemantics)panel).TryGetSemanticItem(0, out var box));
        var count = Assert.Single(frame.TextsEqual(grid.Source.Strings.SearchNoMatches));
        Assert.True(count.Rect.X >= box.Bounds.Right, $"the count starts at {count.Rect.X}, in the box that ends at {box.Bounds.Right}");
    }

    // ── Messages ─────────────────────────────────────────────────

    [Fact]
    public void AValidationMessageWiderThanTheGrid_Wraps()
    {
        using var grid = new Grid("en", 200);
        const string Message = "The value has to be one of those that the department allows for this region.";
        grid.Edit.Viewport = new KumikoRect(0, 0, 200, 700);
        grid.Edit.CellValidator = (_, _, _) => CellValidationResult.Error(Message);
        Assert.True(grid.Edit.BeginEdit(0, 0, grid.Column, grid.Source, new KumikoRect(120, 100, 80, 36), 'x'));
        Assert.False(grid.Edit.CommitEdit(grid.Source));
        grid.Context.Clear();

        grid.Edit.DrawEditor(grid.Context);

        Assert.Contains(Message, grid.Context.Texts);
        Assert.Empty(grid.Context.Cut);
    }
}
