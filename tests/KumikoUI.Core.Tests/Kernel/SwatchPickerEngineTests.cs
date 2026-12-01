using System.Reflection;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// A drawn control other than the grid shows a popup, takes drawn focus and draws pointer feedback and a transition
/// with public kernel types only (#445).
/// </summary>
public class SwatchPickerEngineTests
{
    private static (SwatchPickerEngine Engine, FakeEngineHost Host) Create()
    {
        var engine = new SwatchPickerEngine();
        var host = new FakeEngineHost(engine, 200, 200);
        host.Attach();
        host.Paint();
        return (engine, host);
    }

    [Fact]
    public void PressingAButton_OpensAPopupBelowIt_DrawnOnTop()
    {
        var (engine, host) = Create();

        host.Pointer(InputAction.Pressed, 30, 20);
        host.Pointer(InputAction.Released, 30, 20);
        var ctx = host.Paint();

        var popup = Assert.IsType<SwatchPickerEngine.SwatchPopup>(engine.Popups.TopPopup);
        Assert.Equal(40, popup.Bounds.Y); // below the button (10 + 30)
        Assert.Same(engine.Left, engine.Focus.FocusedComponent);
        Assert.Equal(SwatchPickerEngine.Swatches[2], ctx.Fills.Last().Color); // the popup's last swatch is drawn last
    }

    [Fact]
    public void APopupPress_PicksTheSwatch_ClosesThePopup_AndFadesTheColorIn()
    {
        var (engine, host) = Create();
        host.Pointer(InputAction.Pressed, 30, 20);
        host.Pointer(InputAction.Released, 30, 20);

        var press = host.Pointer(InputAction.Pressed, 30, 40 + 30 + 5); // the second swatch
        host.Pointer(InputAction.Released, 30, 75);

        Assert.True(press.Handled);
        Assert.Null(engine.Popups.TopPopup);
        Assert.Equal(SwatchPickerEngine.Swatches[1], engine.Picked);
        Assert.True(host.FramesRunning);
        Assert.Equal(0f, engine.Fade.Progress);
        Assert.Equal(7, host.RunFrames());
        Assert.Equal(1f, engine.Fade.Progress);
    }

    [Fact]
    public void APressOutside_DismissesThePopup_AndIsSwallowed()
    {
        var (engine, host) = Create();
        host.Pointer(InputAction.Pressed, 30, 20);
        host.Pointer(InputAction.Released, 30, 20);
        var closed = new List<DrawnComponent>();
        engine.Popups.PopupClosed += closed.Add;

        var press = host.Pointer(InputAction.Pressed, 150, 150);
        var release = host.Pointer(InputAction.Released, 150, 150);

        Assert.True(press.Handled);
        Assert.True(release.Handled);
        Assert.False(engine.Popups.HasActivePopups);
        Assert.Single(closed);
        Assert.Equal(KumikoColor.White, engine.Picked);
    }

    [Fact]
    public void Keyboard_TabMovesDrawnFocus_EnterOpens_AndThePopupTakesKeysFirst()
    {
        var (engine, host) = Create();
        var focusChanges = new List<KumikoFocusChangedEventArgs>();
        engine.Focus.FocusChanged += (_, e) => focusChanges.Add(e);

        host.Key(KumikoKey.Tab);
        host.Key(KumikoKey.Tab);
        Assert.Same(engine.Right, engine.Focus.FocusedComponent);
        Assert.Same(engine.Left, focusChanges[1].OldFocus);
        Assert.True(engine.Right.IsFocused);

        host.Key(KumikoKey.Enter);
        Assert.NotNull(engine.OpenPopup);

        Assert.True(host.Key(KumikoKey.Down).Handled);
        host.Key(KumikoKey.Enter);
        Assert.Equal(SwatchPickerEngine.Swatches[1], engine.Picked);
        Assert.Same(engine.Right, engine.Focus.FocusedComponent); // focus stays on the button
    }

    [Fact]
    public void PointerFeedback_IsKeyedOnTheControlsOwnTargets()
    {
        var (engine, host) = Create();
        int before = host.Invalidations;

        host.Pointer(InputAction.Hover, 120, 20, button: PointerButton.None);
        host.Pointer(InputAction.Hover, 130, 20, button: PointerButton.None); // same target: no redraw

        Assert.Equal(1, engine.Feedback.Hover);
        Assert.Equal(before + 1, host.Invalidations);

        host.Pointer(InputAction.Exited, 0, 0, button: PointerButton.None);
        Assert.True(engine.Feedback.IsNone(engine.Feedback.Hover));
    }

    [Fact]
    public void TheKernelPiecesAreAllPublic()
    {
        Type[] types =
        {
            typeof(PopupManager), typeof(PopupPlacement), typeof(DrawnFocusManager), typeof(KumikoFocusChangedEventArgs),
            typeof(PaintMemo), typeof(KumikoPointerFeedback<>), typeof(KumikoTransition),
        };
        Assert.All(types, t => Assert.True(t.IsPublic, t.Name));

        var paints = typeof(DrawnComponent).GetProperty("Paints", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.True(paints.GetMethod!.IsFamilyOrAssembly, "DrawnComponent.Paints is visible to subclasses in other assemblies");
        Assert.True(typeof(KumikoInputController).GetProperty("PopupManager")!.GetMethod!.IsPublic);
    }
}
