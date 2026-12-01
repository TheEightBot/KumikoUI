using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// A host with no UI framework: it records what the engine asks for and drives the engine the way the MAUI and Uno
/// hosts do (paint on invalidation, tick once per frame while frames are requested).
/// </summary>
internal sealed class FakeEngineHost : IKumikoEngineHost
{
    public FakeEngineHost(IKumikoControlEngine engine, float width = 300, float height = 256)
    {
        Engine = engine;
        Width = width;
        Height = height;
    }

    public IKumikoControlEngine Engine { get; }
    public float Width { get; set; }
    public float Height { get; set; }

    public int Invalidations { get; private set; }
    public int FrameRequests { get; private set; }
    public int KeyboardFocusRequests { get; private set; }
    public int TextInputChanges { get; private set; }
    public List<KumikoCursor> Cursors { get; } = new();
    public List<KumikoHapticKind> Haptics { get; } = new();
    public bool FramesRunning { get; private set; }
    public IKumikoClipboard? Clipboard { get; set; }

    public void InvalidateFrame() => Invalidations++;

    public void RequestFrames()
    {
        FrameRequests++;
        FramesRunning = true;
    }

    public void SetCursor(KumikoCursor cursor) => Cursors.Add(cursor);
    public void PerformHaptic(KumikoHapticKind kind) => Haptics.Add(kind);
    public void RequestKeyboardFocus() => KeyboardFocusRequests++;
    public void TextInputChanged() => TextInputChanges++;

    public void Attach() => Engine.Attach(this);
    public void Detach() => Engine.Detach();

    /// <summary>Paints one frame and returns what it drew.</summary>
    public RecordingDrawingContext Paint()
    {
        var ctx = new RecordingDrawingContext();
        Engine.Render(ctx, Width, Height);
        return ctx;
    }

    /// <summary>Runs frames of <paramref name="frameMs"/> while the engine wants them, at most <paramref name="max"/>.</summary>
    /// <returns>The number of frames run.</returns>
    public int RunFrames(float frameMs = 16f, int max = 1000)
    {
        int frames = 0;
        while (FramesRunning && frames < max)
        {
            frames++;
            FramesRunning = Engine.Tick(frameMs);
        }
        return frames;
    }

    public KumikoPointerEventArgs Pointer(InputAction action, float x, float y, long timestampMs = 0,
        KumikoPointerDeviceType device = KumikoPointerDeviceType.Mouse, long pointerId = 0,
        PointerButton button = PointerButton.Primary, int clicks = 1)
    {
        var e = new KumikoPointerEventArgs
        {
            X = x, Y = y, Action = action, TimestampMs = timestampMs, DeviceType = device, PointerId = pointerId,
            Button = button, ClickCount = clicks,
        };
        Engine.HandlePointer(e);
        return e;
    }

    public KumikoKeyEventArgs Key(KumikoKey key, InputModifiers modifiers = InputModifiers.None, char? character = null)
    {
        var e = new KumikoKeyEventArgs { Key = key, Modifiers = modifiers, Character = character };
        Engine.HandleKey(e);
        return e;
    }
}
