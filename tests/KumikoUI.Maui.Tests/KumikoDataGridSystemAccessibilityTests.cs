#pragma warning disable KUMIKOEXP002 // the tree grid under test
using System.Reflection;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Hosting.Tests;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid and tree grid follow the system's contrast and text size (#367).</summary>
public class KumikoDataGridSystemAccessibilityTests
{
    private static (KumikoDataGrid Grid, FakeSystemAccessibilitySettings System) Create()
    {
        var grid = new KumikoDataGrid();
        return (grid, Attach(grid));
    }

    private static FakeSystemAccessibilitySettings Attach(KumikoDataGrid grid)
    {
        var system = new FakeSystemAccessibilitySettings();
        grid.SystemAccessibility.UseSettings(system);
        grid.SystemAccessibility.Attach();
        return system;
    }

    private static KumikoColor Background(KumikoThemeMode theme) => KumikoTheme.Create(theme).BackgroundColor;

    private static KumikoStyle Drawn(KumikoDataGrid grid) =>
        (KumikoStyle)typeof(KumikoDataGrid).GetProperty("_style", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(grid)!;

    [Fact]
    public void Defaults_DrawTheSameAsBefore()
    {
        var (grid, system) = Create();
        Assert.True(grid.FollowSystemContrast);
        Assert.Equal(KumikoTextScaling.None, grid.TextScaling);
        Assert.Equal(1, grid.TextScale);
        Assert.Equal(1, grid.EffectiveTextScale);

        system.Change(textScale: 2); // the text size is opt-in

        Assert.Equal(1, grid.EffectiveTextScale);
        Assert.Same(grid.GridStyle, Drawn(grid));
        Assert.Equal(Background(KumikoThemeMode.Light), grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void Contrast_SwitchesAtRuntime_AndBack()
    {
        var (grid, system) = Create();

        system.Change(highContrast: true);
        Assert.Equal(Background(KumikoThemeMode.HighContrast), grid.GridStyle.BackgroundColor);
        Assert.True(grid.FollowSystemTheme);
        Assert.Equal(KumikoThemeMode.Light, grid.Theme); // what the app set

        system.Change(highContrast: false);
        Assert.Equal(Background(KumikoThemeMode.Light), grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void Contrast_OptedOutAtRuntime_GoesBackAtOnce_AndReturns()
    {
        var (grid, system) = Create();
        system.Change(highContrast: true);

        grid.FollowSystemContrast = false;
        Assert.Equal(Background(KumikoThemeMode.Light), grid.GridStyle.BackgroundColor);
        grid.FollowSystemContrast = true;
        Assert.Equal(Background(KumikoThemeMode.HighContrast), grid.GridStyle.BackgroundColor);
    }

    [Fact]
    public void Contrast_LeavesAnExplicitThemeAndStyleAlone()
    {
        var (grid, system) = Create();
        grid.Theme = KumikoThemeMode.Light;
        system.Change(highContrast: true);
        Assert.Equal(Background(KumikoThemeMode.Light), grid.GridStyle.BackgroundColor);

        var style = new KumikoStyle { BackgroundColor = new KumikoColor(1, 2, 3) };
        grid.GridStyle = style;
        system.Change(highContrast: false);
        system.Change(highContrast: true);
        Assert.Same(style, grid.GridStyle);

        grid.FollowSystemTheme = true; // opting in again
        Assert.Equal(Background(KumikoThemeMode.HighContrast), Drawn(grid).BackgroundColor);
    }

    [Fact]
    public void Contrast_KeepsTheExplicitStyleProperties()
    {
        var (grid, system) = Create();
        grid.RowHeight = 50;
        system.Change(highContrast: true);
        Assert.Equal(50f, grid.GridStyle.RowHeight);
    }

    [Fact]
    public void TextSize_FollowedAtRuntime_ScalesWhatIsDrawn_NotTheAppsStyle()
    {
        var (grid, system) = Create();
        var style = new KumikoStyle { RowHeight = 40 };
        float font = style.CellFont.Size;
        grid.GridStyle = style;
        grid.TextScaling = KumikoTextScaling.FollowSystem;
        var changed = new List<string?>();
        grid.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        system.Change(textScale: 1.5);

        Assert.Equal(1.5, grid.EffectiveTextScale);
        Assert.Contains(nameof(KumikoDataGrid.EffectiveTextScale), changed);
        Assert.Equal(60f, Drawn(grid).RowHeight);
        Assert.Equal(font * 1.5f, Drawn(grid).CellFont.Size);
        Assert.Same(style, grid.GridStyle);
        Assert.Equal((40f, font), (style.RowHeight, style.CellFont.Size));
        Assert.Same(Drawn(grid), grid.EditSession.Style);

        grid.TextScaling = KumikoTextScaling.None;
        Assert.Same(style, Drawn(grid));
        Assert.Same(style, grid.EditSession.Style);
    }

    [Fact]
    public void TextScale_MultipliesTheSystems_AndWorksAlone()
    {
        var (grid, system) = Create();
        grid.TextScale = 1.2;
        Assert.Equal(1.2, grid.EffectiveTextScale, 6);

        system.TextScale = 2;
        grid.TextScaling = KumikoTextScaling.FollowSystem;
        Assert.Equal(2.4, grid.EffectiveTextScale, 6);

        grid.TextScale = 100;
        Assert.Equal(3, grid.EffectiveTextScale);
    }

    [Fact]
    public void Scaled_StylePropertiesAreUnscaledValues()
    {
        var (grid, _) = Create();
        grid.TextScale = 2;

        grid.RowHeight = 30;
        grid.MinRowHeight = 25;
        grid.RowHeightResolver = (in KumikoRowHeightContext _) => null;
        Assert.Equal((30f, 25f), (grid.GridStyle.RowHeight, grid.GridStyle.MinRowHeight!.Value));
        Assert.Equal((60f, 50f), (Drawn(grid).RowHeight, Drawn(grid).MinRowHeight!.Value));
        Assert.NotNull(Drawn(grid).RowHeightResolver);

        grid.GridStyle.HeaderHeight = 45; // the style the app holds, edited in place
        Assert.Equal(90f, Drawn(grid).HeaderHeight);

        grid.Theme = KumikoThemeMode.Dark;
        Assert.Equal(30f, grid.GridStyle.RowHeight);
        Assert.Equal(60f, Drawn(grid).RowHeight);
    }

    [Fact]
    public void Cleanup_LetsGoOfTheSystem()
    {
        var (grid, system) = Create();
        Assert.True(system.IsSubscribed);

        typeof(KumikoDataGrid).GetMethod("Cleanup", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(grid, null);

        Assert.False(system.IsSubscribed);
    }

    [Fact]
    public void TreeGrid_FollowsToo()
    {
        var tree = new KumikoTreeGrid();
        Assert.True(tree.FollowSystemContrast);
        Assert.Equal(KumikoTextScaling.None, tree.TextScaling);
        var system = Attach(tree.Grid);
        var changed = new List<string?>();
        tree.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        system.Change(highContrast: true);
        Assert.Equal(Background(KumikoThemeMode.HighContrast), tree.GridStyle.BackgroundColor);
        tree.FollowSystemContrast = false;
        Assert.Equal(Background(KumikoThemeMode.Light), tree.GridStyle.BackgroundColor);

        tree.TextScaling = KumikoTextScaling.FollowSystem;
        tree.TextScale = 1.25;
        system.Change(textScale: 2);
        Assert.Equal(2.5, tree.EffectiveTextScale, 6);
        Assert.Equal(tree.GridStyle.RowHeight * 2.5f, Drawn(tree.Grid).RowHeight, 3);
        Assert.Contains(nameof(KumikoTreeGrid.EffectiveTextScale), changed);
    }
}
