using KumikoUI.Core.Rendering;
using KumikoUI.Uno.Input;
using Windows.UI;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Tests for the pure pointer and color translation the Uno host uses: timestamp units, and the WinUI to Core
/// color conversion (double-tap detection is shared, KumikoTapTrackerTests).
/// </summary>
public class PointerGesturesTests
{
    // ── ToMillis ─────────────────────────────────────────────────

    [Theory]
    [InlineData(0UL, 0L)]
    [InlineData(999UL, 0L)]
    [InlineData(1_000UL, 1L)]
    [InlineData(1_999UL, 1L)]
    [InlineData(2_500_000UL, 2_500L)]
    public void ToMillis_ConvertsMicrosecondsToWholeMilliseconds(ulong micros, long expected)
    {
        Assert.Equal(expected, PointerGestures.ToMillis(micros));
    }

    // ── ToKumikoColor ────────────────────────────────────────────

    [Fact]
    public void ToKumikoColor_Null_ReturnsNull()
    {
        Assert.Null(PointerGestures.ToKumikoColor(null));
    }

    [Fact]
    public void ToKumikoColor_CopiesEveryChannel()
    {
        var result = PointerGestures.ToKumikoColor(Color.FromArgb(10, 20, 30, 40));

        Assert.Equal(new KumikoColor(20, 30, 40, 10), result);
    }
}
