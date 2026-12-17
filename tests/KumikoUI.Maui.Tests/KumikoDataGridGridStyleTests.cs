#pragma warning disable KUMIKOEXP002 // the tree grid under test
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>What <c>GridStyle</c> reads after a theme replaced the style that was assigned.</summary>
public class KumikoDataGridGridStyleTests
{
    private static KumikoStyle Custom() => new() { BackgroundColor = new KumikoUI.Core.Rendering.KumikoColor(1, 2, 3) };

    [Fact]
    public void GridStyle_AfterATheme_IsThePresetTheGridShows()
    {
        var custom = Custom();
        var grid = new KumikoDataGrid { GridStyle = custom };
        Assert.Same(custom, grid.GridStyle);

        grid.Theme = KumikoThemeMode.Dark;

        Assert.NotSame(custom, grid.GridStyle);
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).BackgroundColor, grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void EditingGridStyle_AfterATheme_KeepsTheTheme()
    {
        var grid = new KumikoDataGrid { GridStyle = Custom(), Theme = KumikoThemeMode.Dark };

        // The documented way to change one setting
        var style = grid.GridStyle;
        style.HeaderHeight = 61;
        grid.GridStyle = style;

        Assert.Same(style, grid.GridStyle);
        Assert.Equal(61f, grid.GridStyle.HeaderHeight);
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).BackgroundColor, grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void TheReplacedStyle_CanBeAssignedAgain_AndResetWithNull()
    {
        var custom = Custom();
        var grid = new KumikoDataGrid { GridStyle = custom, Theme = KumikoThemeMode.Dark };

        grid.GridStyle = custom;
        Assert.Same(custom, grid.GridStyle);

        grid.GridStyle = null!;
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).BackgroundColor, grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void GridStyle_AfterFollowingTheSystemAgain_IsThePreset_OnTheTreeGridToo()
    {
        var custom = Custom();
        var grid = new KumikoDataGrid { GridStyle = custom, FollowSystemTheme = true };
        Assert.NotSame(custom, grid.GridStyle);

        var tree = new KumikoTreeGrid { GridStyle = custom };
        Assert.Same(custom, tree.GridStyle);
        tree.Theme = KumikoThemeMode.HighContrast;
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.HighContrast).BackgroundColor, tree.GridStyle.BackgroundColor);
    }
}
