using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>The grid driven only through <see cref="IKumikoControlEngine"/> by a host with no UI framework (#444).</summary>
public class KumikoGridEngineTests
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
    }

    private static (KumikoGridEngine Engine, FakeEngineHost Host) Create(int rows = 50)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name), Width = 150 },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Item.Age), Width = 100, ColumnType = KumikoColumnType.Numeric },
        });
        source.SetItems(Enumerable.Range(0, rows).Select(i => new Item { Name = $"N{i:D2}", Age = 20 + i }).ToList());
        var engine = new KumikoGridEngine(source);
        var host = new FakeEngineHost(engine);
        host.Attach();
        host.Paint();
        return (engine, host);
    }

    private static float RowY(KumikoGridEngine engine, int row) =>
        engine.Style.HeaderHeight + row * engine.Style.RowHeight + engine.Style.RowHeight / 2;

    [Fact]
    public void Render_DrawsTheHeaderAndRows_AtTheHostSize()
    {
        var (engine, host) = Create();
        host.Width = 320;
        host.Height = 200;

        var ctx = host.Paint();

        Assert.Equal(320, engine.Scroll.ViewportWidth);
        Assert.Equal(200, engine.Scroll.ViewportHeight);
        Assert.Single(ctx.TextsEqual("Name"));
        Assert.NotEmpty(ctx.TextsEqual("N00"));
        Assert.Equal(0, ctx.SaveDepth);
        Assert.Equal(engine.Style.BackgroundColor, engine.BackgroundColor);
    }

    [Fact]
    public void Attach_AsksForAPaint_AndTheSameHostTwiceIsANoOp()
    {
        var source = new KumikoSource();
        var engine = new KumikoGridEngine(source);
        var host = new FakeEngineHost(engine);

        engine.Attach(host);
        engine.Attach(host);

        Assert.Same(host, engine.Host);
        Assert.Equal(1, host.Invalidations);
    }

    [Fact]
    public void Attach_ToASecondHost_Throws()
    {
        var (engine, _) = Create();
        var other = new FakeEngineHost(engine);

        Assert.Throws<InvalidOperationException>(() => engine.Attach(other));
    }

    [Fact]
    public void Tap_SelectsTheRow_AndAsksForARedraw()
    {
        var (engine, host) = Create();
        int before = host.Invalidations;

        var press = host.Pointer(InputAction.Pressed, 50, RowY(engine, 2));
        host.Pointer(InputAction.Released, 50, RowY(engine, 2));

        Assert.True(press.Handled);
        Assert.Equal(2, engine.Selection.CurrentCell.Row);
        Assert.True(host.Invalidations > before);
    }

    [Fact]
    public void ArrowKey_MovesTheCurrentRow()
    {
        var (engine, host) = Create();
        engine.Selection.CurrentCell = new CellPosition(3, 0);

        var e = host.Key(KumikoKey.Down);

        Assert.True(e.Handled);
        Assert.Equal(4, engine.Selection.CurrentCell.Row);
    }

    [Fact]
    public void Fling_RequestsFrames_AndTicksUntilItStops()
    {
        var (engine, host) = Create(rows: 500);
        var touch = KumikoPointerDeviceType.Touch;
        host.Pointer(InputAction.Pressed, 100, 220, 100, touch);
        for (int i = 1; i <= 4; i++)
            host.Pointer(InputAction.Moved, 100, 220f - 30f * i, 100L + i * 16L, touch);
        float atRelease = engine.Scroll.OffsetY;

        host.Pointer(InputAction.Released, 100, 100, 200, touch);

        Assert.True(engine.NeedsFrames);
        Assert.True(host.FramesRunning);
        int frames = host.RunFrames();
        Assert.InRange(frames, 2, 999);
        Assert.False(engine.NeedsFrames);
        Assert.True(engine.Scroll.OffsetY > atRelease);
    }

    [Fact]
    public void Hover_OverAResizeGrip_SetsTheHostCursor()
    {
        var (engine, host) = Create();

        host.Pointer(InputAction.Hover, 150, engine.Style.HeaderHeight / 2, button: PointerButton.None);

        Assert.Equal(KumikoCursor.ResizeHorizontal, engine.Cursor);
        Assert.Equal(KumikoCursor.ResizeHorizontal, Assert.Single(host.Cursors));
    }

    [Fact]
    public void TouchDragOfAColumnHeader_AsksForHaptics()
    {
        var (engine, host) = Create();
        float y = engine.Style.HeaderHeight / 2;
        var touch = KumikoPointerDeviceType.Touch;

        host.Pointer(InputAction.Pressed, 60, y, 0, touch);
        host.Pointer(InputAction.Moved, 100, y, 16, touch);
        host.Pointer(InputAction.Moved, 200, y, 32, touch);
        host.Pointer(InputAction.Released, 200, y, 48, touch);

        Assert.Equal(new[] { KumikoHapticKind.DragStart, KumikoHapticKind.Drop }, host.Haptics);
    }

    [Fact]
    public void BeginningAnEdit_ReportsTheTextInputChange_AndEndingItReportsAgain()
    {
        var (engine, host) = Create();
        engine.Selection.CurrentCell = new CellPosition(0, 0);

        host.Key(KumikoKey.F2);
        host.Paint();

        Assert.NotNull(engine.ActiveTextInput);
        Assert.Equal(1, host.TextInputChanges);

        host.Key(KumikoKey.Escape);

        Assert.Null(engine.ActiveTextInput);
        Assert.Equal(2, host.TextInputChanges);
    }

    [Fact]
    public void Clipboard_ComesFromTheHost_WhileAttached()
    {
        var source = new KumikoSource();
        var engine = new KumikoGridEngine(source);
        var clipboard = new MemoryClipboard();
        var host = new FakeEngineHost(engine) { Clipboard = clipboard };

        host.Attach();
        Assert.Same(clipboard, engine.InputController.Clipboard);

        host.Detach();
        Assert.Null(engine.InputController.Clipboard);
    }

    [Fact]
    public void Detach_StopsForwardingToTheHost()
    {
        var (engine, host) = Create();
        host.Detach();
        int before = host.Invalidations;

        host.Pointer(InputAction.Pressed, 50, RowY(engine, 2));
        host.Pointer(InputAction.Released, 50, RowY(engine, 2));
        host.Pointer(InputAction.Hover, 150, engine.Style.HeaderHeight / 2, button: PointerButton.None);

        Assert.Null(engine.Host);
        Assert.Equal(before, host.Invalidations);
        Assert.Empty(host.Cursors);
        Assert.Equal(2, engine.Selection.CurrentCell.Row); // still works detached
    }

    [Fact]
    public void IsEnabled_False_IgnoresInput()
    {
        var (engine, host) = Create();
        engine.IsEnabled = false;

        var press = host.Pointer(InputAction.Pressed, 50, RowY(engine, 2));

        Assert.False(press.Handled);
        Assert.False(engine.InputController.IsEnabled);
    }

    [Fact]
    public void SettingTheStyle_GivesItToTheEditSession_AndRedraws()
    {
        var (engine, host) = Create();
        int before = host.Invalidations;
        var style = new KumikoStyle { BackgroundColor = new KumikoColor(1, 2, 3) };

        engine.Style = style;

        Assert.Same(style, engine.EditSession.Style);
        Assert.Equal(style.BackgroundColor, engine.BackgroundColor);
        Assert.True(host.Invalidations > before);
    }

    [Fact]
    public void TheConstructor_ConnectsTheRendererAndController()
    {
        var engine = new KumikoGridEngine(new KumikoSource());

        Assert.Same(engine.InputController, engine.Renderer.InputController);
        Assert.Same(engine.EditSession, engine.InputController.EditSession);
    }

    private sealed class MemoryClipboard : IKumikoClipboard
    {
        public string? Text { get; private set; }
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }
}
