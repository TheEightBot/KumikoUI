using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The filter panel of the MAUI <see cref="KumikoDataGrid"/> (#374): its property, theme survival and its event.</summary>
public class KumikoDataGridFilterPanelTests
{
    [Fact]
    public void FilterPanelVisibility_IsTheStyles_UntilSet_AndThenSurvivesAThemeAndAReplacedStyle()
    {
        var grid = new KumikoDataGrid();
        Assert.Null(grid.FilterPanelVisibility);
        Assert.Equal(KumikoFilterPanelVisibility.Never, grid.GridStyle.FilterPanelVisibility);

        grid.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
        grid.Theme = KumikoThemeMode.Dark;
        Assert.Equal(KumikoFilterPanelVisibility.WhenFiltered, grid.GridStyle.FilterPanelVisibility);
        Assert.Equal(KumikoThemeTokens.Dark.Text, grid.GridStyle.FilterPanelTextColor);
        grid.GridStyle = new KumikoStyle();
        Assert.Equal(KumikoFilterPanelVisibility.WhenFiltered, grid.GridStyle.FilterPanelVisibility);
    }

    [Fact]
    public void FilterPanelClearRequested_ComesBeforeTheShortcutClears_AndCanStopIt()
    {
        var grid = new KumikoDataGrid { AnnounceChanges = false, FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered };
        grid.DataSource.SetFilter(_ => true);
        bool cancel = true;
        int asked = 0;
        grid.FilterPanelClearRequested += (_, e) => { asked++; e.Cancel = cancel; };

        void Press() => grid.InputController.HandleKey(
            new KumikoKeyEventArgs { Key = KumikoKey.L, Modifiers = InputModifiers.Meta | InputModifiers.Shift },
            new ScrollState { ViewportWidth = 600, ViewportHeight = 300 }, new KumikoSelectionModel(grid.DataSource), grid.GridStyle, grid.DataSource);
        Press();
        Assert.True(grid.DataSource.IsFiltered);
        cancel = false;
        Press();
        Assert.False(grid.DataSource.IsFiltered);
        Assert.Equal(2, asked);
    }
}
