using KumikoUI.Core.Input;
using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Kernel;

/// <summary>
/// The contract between a drawn control and the host that puts it on screen. A control implements it once, in Core,
/// and every host (MAUI, Uno, a custom SkiaSharp surface, the fake host in the tests) drives it the same way: the host
/// owns the surface, the frame loop and the platform input, and the engine owns everything drawn and every decision
/// about input. Engine code never references a host type; what it needs from the host it asks for through
/// <see cref="IKumikoEngineHost"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Lifetime.</b> The host calls <see cref="Attach"/> when its view is connected to the platform and
/// <see cref="Detach"/> when it is torn down; an engine may be attached and detached many times (navigation away and
/// back), but to one host at a time. While detached, an engine still renders and handles input, but asks nothing of
/// any host.
/// </para>
/// <para>
/// <b>Frames.</b> The host calls <see cref="Render"/> whenever it paints, at the surface's logical size. When the
/// engine changes what it would draw it calls <see cref="IKumikoEngineHost.InvalidateFrame"/>. When it has work that
/// advances with time (a fling, an animation) it calls <see cref="IKumikoEngineHost.RequestFrames"/>, and the host
/// then calls <see cref="Tick"/> once per platform frame until it returns false.
/// </para>
/// <para>
/// <b>Threading.</b> Every member is called on the host's UI thread. Coordinates are logical units (device-independent
/// pixels) from the top-left of the control.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IKumikoControlEngine
{
    /// <summary>
    /// Connects the engine to <paramref name="host"/>, which it then asks for redraws, frames, the cursor, haptics,
    /// keyboard focus and the clipboard. Attaching to the host already attached does nothing.
    /// </summary>
    /// <param name="host">The host's services.</param>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The engine is attached to another host.</exception>
    void Attach(IKumikoEngineHost host);

    /// <summary>
    /// Disconnects the engine from its host: it stops asking the host for anything and drops the reference, so the
    /// host can be collected. Detaching an engine that is not attached does nothing.
    /// </summary>
    void Detach();

    /// <summary>The color the host clears its surface to before <see cref="Render"/> (and behind the control).</summary>
    KumikoColor BackgroundColor { get; }

    /// <summary>
    /// Whether the control responds to the user. While false, pointer and key events are ignored and left
    /// unhandled. Hosts mirror their own enabled state here.
    /// </summary>
    bool IsEnabled { get; set; }

    /// <summary>
    /// Draws one frame into <paramref name="context"/>, which covers a <paramref name="width"/> by
    /// <paramref name="height"/> area in logical units with its origin at the control's top-left. The steady-state
    /// frame should allocate nothing.
    /// </summary>
    /// <param name="context">The drawing context of the frame; the host owns and disposes it.</param>
    /// <param name="width">The control's width, in logical units.</param>
    /// <param name="height">The control's height, in logical units.</param>
    void Render(IDrawingContext context, float width, float height);

    /// <summary>
    /// Handles one pointer event (press, move, release, hover, wheel, exit, cancel), already normalized to Core's
    /// types. The engine sets <see cref="KumikoPointerEventArgs.Handled"/> when it used the event.
    /// </summary>
    /// <remarks>
    /// Hosts forward every pointer, each with a stable <see cref="KumikoPointerEventArgs.PointerId"/> from its press to
    /// its release, and leave it to the engine to choose: an engine with single-pointer input ignores the pointers
    /// after the first (the grid does), and one that opts in to multi-pointer gestures
    /// (<c>AcceptsMultiplePointers</c>) feeds them all to a <see cref="KumikoGestureRecognizer"/>.
    /// </remarks>
    /// <param name="e">The pointer event, in logical units.</param>
    void HandlePointer(KumikoPointerEventArgs e);

    /// <summary>
    /// Whether the engine takes part in multi-pointer gestures, usually through a <see cref="KumikoGestureRecognizer"/>.
    /// False by default: the host then treats the first pointer down as the press in progress, and the ones after it
    /// only carry their id and position. Hosts read it on every press, so an engine may change it at any time; a
    /// gesture that has started ends the way it began.
    /// </summary>
    /// <remarks>
    /// While true, every pointer gets the same treatment: it is captured, keeps its buttons and modifier keys, and
    /// reaches the engine as one press, its moves, and one release or cancel. The host claims each press from the
    /// platform even when the engine leaves it unhandled (a recognizer does not know yet whether it starts a gesture),
    /// raises a long press or a double tap only for a pointer pressed alone, and cancels every pointer when the platform
    /// cancels one.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    bool AcceptsMultiplePointers => false;

    /// <summary>
    /// Handles one key event, already normalized to <see cref="KumikoKey"/>. The engine sets
    /// <see cref="KumikoKeyEventArgs.Handled"/> when it used the event, so the host can let the platform have the rest.
    /// </summary>
    /// <param name="e">The key event.</param>
    void HandleKey(KumikoKeyEventArgs e);

    /// <summary>
    /// Whether the engine has work that advances with time and wants <see cref="Tick"/> on the next frame. Hosts may
    /// read it after an input event or a frame; the engine also calls <see cref="IKumikoEngineHost.RequestFrames"/>
    /// when such work starts.
    /// </summary>
    bool NeedsFrames { get; }

    /// <summary>
    /// Advances the engine's time-based work (flings, autoscroll, transitions, editor animations) by
    /// <paramref name="frameIntervalMs"/>. Called once per platform frame while frames are requested; it allocates
    /// nothing and asks for a redraw itself when something moved.
    /// </summary>
    /// <param name="frameIntervalMs">The measured time since the previous frame, in milliseconds.</param>
    /// <returns>Whether the engine wants another frame.</returns>
    bool Tick(float frameIntervalMs);

    /// <summary>
    /// The text-input surface that has the keyboard, for the host's native text-input adapter and caret blink, or
    /// null when nothing is being typed into. When it changes the engine calls
    /// <see cref="IKumikoEngineHost.TextInputChanged"/>.
    /// </summary>
    ITextInputSession? ActiveTextInput { get; }

    /// <summary>The mouse cursor the engine wants over the pointer's last position.</summary>
    KumikoCursor Cursor { get; }
}
