using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// The smallest drawn control, written against the engine contract alone: a colored surface that turns the color of
/// the last press's quadrant, cycles colors on Space, fades its alpha in over a few frames after each change, and
/// asks for a hand cursor while hovered.
/// </summary>
internal sealed class ColorSurfaceEngine : IKumikoControlEngine
{
    public static readonly KumikoColor[] Palette =
    {
        new(200, 40, 40), new(40, 160, 60), new(40, 80, 200), new(220, 180, 30),
    };

    private readonly KumikoPaint _fill = new();
    private IKumikoEngineHost? _host;
    private float _fade = 1f;
    private float _width, _height;

    public int ColorIndex { get; private set; }
    public KumikoColor BackgroundColor => KumikoColor.White;
    public bool IsEnabled { get; set; } = true;
    public bool NeedsFrames => _fade < 1f;
    public ITextInputSession? ActiveTextInput => null;
    public KumikoCursor Cursor { get; private set; }

    public void Attach(IKumikoEngineHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (ReferenceEquals(_host, host)) return;
        if (_host != null) throw new InvalidOperationException("Attached to another host.");
        _host = host;
        host.InvalidateFrame();
    }

    public void Detach() => _host = null;

    public void Render(IDrawingContext context, float width, float height)
    {
        _width = width;
        _height = height;
        var color = Palette[ColorIndex];
        _fill.Color = new KumikoColor(color.R, color.G, color.B, (byte)(255 * _fade));
        context.FillRect(new KumikoRect(0, 0, width, height), _fill);
    }

    public void HandlePointer(KumikoPointerEventArgs e)
    {
        if (!IsEnabled) return;
        switch (e.Action)
        {
            case InputAction.Pressed:
                int quadrant = (e.X >= _width / 2 ? 1 : 0) + (e.Y >= _height / 2 ? 2 : 0);
                SetColor(quadrant);
                e.Handled = true;
                break;
            case InputAction.Hover:
                SetCursor(KumikoCursor.Hand);
                break;
            case InputAction.Exited:
                SetCursor(KumikoCursor.Default);
                break;
        }
    }

    public void HandleKey(KumikoKeyEventArgs e)
    {
        if (!IsEnabled || !e.IsKeyDown || e.Key != KumikoKey.Space) return;
        SetColor((ColorIndex + 1) % Palette.Length);
        e.Handled = true;
    }

    public bool Tick(float frameIntervalMs)
    {
        if (_fade >= 1f) return false;
        _fade = Math.Min(1f, _fade + frameIntervalMs / 64f);
        _host?.InvalidateFrame();
        return _fade < 1f;
    }

    private void SetColor(int index)
    {
        ColorIndex = index;
        _fade = 0f;
        _host?.InvalidateFrame();
        _host?.RequestFrames();
    }

    private void SetCursor(KumikoCursor cursor)
    {
        if (Cursor == cursor) return;
        Cursor = cursor;
        _host?.SetCursor(cursor);
    }
}
