using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Input;

/// <summary>
/// A platform-free multi-pointer gesture recognizer for drawn controls that opt in (#448): a pan from one pointer, a
/// pinch with its focal point and a two-finger pan from two, a wheel pan, Ctrl or Command with the wheel zooming about
/// the pointer, and a fling with velocity that coasts on the same <see cref="InertialScroller"/> physics the grid uses.
/// Feed it every pointer event with a stable <see cref="KumikoPointerEventArgs.PointerId"/> through
/// <see cref="Process"/>, and call <see cref="Tick"/> from the control's frame tick while <see cref="IsFlinging"/>.
/// It allocates nothing.
/// </summary>
/// <remarks>
/// The grid does not use it: its single-pointer behavior is unchanged. A pointer beyond the second is tracked but does
/// not take part in the gesture. Hover moves are ignored.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoGestureRecognizer
{
    private const int MaxPointers = 10;

    private readonly IKumikoGestureHandler _handler;
    private readonly InertialScroller _fling = new();
    private readonly long[] _ids = new long[MaxPointers];
    private readonly float[] _xs = new float[MaxPointers];
    private readonly float[] _ys = new float[MaxPointers];
    private int _count;

    private bool _panning, _pinching;
    private float _pressX, _pressY;
    private float _lastFocalX, _lastFocalY, _lastDistance;

    /// <summary>Creates a recognizer that reports to <paramref name="handler"/>.</summary>
    /// <param name="handler">Receives the recognized gestures.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is null.</exception>
    public KumikoGestureRecognizer(IKumikoGestureHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    /// <summary>How far one pointer must move before a pan starts, in logical units. Default 8.</summary>
    public float PanSlop { get; set; } = 8f;

    /// <summary>The zoom factor of one wheel notch with Ctrl or Command held. Default 1.1.</summary>
    public float ZoomPerNotch { get; set; } = 1.1f;

    /// <summary>The pixels one wheel notch pans. Default 48.</summary>
    public float PixelsPerNotch { get; set; } = 48f;

    /// <summary>The fling physics, shared with the grid's scrolling (<see cref="ScrollSettings"/>).</summary>
    public ScrollSettings ScrollSettings
    {
        get => _fling.Settings;
        set => _fling.Settings = value ?? new ScrollSettings();
    }

    /// <summary>The number of pointers down.</summary>
    public int PointerCount => _count;

    /// <summary>Whether a fling is coasting; call <see cref="Tick"/> once per frame while it is.</summary>
    public bool IsFlinging => _fling.IsActive;

    /// <summary>Whether a pan or a pinch is in progress.</summary>
    public bool IsActive => _panning || _pinching;

    /// <summary>
    /// Feeds one pointer event. Presses, moves, releases and cancels are tracked by
    /// <see cref="KumikoPointerEventArgs.PointerId"/>; a wheel event pans or zooms at once.
    /// </summary>
    /// <param name="e">The pointer event, in control coordinates.</param>
    /// <returns>Whether the event took part in a gesture (the control may then set it handled).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="e"/> is null.</exception>
    public bool Process(KumikoPointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        switch (e.Action)
        {
            case InputAction.Pressed: return Press(e);
            case InputAction.Moved: return Move(e);
            case InputAction.Released: return Release(e);
            // A cancel ends the gesture for every pointer; one for a pointer that is not down (a host reports the
            // capture a release gave up) must not stop the fling that release started
            case InputAction.Cancelled: return IndexOf(e.PointerId) >= 0 && Cancel(e.TimestampMs);
            case InputAction.Scroll: return Wheel(e);
            default: return false;
        }
    }

    /// <summary>Advances a fling by <paramref name="frameIntervalMs"/>, raising a <see cref="KumikoGestureKind.Pan"/> step, and <see cref="KumikoGestureKind.Ended"/> when it stops.</summary>
    /// <param name="frameIntervalMs">The time since the previous frame, in milliseconds.</param>
    /// <returns>Whether the fling is still coasting.</returns>
    public bool Tick(float frameIntervalMs)
    {
        if (!_fling.IsActive) return false;
        var (dx, dy) = _fling.Update(frameIntervalMs);
        if (!InertialScroller.IsZero(dx) || !InertialScroller.IsZero(dy))
            Raise(KumikoGestureKind.Pan, _lastFocalX, _lastFocalY, dx, dy, 1f, 0);
        if (_fling.IsActive) return true;
        Raise(KumikoGestureKind.Ended, _lastFocalX, _lastFocalY, 0, 0, 1f, 0);
        return false;
    }

    /// <summary>
    /// Stops a fling where it is (a content edge reached) and raises <see cref="KumikoGestureKind.Ended"/> if one was
    /// coasting.
    /// </summary>
    public void StopFling()
    {
        if (!_fling.IsActive) return;
        _fling.Reset();
        Raise(KumikoGestureKind.Ended, _lastFocalX, _lastFocalY, 0, 0, 1f, 0);
    }

    /// <summary>Forgets every pointer and stops a fling, raising <see cref="KumikoGestureKind.Cancelled"/> if a gesture was in progress.</summary>
    public void Reset() => Cancel(0);

    private bool Press(KumikoPointerEventArgs e)
    {
        StopFling(); // a press catches a coasting fling
        int i = IndexOf(e.PointerId);
        if (i < 0)
        {
            if (_count == MaxPointers) return false;
            i = _count++;
            _ids[i] = e.PointerId;
        }
        _xs[i] = e.X;
        _ys[i] = e.Y;

        if (_count == 1)
        {
            _pressX = e.X;
            _pressY = e.Y;
            _lastFocalX = e.X;
            _lastFocalY = e.Y;
            _fling.Reset();
            _fling.TrackVelocity(0, 0, e.TimestampMs);
            return false; // a tap is not a gesture until it moves
        }

        if (_count == 2) BeginPinch(e.TimestampMs);
        return true;
    }

    private bool Move(KumikoPointerEventArgs e)
    {
        int i = IndexOf(e.PointerId);
        if (i < 0) return false;
        _xs[i] = e.X;
        _ys[i] = e.Y;
        if (i >= 2) return _pinching; // a third finger takes no part

        if (_pinching)
        {
            Focal(out float fx, out float fy, out float distance);
            float scale = _lastDistance > 0 && distance > 0 ? distance / _lastDistance : 1f;
            float dx = fx - _lastFocalX, dy = fy - _lastFocalY;
            _fling.TrackVelocity(dx, dy, e.TimestampMs);
            _lastFocalX = fx;
            _lastFocalY = fy;
            _lastDistance = distance;
            Raise(KumikoGestureKind.Pinch, fx, fy, dx, dy, scale, e.TimestampMs);
            return true;
        }

        if (!_panning)
        {
            float mx = e.X - _pressX, my = e.Y - _pressY;
            if (mx * mx + my * my < PanSlop * PanSlop) return false;
            _panning = true;
            _lastFocalX = e.X;
            _lastFocalY = e.Y;
            Raise(KumikoGestureKind.PanStarted, e.X, e.Y, 0, 0, 1f, e.TimestampMs);
            // Only the slop is lost, however far past it the first move is; the catch-up is no sample of the speed
            float kept = 1f - PanSlop / MathF.Sqrt(mx * mx + my * my);
            if (kept > 0 && _panning) Raise(KumikoGestureKind.Pan, e.X, e.Y, mx * kept, my * kept, 1f, e.TimestampMs);
            return true;
        }

        float px = e.X - _lastFocalX, py = e.Y - _lastFocalY;
        _fling.TrackVelocity(px, py, e.TimestampMs);
        _lastFocalX = e.X;
        _lastFocalY = e.Y;
        Raise(KumikoGestureKind.Pan, e.X, e.Y, px, py, 1f, e.TimestampMs);
        return true;
    }

    private bool Release(KumikoPointerEventArgs e)
    {
        int i = IndexOf(e.PointerId);
        if (i < 0) return false;
        bool wasGesture = _panning || _pinching;
        RemoveAt(i);

        if (_pinching && _count == 1)
        {
            // Back to one finger: it pans on from where it is, without a jump
            _pinching = false;
            _panning = true;
            _lastFocalX = _xs[0];
            _lastFocalY = _ys[0];
            return true;
        }

        if (_count > 0)
        {
            if (_pinching && i < 2) BeginPinch(e.TimestampMs); // a third finger became one of the two
            return wasGesture;
        }

        _panning = _pinching = false;
        if (!wasGesture) return false;

        _fling.StartFling(e.TimestampMs);
        if (_fling.IsActive)
        {
            Raise(KumikoGestureKind.Fling, _lastFocalX, _lastFocalY, 0, 0, 1f, e.TimestampMs,
                _fling.VelocityX, _fling.VelocityY);
            return true;
        }

        Raise(KumikoGestureKind.Ended, _lastFocalX, _lastFocalY, 0, 0, 1f, e.TimestampMs);
        return true;
    }

    private bool Cancel(long timestampMs)
    {
        bool active = _panning || _pinching || _fling.IsActive;
        _count = 0;
        _panning = _pinching = false;
        _fling.Reset();
        if (active) Raise(KumikoGestureKind.Cancelled, _lastFocalX, _lastFocalY, 0, 0, 1f, timestampMs);
        return active;
    }

    private bool Wheel(KumikoPointerEventArgs e)
    {
        StopFling();
        if ((e.Modifiers & (InputModifiers.Control | InputModifiers.Meta)) != 0)
        {
            float notches = e.ScrollUnit == KumikoScrollUnit.Pixels ? e.ScrollDeltaY / PixelsPerNotch : e.ScrollDeltaY;
            if (InertialScroller.IsZero(notches)) return false;
            // Wheel up (positive) zooms in
            Raise(KumikoGestureKind.Zoom, e.X, e.Y, 0, 0, MathF.Pow(ZoomPerNotch, notches), e.TimestampMs);
            return true;
        }

        float dx = e.GetScrollPixelsX(PixelsPerNotch), dy = e.GetScrollPixelsY(PixelsPerNotch);
        if (InertialScroller.IsZero(dx) && InertialScroller.IsZero(dy)) return false;
        Raise(KumikoGestureKind.Pan, e.X, e.Y, dx, dy, 1f, e.TimestampMs);
        return true;
    }

    private void BeginPinch(long timestampMs)
    {
        _panning = false;
        _pinching = true;
        Focal(out _lastFocalX, out _lastFocalY, out _lastDistance);
        _fling.Reset();
        _fling.TrackVelocity(0, 0, timestampMs);
        Raise(KumikoGestureKind.PinchStarted, _lastFocalX, _lastFocalY, 0, 0, 1f, timestampMs);
    }

    private void Focal(out float x, out float y, out float distance)
    {
        x = (_xs[0] + _xs[1]) / 2f;
        y = (_ys[0] + _ys[1]) / 2f;
        float dx = _xs[1] - _xs[0], dy = _ys[1] - _ys[0];
        distance = MathF.Sqrt(dx * dx + dy * dy);
    }

    private int IndexOf(long id)
    {
        for (int i = 0; i < _count; i++)
            if (_ids[i] == id) return i;
        return -1;
    }

    private void RemoveAt(int i)
    {
        for (int j = i; j < _count - 1; j++)
        {
            _ids[j] = _ids[j + 1];
            _xs[j] = _xs[j + 1];
            _ys[j] = _ys[j + 1];
        }
        _count--;
    }

    private void Raise(KumikoGestureKind kind, float fx, float fy, float dx, float dy, float scale, long timestampMs,
        float vx = 0, float vy = 0)
    {
        var gesture = new KumikoGesture(kind, fx, fy, dx, dy, scale, vx, vy, _count, timestampMs);
        _handler.OnGesture(in gesture);
    }
}
