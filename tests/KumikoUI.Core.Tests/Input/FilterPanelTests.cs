using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The filter panel (#374): when it is shown, the room it takes, its Clear All button and its shortcut.</summary>
/// <remarks>The viewport is 600 by 256 and the panel 32 high, so it starts at y 224.</remarks>
public class FilterPanelTests
{
    private const float PanelY = 240f, ButtonX = 590f;

    private static InputGrid NewGrid(KumikoFilterPanelVisibility visibility = KumikoFilterPanelVisibility.WhenFiltered, Action<InputGrid>? configure = null) =>
        new(viewportWidth: 600, configure: g =>
        {
            g.Style.FilterPanelVisibility = visibility;
            configure?.Invoke(g);
        });

    private static void Filter(InputGrid grid, string city = "Oslo")
    {
        grid.Source.SetColumnFilter(grid.City, new FilterDescription(grid.City) { SelectedValues = new HashSet<string> { city } });
        grid.Render();
    }

    private static void AddSummary(InputGrid grid) => grid.Source.AddTableSummaryRow(new TableSummaryRow
    {
        Position = SummaryPosition.Bottom,
        Columns = { new SummaryColumnDescription { PropertyName = "Score", SummaryType = SummaryType.Sum } },
    });

    // ── When and where ───────────────────────────────────────────

    [Fact]
    public void ItIsOffByDefault()
    {
        var grid = NewGrid(new KumikoStyle().FilterPanelVisibility);
        Filter(grid);
        Assert.Equal(HitRegion.Cell, grid.Hit(60, PanelY).Region);
        Assert.Empty(grid.RenderRecorded().TextsEqual("Clear all"));
        Assert.False(grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift).Handled);
    }

    [Fact]
    public void WhenFiltered_ItComesAndGoesWithTheFilters()
    {
        var grid = NewGrid();
        float extent = grid.Scroll.ContentHeight;
        Assert.Equal(HitRegion.Cell, grid.Hit(60, PanelY).Region);

        grid.Source.SetFilter(_ => true);
        grid.Render();
        Assert.Equal(extent + 32, grid.Scroll.ContentHeight);
        Assert.Equal(HitRegion.Cell, grid.Hit(60, 223).Region);
        Assert.Equal(HitRegion.FilterPanel, grid.Hit(60, 224).Region);
        Assert.Equal(HitRegion.FilterPanelClearAll, grid.Hit(ButtonX, PanelY).Region);
        Assert.Single(grid.RenderRecorded().TextsEqual("Custom filter"));

        grid.Source.SetFilter(null);
        grid.Render();
        Assert.Equal(extent, grid.Scroll.ContentHeight);
        Assert.Equal(HitRegion.Cell, grid.Hit(ButtonX - 200, PanelY).Region);
    }

    [Fact]
    public void Always_SaysThatNothingIsFiltered_WithoutAButton()
    {
        var grid = NewGrid(KumikoFilterPanelVisibility.Always);
        var drawn = grid.RenderRecorded();
        Assert.Single(drawn.TextsEqual("No filters"));
        Assert.Empty(drawn.TextsEqual("Clear all"));
        Assert.Equal(HitRegion.FilterPanel, grid.Hit(ButtonX, PanelY).Region);
        Assert.False(grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift).Handled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItLiesBelowTheBottomSummaries(bool pinned)
    {
        var grid = NewGrid(KumikoFilterPanelVisibility.Always, g =>
        {
            AddSummary(g);
            g.Style.PinBottomSummaryRows = pinned;
        });
        Assert.Equal(HitRegion.FilterPanel, grid.Hit(60, PanelY).Region);
        Assert.Equal(pinned ? HitRegion.TableSummaryRow : HitRegion.Cell, grid.Hit(60, 200).Region);
        Assert.Equal(256 - 40 - 32 - (pinned ? 36 : 0), KumikoScroller.GetScrollableRowsViewportHeight(grid.Scroll, grid.Style, grid.Source));

        grid.Scroll.ScrollTo(0, grid.Scroll.MaxOffsetY);
        grid.Render();
        Assert.Equal(HitRegion.TableSummaryRow, grid.Hit(60, 223).Region); // right above the panel
        Assert.Equal((HitRegion.Cell, 29), (grid.Hit(60, 187).Region, grid.Hit(60, 187).RowIndex));
        Assert.Equal(224, grid.RenderRecorded().TextsEqual("N29").Single().Rect.Bottom + 36, 0.5f);
    }

    [Fact]
    public void ScrollExtents_AgreeBeforeAndAfterAFrame_AndEnsureVisibleStaysAboveIt()
    {
        var grid = NewGrid(KumikoFilterPanelVisibility.Always);
        float drawn = grid.Scroll.ContentHeight;
        KumikoScroller.RefreshContentExtents(grid.Scroll, grid.Source, grid.Style);
        Assert.Equal(drawn, grid.Scroll.ContentHeight);

        grid.Select(0, 0);
        for (int i = 0; i < 10; i++) grid.Key(KumikoKey.Down);
        // Row 10 ends where the panel starts
        Assert.Equal(40 + 11 * 36 - 224, grid.Scroll.OffsetY, 0.5f);
    }

    [Fact]
    public void ItTakesTheThemesColors()
    {
        var style = KumikoTheme.CreateHighContrast();
        Assert.Equal(KumikoThemeTokens.HighContrast.SurfaceVariant, style.FilterPanelBackgroundColor);
        Assert.Equal(KumikoThemeTokens.HighContrast.Text, style.FilterPanelTextColor);
    }

    // ── Clear All ────────────────────────────────────────────────

    [Fact]
    public void TheButton_ClearsEverything_AndAnnouncesIt()
    {
        var grid = NewGrid();
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        grid.Source.SetFilter(_ => true);
        grid.Source.SearchFiltersRows = true;
        grid.Source.SearchText = "N";
        Filter(grid);
        int changed = 0;
        grid.Source.FilterChanged += (_, _) => changed++;
        grid.Selection.CurrentCell = new CellPosition(1, 1);

        grid.Tap(ButtonX, PanelY);

        Assert.False(grid.Source.IsFiltered);
        Assert.Equal((30, 1, ""), (grid.Source.RowCount, changed, grid.Source.SearchText));
        Assert.Equal(new[] { "All filters cleared" }, said);
        Assert.Equal(new CellPosition(2, 1), grid.Selection.CurrentCell); // still on N02; the tap reached nothing behind the panel
    }

    [Fact]
    public void TapsElsewhereOnThePanel_AndAPressStartedElsewhere_DoNothing()
    {
        var grid = NewGrid();
        Filter(grid);
        grid.Select(2, 2);
        grid.Tap(60, PanelY);
        grid.Press(60, PanelY);
        grid.Release(ButtonX, PanelY);
        Assert.True(grid.Source.IsFiltered);
        Assert.Equal(new CellPosition(2, 2), grid.Selection.CurrentCell);
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    public void TheShortcut_ClearsWhileThePanelIsShown(InputModifiers command)
    {
        var grid = NewGrid();
        Assert.False(grid.Key(KumikoKey.L, command | InputModifiers.Shift).Handled); // nothing to clear
        Filter(grid);
        Assert.False(grid.Key(KumikoKey.L, command).Handled);
        Assert.True(grid.Key(KumikoKey.L, command | InputModifiers.Shift).Handled);
        Assert.False(grid.Source.IsFiltered);
    }

    [Fact]
    public void TheEvent_CanKeepTheFilters()
    {
        var grid = NewGrid();
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        Filter(grid);
        int asked = 0;
        grid.Input.FilterPanelClearRequested += (_, e) => { asked++; e.Cancel = true; };
        grid.Tap(ButtonX, PanelY);
        grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift);
        Assert.Equal(2, asked);
        Assert.True(grid.Source.IsFiltered);
        Assert.Empty(said);
    }

    [Fact]
    public void AColumnThatKeepsItsFilter_IsNotAnnouncedAsCleared()
    {
        var grid = NewGrid();
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        Filter(grid);
        grid.Source.FilterChanging += (_, e) => e.Cancel = true;
        grid.Tap(ButtonX, PanelY);
        Assert.True(grid.Source.IsFiltered);
        Assert.Empty(said);
    }

    [Fact]
    public void AGridThatDoesNotAllowFiltering_ShowsTheSummaryOnly()
    {
        var grid = NewGrid();
        grid.Input.AllowFiltering = false;
        grid.Renderer.AllowFiltering = false;
        Filter(grid);
        Assert.Empty(grid.RenderRecorded().TextsEqual("Clear all"));
        grid.Tap(ButtonX, PanelY);
        grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift);
        Assert.True(grid.Source.IsFiltered);
    }

    [Fact]
    public void AnOpenEdit_IsCommittedFirst()
    {
        var grid = NewGrid();
        Filter(grid);
        grid.Select(0, 0);
        grid.Key(KumikoKey.F2);
        Assert.True(grid.Edit.IsEditing);
        grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift);
        Assert.False(grid.Edit.IsEditing);
        Assert.False(grid.Source.IsFiltered);
    }

    [Fact]
    public void TypingInTheFilterRow_IsDropped()
    {
        var grid = NewGrid(configure: g => { g.Style.ShowFilterRow = true; g.Input.FilterRowDelay = TimeSpan.FromMilliseconds(10_000); });
        Filter(grid);
        Assert.True(grid.Input.BeginFilterRowEdit(grid.Name, grid.Scroll, grid.Selection, grid.Style, grid.Source));
        grid.Type('x');
        Assert.True(grid.Key(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift).Handled);
        Assert.Null(grid.Input.FilterRowEditor);
        Assert.False(grid.Source.IsFiltered);
    }

    [Fact]
    public void TheButton_HasAHandAndHoverFeedback()
    {
        var grid = NewGrid();
        Filter(grid);
        int fills = grid.RenderRecorded().Fills.Count();
        grid.Hover(ButtonX, PanelY);
        Assert.Equal(KumikoCursor.Hand, grid.Cursors[^1]);
        Assert.Equal(fills + 1, grid.RenderRecorded().Fills.Count());
        grid.Hover(60, PanelY);
        Assert.Equal(KumikoCursor.Default, grid.Cursors[^1]);
    }
}
