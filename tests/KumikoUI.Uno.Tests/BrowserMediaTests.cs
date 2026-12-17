using KumikoUI.Core.Models;
using KumikoUI.Uno.Input;

namespace KumikoUI.Uno.Tests;

/// <summary>The system accessibility settings of the Uno heads (#367).</summary>
public class BrowserMediaTests
{
    [Theory]
    [InlineData("16px", 1.0)]
    [InlineData("20px", 1.25)]
    [InlineData("12.8px", 0.8)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("px", null)]
    [InlineData("0px", null)]
    [InlineData("1em", null)]
    [InlineData("mediumpx", null)]
    public void ParseFontScale_ReadsAComputedSize(string? css, double? expected)
    {
        double? scale = BrowserMedia.ParseFontScale(css);
        Assert.Equal(expected, scale is { } s ? Math.Round(s, 6) : null);
    }

    [Fact]
    public void RootFontScale_IsNull_OutsideABrowser() => Assert.Null(BrowserMedia.RootFontScale);

    [Fact]
    public void Properties_HaveTheDefaultsOfTheOtherHost()
    {
        Assert.Equal(true, KumikoDataGrid.FollowSystemContrastProperty.GetMetadata(typeof(KumikoDataGrid)).DefaultValue);
        Assert.Equal(KumikoTextScaling.None, KumikoDataGrid.TextScalingProperty.GetMetadata(typeof(KumikoDataGrid)).DefaultValue);
        Assert.Equal(1d, KumikoDataGrid.TextScaleProperty.GetMetadata(typeof(KumikoDataGrid)).DefaultValue);
    }
}
