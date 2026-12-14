using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui.Tests;

/// <summary>Wrapped headers (#379) on the MAUI <see cref="KumikoDataGrid"/>: style-backed properties that survive a theme.</summary>
public class KumikoDataGridHeaderTextTests
{
    [Fact]
    public void HeaderTextWrap_AndAutoHeaderHeight_AreTheStyles_UntilSet_AndThenSurviveAThemeAndAReplacedStyle()
    {
        var grid = new KumikoDataGrid();
        Assert.Null(grid.HeaderTextWrap);
        Assert.Null(grid.AutoHeaderHeight);
        Assert.Equal((KumikoTextWrap.None, false), (grid.GridStyle.HeaderTextWrap, grid.GridStyle.AutoHeaderHeight));

        grid.HeaderTextWrap = KumikoTextWrap.Word;
        grid.AutoHeaderHeight = true;
        grid.Theme = KumikoThemeMode.Dark;
        Assert.Equal((KumikoTextWrap.Word, true), (grid.GridStyle.HeaderTextWrap, grid.GridStyle.AutoHeaderHeight));
        grid.GridStyle = new KumikoStyle();
        Assert.Equal((KumikoTextWrap.Word, true), (grid.GridStyle.HeaderTextWrap, grid.GridStyle.AutoHeaderHeight));
    }
}
