namespace KumikoUI.Uno.Tests;

/// <summary>
/// Unit tests for <see cref="KumikoFloatExtension"/>: the value it hands the XAML parser is a boxed <see cref="float"/>,
/// which WinUI's parser assigns to the Core objects' float properties without converting text (#538).
/// </summary>
public class KumikoFloatExtensionTests
{
    [Theory]
    [InlineData(0d, 0f)]
    [InlineData(120d, 120f)]
    [InlineData(1.5d, 1.5f)]
    [InlineData(-2d, -2f)]
    public void ToSingle_BoxesAFloat(double value, float expected)
    {
        object result = KumikoFloatExtension.ToSingle(value);

        Assert.IsType<float>(result);
        Assert.Equal(expected, (float)result);
    }

    [Fact]
    public void Value_DefaultsToZero()
    {
        Assert.Equal(0d, new KumikoFloatExtension().Value);
    }
}
