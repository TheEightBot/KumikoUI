using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The filter row properties of the MAUI <see cref="KumikoDataGrid"/> (#343): defaults, style wiring and theme survival.</summary>
public class KumikoDataGridFilterRowTests
{
    [Fact]
    public void Defaults_LeaveTheRowOff()
    {
        var grid = new KumikoDataGrid();

        Assert.Null(grid.ShowFilterRow);
        Assert.False(grid.GridStyle.ShowFilterRow);
        Assert.Equal(TimeSpan.FromMilliseconds(300), grid.FilterRowDelay);
    }

    [Fact]
    public void ShowFilterRow_ReachesTheStyle_AndSurvivesAThemeAndAReplacedStyle()
    {
        var grid = new KumikoDataGrid { ShowFilterRow = true };
        Assert.True(grid.GridStyle.ShowFilterRow);

        grid.Theme = KumikoThemeMode.HighContrast;
        Assert.True(grid.GridStyle.ShowFilterRow);
        Assert.Equal(KumikoThemeTokens.HighContrast.Text, grid.GridStyle.FilterRowTextColor);

        grid.GridStyle = new KumikoStyle();
        Assert.True(grid.GridStyle.ShowFilterRow);

        grid.ShowFilterRow = false;
        Assert.False(grid.GridStyle.ShowFilterRow);
    }
}
