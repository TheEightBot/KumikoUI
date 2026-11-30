using KumikoUI.Core.Kernel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KumikoUI.Uno;

/// <summary>
/// The minimal drawn control on Uno (#452): a control that hosts any <see cref="IKumikoControlEngine"/> on a
/// <see cref="KumikoControlHost"/>, with the host kit's defaults (keyboard focus on a mouse or pen press, haptics on).
/// A new control family builds its Uno control the same way, over its own engine.
/// </summary>
internal sealed partial class KumikoDrawnView : UserControl, IKumikoControlHostOwner
{
    private readonly Grid _root = new();
    private readonly KumikoControlHost _host;

    /// <summary>Creates the view over <paramref name="engine"/>.</summary>
    /// <param name="engine">The control's engine.</param>
    /// <param name="renderMode">The surface to draw on.</param>
    public KumikoDrawnView(IKumikoControlEngine engine, KumikoRenderMode renderMode = KumikoRenderMode.Auto)
    {
        ArgumentNullException.ThrowIfNull(engine);
        IsTabStop = true;
        _host = new KumikoControlHost(this, _root, engine, renderMode);
        Content = _root;
        Loaded += (_, _) => _host.Attach();
        Unloaded += (_, _) => _host.Detach();
        IsEnabledChanged += (_, _) => _host.SyncIsEnabled(IsEnabled);
    }

    /// <summary>The host the view draws through.</summary>
    internal KumikoControlHost Host => _host;

    /// <summary>The engine the view hosts.</summary>
    public IKumikoControlEngine Engine => _host.Engine;

    UserControl IKumikoControlHostOwner.View => this;
    bool IKumikoControlHostOwner.HapticsEnabled => true;
    bool IKumikoControlHostOwner.CaretShouldBlink => _host.Engine.ActiveTextInput != null;
    bool IKumikoControlHostOwner.IsDragging => false;
    void IKumikoControlHostOwner.OnPointerPressing(bool isTouch) { }

    void IKumikoControlHostOwner.OnPointerPressed(bool isTouch)
    {
        if (!isTouch) Focus(FocusState.Pointer);
    }

    void IKumikoControlHostOwner.FocusKeyboardInput() => Focus(FocusState.Programmatic);

    void IKumikoControlHostOwner.OnTextInputChanged()
    {
        if (_host.Engine.ActiveTextInput != null) _host.StartCursorBlinkTimer();
        else _host.StopCursorBlinkTimer();
    }

    void IKumikoControlHostOwner.ApplyCursor(InputCursor cursor) => ProtectedCursor = cursor;
    void IKumikoControlHostOwner.OnActiveRenderModeChanged() { }
    void IKumikoControlHostOwner.OnFrameRendered() { }
}
