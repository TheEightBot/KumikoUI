using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The grid's root panel must be hit-testable: on Uno 7 the Skia surface element takes no pointer input, so a
/// root panel without a background let every press, tap and wheel notch fall through the grid.
/// </summary>
[Collection("KumikoDataGrid")] // Uno registers dependency properties without a lock
public class RootPanelHitTestTests
{
    [Fact]
    public void RootPanel_HasATransparentBackground_SoTheGridIsHitTestable()
    {
        var root = Assert.IsType<Grid>(new KumikoDataGrid().Content);

        var brush = Assert.IsType<SolidColorBrush>(root.Background);
        Assert.Equal(Microsoft.UI.Colors.Transparent, brush.Color);
        Assert.True(root.IsHitTestVisible);
    }
}
