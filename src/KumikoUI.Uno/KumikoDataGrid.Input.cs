using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Phase 04 input wiring for <see cref="KumikoDataGrid"/>: keyboard and focus. Pointer input moved to the host kit's
/// base control (<see cref="KumikoControlHost"/>, #452), which routes it to the grid's engine. A fling hands over to
/// the frame loop in <c>KumikoDataGrid.Rendering.cs</c>, which steps the inertial scroller. WinUI delivers all of these as
/// routed events on the control itself; this partial adapts each to the platform-independent
/// <see cref="KumikoInputController"/> API (<c>HandlePointer</c> / <c>HandleKey</c> /
/// <c>UpdateInertialScroll</c>) that already owns the behavior.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates: <see cref="PointerPoint.Position"/> from <c>GetCurrentPoint(PointerOrigin)</c> is in logical
/// DIPs relative to the drawing surface — the same space and origin the renderer draws in — so hit-testing
/// aligns at every display scale with no extra conversion (unlike MAUI, which divides <c>SKTouch.Location</c>
/// by the canvas scale), and stays aligned if the surface is ever inset from the control (UNO-18).
/// </para>
/// <para>
/// Handlers are attached in <see cref="AttachInputHandlers"/> (from <c>OnLoaded</c>) and fully
/// removed in <see cref="DetachInputHandlers"/> (from <c>OnUnloaded</c>); the frame loop and the caret
/// timer are stopped on unload (<c>KumikoControlHost.Detach</c>) so nothing roots the page across navigation.
/// </para>
/// </remarks>
public partial class KumikoDataGrid
{
    // ── Touch-vs-mouse tracking ──
    // Tracks whether the last pointer press was a touch event. A mouse/pen press focuses the proxy;
    // a touch press does not (it would summon the soft keyboard on every tap). When a touch edit ends
    // the proxy keeps the focus and the soft keyboard is hidden explicitly (OnEditSessionCellEndEdit).
    private bool _lastPointerWasTouch;

    /// <summary>
    /// Attaches pointer + keyboard handlers. Called from <c>OnLoaded</c>. Idempotent — every
    /// handler is detached first so a re-load (Uno raises Loaded again on navigation back) never
    /// double-subscribes. (The control is made a tab stop once, in the constructor.)
    /// </summary>
    private void AttachInputHandlers()
    {
        // ── Keyboard ──
        // KeyDown is kept on the grid as a harmless fallback for tab-focus navigation. Printable
        // character input flows ONLY through the proxy's text changes — no CharacterReceived here,
        // which would double-fire on Windows (where CharacterReceived bubbles up from the focused
        // proxy to the grid, which would deliver every character twice).
        KeyDown -= OnKeyDown; KeyDown += OnKeyDown;
        LostFocus -= OnGridLostFocus; LostFocus += OnGridLostFocus; // KumikoDataGrid.RowEdit.cs

        // ── Text-input proxy and adapter (see KumikoDataGrid.Editing.cs) ──
        AttachInputProxy();

        // ── On-screen keyboard (see KumikoDataGrid.KeyboardAvoidance.cs) ──
        ObserveInputPane();
    }

    /// <summary>
    /// Detaches every pointer + keyboard handler.
    /// Called from <c>OnUnloaded</c> so no delegate roots this control across navigation.
    /// </summary>
    private void DetachInputHandlers()
    {
        KeyDown -= OnKeyDown;
        LostFocus -= OnGridLostFocus;

        // Detach the hidden TextBox proxy's events (see KumikoDataGrid.Editing.cs).
        TeardownInputProxy();
        StopObservingInputPane();
    }

    /// <summary>
    /// Mirrors <c>IsEnabled</c> into Core: a disabled grid does not select, sort, scroll, drag or
    /// edit, leaves pointer, wheel and key events unhandled for the page, and ends what was in progress.
    /// </summary>
    private void OnIsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e) => _host.SyncIsEnabled(IsEnabled);

    // ── Keyboard event handlers ──────────────────────────────────

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // A key the proxy TextBox left unhandled bubbles up here after OnProxyKeyDown already sent it to Core:
        // don't send it twice.
        if (ReferenceEquals(e.OriginalSource, _inputProxy)) return;

        var key = InputMapping.ToGridKey(e.Key, InputMapping.GetLiveModifiers());
        if (key == KumikoKey.None) return; // printable text comes through the proxy's text changes

        // KeyRoutedEventArgs.KeyboardModifiers is [NotImplemented] on the Uno Skia/WASM heads (the
        // source generator strips it from the public surface there), so read the live modifier
        // state instead — InputKeyboardSource.GetKeyStateForCurrentThread IS implemented on Skia.
        var evt = new KumikoKeyEventArgs
        {
            Key = key,
            Modifiers = InputMapping.GetLiveModifiers(),
            IsKeyDown = true,
        };
        _engine.HandleKey(evt);
        // A held arrow key repeating a spin button asks the host for frames through the engine
        if (evt.Handled)
        {
            e.Handled = true;
        }
        else if (key == KumikoKey.Tab)
        {
            // Core leaves Tab unhandled past the last/first tab stop: focus leaves the grid. Default focus
            // navigation from the grid would land on its own hidden proxy, so step past it explicitly.
            MoveFocusOutOfGrid(backwards: evt.HasShift);
            e.Handled = true;
        }
    }

}
