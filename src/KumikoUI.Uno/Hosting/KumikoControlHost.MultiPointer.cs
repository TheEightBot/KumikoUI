using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Pointers for an engine that takes part in multi-pointer gestures (#448): the owner's routed pointer events go through
/// the shared <see cref="KumikoMultiPointerInput"/> instead of the single-pointer bookkeeping, and every pointer is
/// captured, not only the first.
/// </summary>
internal sealed partial class KumikoControlHost
{
    private KumikoMultiPointerInput? _multiPointer; // created by the first press of an engine that opted in

    // The choice is made by the first press and holds until the last pointer is up
    private bool UsesMultiPointer =>
        _multiPointer is { Count: > 0 } || (_engine.AcceptsMultiplePointers && _pressedPointerId == null);

    /// <summary>Handles a press for an engine that accepts multiple pointers; false when the single-pointer path takes it.</summary>
    private bool TryPressMultiPointer(PointerRoutedEventArgs e, PointerPoint point)
    {
        if (!UsesMultiPointer) return false;

        var input = _multiPointer ??= new KumikoMultiPointerInput(new DispatcherLongPressTimer(), _engine.HandlePointer,
            () => _owner.IsDragging);
        var evt = ToCorePointer(e, point, InputAction.Pressed, clickCount: 1);
        bool first = input.IsFirstPress(evt.PointerId, evt.DeviceType, evt.TimestampMs);
        bool touch = evt.DeviceType == KumikoPointerDeviceType.Touch;

        _owner.View.CapturePointer(e.Pointer);
        if (first) _owner.OnPointerPressing(touch); // before the engine sees the press: an edit it starts may read it
        e.Handled = input.Dispatch(evt, canLongPress: evt.DeviceType != KumikoPointerDeviceType.Mouse);
        if (first) _owner.OnPointerPressed(touch);
        return true;
    }

    /// <summary>
    /// Sends a move, release or cancel to an engine that accepts multiple pointers; false when the single-pointer path
    /// takes it.
    /// </summary>
    private bool TryDispatchMultiPointer(PointerRoutedEventArgs e, PointerPoint point, InputAction action)
    {
        if (!UsesMultiPointer) return false;
        if (_multiPointer is { } input) e.Handled = input.Dispatch(ToCorePointer(e, point, action, clickCount: 1), canLongPress: false);
        return true;
    }
}
