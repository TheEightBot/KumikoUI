using KumikoUI.Core.Input;
using SkiaSharp.Views.Maui;
#if MACCATALYST || IOS
using Foundation;
using UIKit;
#endif

namespace KumikoUI.Maui;

/// <summary>
/// Pointers for an engine that takes part in multi-pointer gestures (#448): SkiaSharp's touch events go through the
/// shared <see cref="KumikoMultiPointerInput"/> instead of the single-pointer bookkeeping.
/// </summary>
internal sealed partial class KumikoControlHost
{
    private KumikoMultiPointerInput? _multiPointer; // created by the first press of an engine that opted in

    /// <summary>
    /// Sends a contact event to an engine that accepts multiple pointers. False when the single-pointer path takes it:
    /// the engine did not opt in (or opted in during a press that path is following), or the event is no contact.
    /// </summary>
    private bool TryDispatchMultiPointer(SKTouchEventArgs e, InputAction action, PointerButton button,
        KumikoPointerDeviceType deviceType, float x, float y)
    {
        if (action is not (InputAction.Pressed or InputAction.Moved or InputAction.Released or InputAction.Cancelled))
            return false;
        // The choice is made by the first press and holds until the last pointer is up
        bool gestureInProgress = _multiPointer is { Count: > 0 };
        if (!gestureInProgress && (!_engine.AcceptsMultiplePointers || _pressedPointerId != null)) return false;

        var input = _multiPointer ??= new KumikoMultiPointerInput(new MauiLongPressTimer(_owner.View.Dispatcher),
            _engine.HandlePointer, () => _owner.IsDragging);
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // Keyboard focus and the on-screen keyboard follow the first pointer, as on the single-pointer path
        if (action == InputAction.Pressed && input.IsFirstPress(e.Id, deviceType, nowMs))
            _owner.OnPointerPressed(x, y);
        else if (action == InputAction.Released && input.Count == 1 && input.IsDown(e.Id))
            _owner.OnPointerReleased(x, y);

        e.Handled = input.Dispatch(new KumikoPointerEventArgs
        {
            X = x,
            Y = y,
            Action = action,
            Button = button,
            Modifiers = GetPointerModifiers(),
            PointerId = e.Id,
            DeviceType = deviceType,
            TimestampMs = nowMs,
        }, canLongPress: button == PointerButton.Primary);

        if (action == InputAction.Moved)
            ReassertPlatformCursor(); // keeps the resize cursor through a drag on Catalyst
        return true;
    }

#if MACCATALYST || IOS
    private const float PinchNotchScale = 1.1f; // the recognizer's default zoom of one wheel notch

    private UIPinchGestureRecognizer? _nativePinchGesture;
    private float _nativePinchScale = 1f; // the recognizer's scale at the last step

    /// <summary>
    /// Listens for a trackpad pinch (Mac Catalyst, an iPad with a trackpad), which UIKit reports to no touch handler.
    /// It reaches the engine as a wheel scroll with Control held, the way Windows and browsers report one. Fingers on
    /// the screen are not its business: they arrive as touches.
    /// </summary>
    private void SetupNativePinch(UIView view)
    {
        if (_nativePinchGesture != null) return;
        _nativePinchGesture = new UIPinchGestureRecognizer(HandleNativePinch)
        {
            AllowedTouchTypes = Array.Empty<NSNumber>(), // indirect pinches only
            ShouldBegin = _ => _engine.IsEnabled && _engine.AcceptsMultiplePointers,
        };
        view.AddGestureRecognizer(_nativePinchGesture);
    }

    private void TeardownNativePinch(UIView? view)
    {
        if (_nativePinchGesture == null) return;
        view?.RemoveGestureRecognizer(_nativePinchGesture);
        _nativePinchGesture = null;
    }

    private void HandleNativePinch(UIPinchGestureRecognizer recognizer)
    {
        if (recognizer.State is not (UIGestureRecognizerState.Began or UIGestureRecognizerState.Changed)) return;
        // A step from the last scale: UIKit counts from the start of a trackpad pinch, whatever Scale is set to meanwhile
        if (recognizer.State == UIGestureRecognizerState.Began) _nativePinchScale = 1f;
        float total = (float)recognizer.Scale, scale = total / _nativePinchScale;
        if (!(total > 0) || scale == 1f) return;
        _nativePinchScale = total;

        var location = recognizer.LocationInView(recognizer.View);
        DispatchScroll((float)location.X, (float)location.Y, 0, MathF.Log(scale) / MathF.Log(PinchNotchScale),
            KumikoScrollUnit.Notches, InputModifiers.Control);
    }
#endif
}
