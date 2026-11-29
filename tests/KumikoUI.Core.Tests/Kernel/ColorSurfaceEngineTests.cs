using KumikoUI.Core.Input;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// A control other than the grid, written against the engine contract alone, runs on the same fake host (#444).
/// </summary>
public class ColorSurfaceEngineTests
{
    private static (ColorSurfaceEngine Engine, FakeEngineHost Host) Create()
    {
        var engine = new ColorSurfaceEngine();
        var host = new FakeEngineHost(engine, 200, 100);
        host.Attach();
        host.Paint();
        return (engine, host);
    }

    [Fact]
    public void Render_FillsTheSurface()
    {
        var (_, host) = Create();

        var fill = Assert.Single(host.Paint().Fills);

        Assert.Equal(new KumikoRect(0, 0, 200, 100), fill.Rect);
    }

    [Fact]
    public void Press_PicksTheQuadrantColor_AndFadesItInOverFrames()
    {
        var (engine, host) = Create();

        var e = host.Pointer(InputAction.Pressed, 150, 80);

        Assert.True(e.Handled);
        Assert.Equal(3, engine.ColorIndex);
        Assert.True(host.FramesRunning);
        Assert.Equal(0, Assert.Single(host.Paint().Fills).Color.A);

        Assert.Equal(4, host.RunFrames());
        var color = Assert.Single(host.Paint().Fills).Color;
        Assert.Equal(ColorSurfaceEngine.Palette[3], color);
        Assert.False(engine.NeedsFrames);
    }

    [Fact]
    public void Space_CyclesTheColor()
    {
        var (engine, host) = Create();

        var e = host.Key(KumikoKey.Space);

        Assert.True(e.Handled);
        Assert.Equal(1, engine.ColorIndex);
    }

    [Fact]
    public void Hover_AsksForAHandCursor_AndLeavingResetsIt()
    {
        var (_, host) = Create();

        host.Pointer(InputAction.Hover, 10, 10, button: PointerButton.None);
        host.Pointer(InputAction.Exited, 10, 10, button: PointerButton.None);

        Assert.Equal(new[] { KumikoCursor.Hand, KumikoCursor.Default }, host.Cursors);
    }

    [Fact]
    public void Disabled_IgnoresInput()
    {
        var (engine, host) = Create();
        engine.IsEnabled = false;

        Assert.False(host.Pointer(InputAction.Pressed, 150, 80).Handled);
        Assert.False(host.Key(KumikoKey.Space).Handled);
        Assert.Equal(0, engine.ColorIndex);
    }
}
