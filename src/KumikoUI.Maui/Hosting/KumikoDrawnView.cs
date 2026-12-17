using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// The minimal drawn control on MAUI (#451): a view that hosts any <see cref="IKumikoControlEngine"/> on a
/// <see cref="KumikoControlHost"/>, with the host kit's defaults (keyboard focus on press, no caret area of its own,
/// haptics on). A new control family builds its MAUI control the same way, over its own engine.
/// </summary>
internal sealed class KumikoDrawnView : ContentView, IKumikoControlHostOwner
{
    private readonly Grid _root = new();
    private readonly KumikoControlHost _host;
    private bool _attached;

    /// <summary>Creates the view over <paramref name="engine"/>.</summary>
    /// <param name="engine">The control's engine.</param>
    /// <param name="renderMode">The surface to draw on.</param>
    public KumikoDrawnView(IKumikoControlEngine engine, KumikoRenderMode renderMode = KumikoRenderMode.Auto)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _host = new KumikoControlHost(this, _root, engine, renderMode);
        Content = _root;
    }

    /// <summary>The host the view draws through.</summary>
    internal KumikoControlHost Host => _host;

    /// <summary>The engine the view hosts.</summary>
    public IKumikoControlEngine Engine => _host.Engine;

    /// <summary>Raised when the engine's active text input changes, for a native text-input adapter.</summary>
    public event EventHandler? TextInputChanged;

    /// <inheritdoc/>
    protected override void OnHandlerChanging(HandlerChangingEventArgs args)
    {
        base.OnHandlerChanging(args);
        if (args.OldHandler != null && _attached)
        {
            _attached = false;
            _host.Detach();
        }
    }

    /// <inheritdoc/>
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler != null && !_attached)
        {
            _attached = true;
            _host.Attach();
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == IsEnabledProperty.PropertyName)
            _host.SyncIsEnabled(IsEnabled);
    }

    ContentView IKumikoControlHostOwner.View => this;
    bool IKumikoControlHostOwner.HapticsEnabled => true;
    bool IKumikoControlHostOwner.CaretShouldBlink => _host.Engine.ActiveTextInput != null;
    bool IKumikoControlHostOwner.CaretRedrawsWholeFrame => true;
    bool IKumikoControlHostOwner.IsDragging => false;

    bool IKumikoControlHostOwner.TryGetCaretArea(out KumikoRect area)
    {
        area = KumikoRect.Empty;
        return false;
    }

    void IKumikoControlHostOwner.OnPointerPressed(float x, float y)
    {
#if WINDOWS || MACCATALYST
        Focus();
#endif
    }

    void IKumikoControlHostOwner.OnPointerReleased(float x, float y) { }
    void IKumikoControlHostOwner.FocusKeyboardInput() => Focus();

    void IKumikoControlHostOwner.OnTextInputChanged()
    {
        if (_host.Engine.ActiveTextInput != null) _host.StartCursorBlinkTimer();
        else _host.StopCursorBlinkTimer();
        TextInputChanged?.Invoke(this, EventArgs.Empty);
    }

    void IKumikoControlHostOwner.OnActiveRenderModeChanged() { }
    void IKumikoControlHostOwner.OnFrameRendered() { }

    void IKumikoControlHostOwner.OnCanvasPlatformViewChanged(object? platformView) { }
}
