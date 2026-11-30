using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace KumikoUI.Uno;

/// <summary>
/// What a <see cref="KumikoControlHost"/> asks of the control that owns it (#452): the control itself and the few
/// decisions that depend on it, such as what a press means for keyboard focus. <see cref="KumikoDrawnView"/> shows the
/// defaults.
/// </summary>
internal interface IKumikoControlHostOwner
{
    /// <summary>The control: its pointer events, capture, <c>XamlRoot</c> and dispatcher.</summary>
    UserControl View { get; }

    /// <summary>Whether the control plays a short haptic for a gesture (the grid's <c>EnableHaptics</c>).</summary>
    bool HapticsEnabled { get; }

    /// <summary>Whether a caret is showing, so the caret-blink timer keeps redrawing.</summary>
    bool CaretShouldBlink { get; }

    /// <summary>Whether a drag is in progress, so the release after a long press drops it instead of canceling the press.</summary>
    bool IsDragging { get; }

    /// <summary>A pointer pressed the control; the engine has not seen the press yet.</summary>
    /// <param name="isTouch">Whether it is a finger (a mouse or pen otherwise).</param>
    void OnPointerPressing(bool isTouch);

    /// <summary>A pointer pressed the control and the engine handled the press.</summary>
    /// <param name="isTouch">Whether it was a finger (a mouse or pen otherwise).</param>
    void OnPointerPressed(bool isTouch);

    /// <summary>The engine asked for keyboard focus (a drawn text box took focus).</summary>
    void FocusKeyboardInput();

    /// <summary>The engine's active text input changed.</summary>
    void OnTextInputChanged();

    /// <summary>Shows <paramref name="cursor"/> over the control (<c>UIElement.ProtectedCursor</c> is the control's own).</summary>
    /// <param name="cursor">The platform cursor.</param>
    void ApplyCursor(InputCursor cursor);

    /// <summary>The surface was replaced: <see cref="KumikoControlHost.ActiveRenderMode"/> changed.</summary>
    void OnActiveRenderModeChanged();

    /// <summary>A frame was drawn, on the UI thread.</summary>
    void OnFrameRendered();
}
