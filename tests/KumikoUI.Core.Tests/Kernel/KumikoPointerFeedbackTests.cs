using KumikoUI.Core.Input;

namespace KumikoUI.Core.Tests.Kernel;

public class KumikoPointerFeedbackTests
{
    [Fact]
    public void Hover_ReportsAChangeOnlyWhenTheTargetChanges()
    {
        var f = new KumikoPointerFeedback<int>(-1);

        Assert.True(f.SetHover(3, 1, 2));
        Assert.False(f.SetHover(3, 5, 6));
        Assert.Equal((5f, 6f), (f.PointerX, f.PointerY));
        Assert.True(f.ClearHover());
        Assert.False(f.ClearHover());
    }

    [Fact]
    public void Press_IsDrawnWhileThePointerStaysOverIt()
    {
        var f = new KumikoPointerFeedback<int>(-1);

        Assert.True(f.BeginPress(2, 0, 0));
        Assert.Equal(2, f.ActivePressed);
        Assert.True(f.TrackPress(7, 0, 0));
        Assert.Equal(-1, f.ActivePressed);
        Assert.False(f.TrackPress(-1, 0, 0));
        Assert.True(f.TrackPress(2, 0, 0));
        Assert.True(f.EndPress());
        Assert.True(f.IsNone(f.Pressed));
    }

    [Fact]
    public void PressOnNothing_IsNotDrawn()
    {
        var f = new KumikoPointerFeedback<int>(-1);

        Assert.False(f.BeginPress(-1, 0, 0));
        Assert.False(f.IsPressedOver);
        Assert.False(f.EndPress());
    }
}

public class KumikoTransitionTests
{
    [Fact]
    public void Update_EasesOutToTheEnd_ThenStops()
    {
        var t = new KumikoTransition(TimeSpan.FromMilliseconds(100));
        Assert.False(t.IsRunning);
        Assert.Equal(1f, t.Progress);

        t.Start();
        Assert.Equal(0f, t.Progress);
        Assert.True(t.Update(50));
        Assert.Equal(1f - 0.125f, t.Progress, 5); // 1 - (1 - 0.5)^3
        Assert.False(t.Update(60));
        Assert.False(t.IsRunning);
        Assert.Equal(1f, t.Progress);
    }

    [Fact]
    public void Stop_EndsItWhereItIs()
    {
        var t = new KumikoTransition(TimeSpan.FromMilliseconds(100));
        t.Start();
        t.Stop();
        Assert.False(t.Update(16));
        Assert.Equal(1f, t.Progress);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ADurationThatIsNotPositive_Throws(int milliseconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoTransition(TimeSpan.FromMilliseconds(milliseconds)));

    [Fact]
    public void EaseOut_ClampsItsInput()
    {
        Assert.Equal(0f, KumikoTransition.EaseOut(-1f));
        Assert.Equal(1f, KumikoTransition.EaseOut(2f));
    }
}
