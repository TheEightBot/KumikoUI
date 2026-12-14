using KumikoUI.Core.Rendering;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Unit tests for <see cref="KumikoColorExtension"/>: the value it hands the XAML parser is a boxed
/// <see cref="KumikoColor"/>, so cell and row styles and conditional formatting rules take colors from Uno XAML.
/// </summary>
public class KumikoColorExtensionTests
{
    [Theory]
    [InlineData("#CC1A1A", 204, 26, 26, 255)]
    [InlineData("#80FF0000", 255, 0, 0, 128)]
    [InlineData("10, 20, 30", 10, 20, 30, 255)]
    public void ToColor_BoxesAKumikoColor(string text, int r, int g, int b, int a)
    {
        object result = KumikoColorExtension.ToColor(text);

        Assert.Equal(new KumikoColor((byte)r, (byte)g, (byte)b, (byte)a), Assert.IsType<KumikoColor>(result));
    }

    [Fact]
    public void ToColor_RejectsTextThatIsNotAColor()
    {
        Assert.ThrowsAny<Exception>(() => KumikoColorExtension.ToColor("not a color"));
    }
}
