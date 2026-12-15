using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// What a <see cref="KumikoControlHost"/> asks of the control that owns it (#451): the view it lives in and the few
/// decisions that depend on the control, such as what a press means for keyboard focus. A simple control implements
/// them with the defaults <see cref="KumikoDrawnView"/> uses.
/// </summary>
internal interface IKumikoControlHostOwner
{
    /// <summary>The control's view: its dispatcher, handler and size.</summary>
    ContentView View { get; }

    /// <summary>Whether the control plays a short haptic for a gesture (the grid's <c>EnableHaptics</c>).</summary>
    bool HapticsEnabled { get; }

    /// <summary>Whether a caret is showing, so the caret-blink timer keeps redrawing.</summary>
    bool CaretShouldBlink { get; }

    /// <summary>Whether a caret blink must redraw the whole frame (a frame-time overlay is on).</summary>
    bool CaretRedrawsWholeFrame { get; }

    /// <summary>Whether a drag is in progress, so the release after a long press drops it instead of canceling the press.</summary>
    bool IsDragging { get; }

    /// <summary>The area a caret can blink in, in logical units, as the last frame placed it; false when there is none.</summary>
    /// <param name="area">The caret area.</param>
    /// <returns>Whether there is a caret area on screen.</returns>
    bool TryGetCaretArea(out KumikoRect area);

    /// <summary>A pointer pressed the control, before the press reaches the engine.</summary>
    /// <param name="x">The press position's x, in logical units.</param>
    /// <param name="y">The press position's y, in logical units.</param>
    void OnPointerPressed(float x, float y);

    /// <summary>The pressed pointer was released, before the release reaches the engine.</summary>
    /// <param name="x">The release position's x, in logical units.</param>
    /// <param name="y">The release position's y, in logical units.</param>
    void OnPointerReleased(float x, float y);

    /// <summary>The engine asked for keyboard focus (a drawn text box took focus).</summary>
    void FocusKeyboardInput();

    /// <summary>The engine's active text input changed.</summary>
    void OnTextInputChanged();

    /// <summary>The surface was replaced: <see cref="KumikoControlHost.ActiveRenderMode"/> changed.</summary>
    void OnActiveRenderModeChanged();

    /// <summary>
    /// The surface has another native view: connected with the control, replaced with the render mode, or taken away (null).
    /// </summary>
    /// <param name="platformView">The native view, or null.</param>
    void OnCanvasPlatformViewChanged(object? platformView);

    /// <summary>A frame was drawn or recorded, on the UI thread.</summary>
    void OnFrameRendered();
}
