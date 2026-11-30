namespace KumikoUI.Hosting.Tests;

/// <summary>Double-tap detection shared by every host (#450), run by each host's test project against its copy.</summary>
public class KumikoTapTrackerTests
{
    // ── TapTracker ───────────────────────────────────────────────

    [Fact]
    public void RegisterPress_FirstPress_IsSingleClick()
    {
        var tracker = new KumikoTapTracker();

        Assert.Equal(1, tracker.RegisterPress(1_000, 50, 50));
    }

    [Fact]
    public void RegisterPress_SecondPressWithinTimeAndDistance_IsDoubleClick()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);

        Assert.Equal(2, tracker.RegisterPress(1_200, 55, 52));
    }

    [Fact]
    public void RegisterPress_ThirdPressRightAfterDouble_IsSingleClick()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);
        tracker.RegisterPress(1_100, 50, 50);

        Assert.Equal(1, tracker.RegisterPress(1_200, 50, 50));
    }

    [Fact]
    public void RegisterPress_SecondPressAtTheTimeThreshold_IsSingleClick()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);

        Assert.Equal(1, tracker.RegisterPress(1_000 + KumikoTapTracker.ThresholdMs, 50, 50));
    }

    [Fact]
    public void RegisterPress_SecondPressJustInsideTheTimeThreshold_IsDoubleClick()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);

        Assert.Equal(2, tracker.RegisterPress(1_000 + KumikoTapTracker.ThresholdMs - 1, 50, 50));
    }

    [Fact]
    public void RegisterPress_SecondPressTooFarAway_IsSingleClick()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);

        Assert.Equal(1, tracker.RegisterPress(1_100, 50 + KumikoTapTracker.DistanceThreshold, 50));
    }

    [Fact]
    public void RegisterPress_SlowSecondPress_BecomesTheNewFirstTap()
    {
        var tracker = new KumikoTapTracker();
        tracker.RegisterPress(1_000, 50, 50);
        tracker.RegisterPress(5_000, 50, 50); // too slow: starts a new sequence

        Assert.Equal(2, tracker.RegisterPress(5_100, 50, 50));
    }
}
