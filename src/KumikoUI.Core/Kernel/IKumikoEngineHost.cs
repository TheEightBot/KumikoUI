using KumikoUI.Core.Input;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Kernel;

/// <summary>
/// What a drawn control's engine (<see cref="IKumikoControlEngine"/>) may ask of the host that puts it on screen.
/// Each host implements it once and serves every control; the engine never sees the host's own types.
/// </summary>
/// <remarks>
/// Every member except <see cref="InvalidateFrame"/> is called on the UI thread. A host that cannot provide a service
/// (no haptics on a desktop, no clipboard in a test) implements the member as a no-op.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IKumikoEngineHost
{
    /// <summary>
    /// Asks for the control to be painted again; requests coalesce into one paint per frame. It can be called from
    /// any thread (an image finishing a load, a command's <c>CanExecuteChanged</c>), so the host marshals to its UI
    /// thread when needed.
    /// </summary>
    void InvalidateFrame();

    /// <summary>
    /// Asks the host to call <see cref="IKumikoControlEngine.Tick"/> once per platform frame until it returns false.
    /// Asking again while frames run does nothing more.
    /// </summary>
    void RequestFrames();

    /// <summary>Shows <paramref name="cursor"/> over the control (a no-op where there is no mouse cursor).</summary>
    /// <param name="cursor">The cursor the engine wants.</param>
    void SetCursor(KumikoCursor cursor);

    /// <summary>
    /// Plays a short haptic confirmation of <paramref name="kind"/>, if the platform has haptics and the host's own
    /// setting allows it.
    /// </summary>
    /// <param name="kind">What the user just did.</param>
    void PerformHaptic(KumikoHapticKind kind);

    /// <summary>
    /// Asks for platform keyboard focus, for example to show the on-screen keyboard because a drawn text box took
    /// focus.
    /// </summary>
    void RequestKeyboardFocus();

    /// <summary>
    /// Tells the host that <see cref="IKumikoControlEngine.ActiveTextInput"/> changed (a text box took or lost focus),
    /// so it reconnects its native text-input adapter and starts or stops the caret blink.
    /// </summary>
    void TextInputChanged();

    /// <summary>The platform clipboard, or null when the host has none.</summary>
    IKumikoClipboard? Clipboard { get; }
}
