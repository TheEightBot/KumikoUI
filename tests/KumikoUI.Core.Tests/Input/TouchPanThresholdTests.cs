using System.Reflection;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// A pan follows the finger from where it was pressed, less only the 10 px threshold, however far the first move event
/// is: a slow device or a fast flick reports its first move well past the threshold.
/// </summary>
public class TouchPanThresholdTests
{
    private const float Threshold = 10f;

    private static KumikoPointerEventArgs Touch(InputGrid g, InputAction action, float x, float y, long t) =>
        g.Pointer(action, x, y, timestampMs: t, deviceType: KumikoPointerDeviceType.Touch);

    [Fact]
    public void AFirstMoveFarPastTheThreshold_Vertically_ScrollsByTheTravelLessTheThreshold()
    {
        var g = new InputGrid(rows: 200);
        Touch(g, InputAction.Pressed, 100, 230, 100);

        Touch(g, InputAction.Moved, 100, 170, 116); // 60 px at once
        Assert.Equal(60 - Threshold, g.Scroll.OffsetY);
        Touch(g, InputAction.Moved, 100, 140, 132);
        Assert.Equal(90 - Threshold, g.Scroll.OffsetY);
        Touch(g, InputAction.Moved, 100, 30, 148);
        Assert.Equal(200 - Threshold, g.Scroll.OffsetY);
        Assert.Equal(0, g.Scroll.OffsetX);
    }

    [Fact]
    public void AFirstMoveFarPastTheThreshold_Horizontally_ScrollsByTheTravelLessTheThreshold()
    {
        var g = new InputGrid();
        Touch(g, InputAction.Pressed, 280, 150, 100);

        Touch(g, InputAction.Moved, 220, 150, 116);
        Assert.Equal(60 - Threshold, g.Scroll.OffsetX);
        Touch(g, InputAction.Moved, 200, 150, 132);
        Touch(g, InputAction.Moved, 180, 150, 148);
        Assert.Equal(100 - Threshold, g.Scroll.OffsetX);
        Assert.Equal(0, g.Scroll.OffsetY);
    }

    [Fact]
    public void ADiagonalStart_LosesTheThresholdAlongItsDirection_AndALockedAxisStaysPut()
    {
        // The columns fit: only the rows scroll
        var g = new InputGrid(rows: 200, viewportWidth: 800);
        Touch(g, InputAction.Pressed, 200, 230, 100);

        Touch(g, InputAction.Moved, 155, 170, 116); // 45 across, 60 down: 75 px along the move
        Assert.Equal(0, g.Scroll.OffsetX);
        Assert.Equal(60 * (75 - Threshold) / 75, g.Scroll.OffsetY, 3);

        Touch(g, InputAction.Moved, 150, 130, 132); // then 1:1
        Assert.Equal(60 * (75 - Threshold) / 75 + 40, g.Scroll.OffsetY, 3);
        Assert.Equal(0, g.Scroll.OffsetX);
    }

    [Fact]
    public void ADiagonalStart_ScrollsBothAxes_ByTheirShareOfTheTravel()
    {
        var g = new InputGrid(rows: 200);
        Touch(g, InputAction.Pressed, 250, 230, 100);

        Touch(g, InputAction.Moved, 205, 170, 116);

        Assert.Equal(45 * (75 - Threshold) / 75, g.Scroll.OffsetX, 3);
        Assert.Equal(60 * (75 - Threshold) / 75, g.Scroll.OffsetY, 3);
    }

    [Fact]
    public void TheFlingVelocity_IsAsBefore_TheCatchUpIsNotASample()
    {
        var g = new InputGrid(rows: 200);
        Touch(g, InputAction.Pressed, 100, 230, 100);
        Touch(g, InputAction.Moved, 100, 170, 116);
        Touch(g, InputAction.Moved, 100, 140, 132);
        Touch(g, InputAction.Moved, 100, 110, 148);

        var expected = new InertialScroller();
        expected.TrackVelocity(0, 0, 116);
        expected.TrackVelocity(0, 30, 132);
        expected.TrackVelocity(0, 30, 148);
        var actual = (InertialScroller)typeof(KumikoInputController)
            .GetField("_inertialScroller", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(g.Input)!;
        Assert.Equal(Velocity(expected, "_velocityY"), Velocity(actual, "_velocityY"));
        Assert.Equal(Velocity(expected, "_velocityX"), Velocity(actual, "_velocityX"));
    }

    private static float Velocity(InertialScroller scroller, string field) =>
        (float)typeof(InertialScroller).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(scroller)!;

    [Fact]
    public void AMoveWithinTheThreshold_StillTaps()
    {
        var g = new InputGrid(rows: 200);
        Touch(g, InputAction.Pressed, 100, 150, 100);
        Touch(g, InputAction.Moved, 104, 143, 116);
        Touch(g, InputAction.Released, 104, 143, 132);

        Assert.Equal(0, g.Scroll.OffsetY);
        Assert.True(g.Selection.CurrentCell.IsValid);
    }
}
