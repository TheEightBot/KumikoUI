using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// Content zoom (#412). A view transform, not a style change: KumikoGridEngine (in Kernel/KumikoGridEngine.Zoom.cs)
// scales the drawing context by ZoomFactor, lays the grid out in a viewport of the control's size divided by it, and
// divides pointer positions by it before this controller sees them. So everything here and in the renderer stays in
// grid units, where a row is RowHeight tall at any zoom; only what leaves for the app in control units is multiplied.
public sealed partial class KumikoInputController
{
    private const float SmallestZoom = 0.1f, LargestZoom = 10f;
    private const float DefaultMinZoom = 0.5f, DefaultMaxZoom = 3f;

    private float _requestedZoom = 1f;
    private float _zoomFactor = 1f;
    private float _minZoom = DefaultMinZoom;
    private float _maxZoom = DefaultMaxZoom;

    /// <summary>
    /// How much the grid's whole content is magnified: 1 (the default) draws it at its style's sizes, 2 twice as large
    /// with half as many rows and columns in view. It scales everything the grid draws alike (rows, headers, editors,
    /// popups, scroll bars, text), and star columns fit the smaller or larger area again. Setting it keeps the first
    /// visible row and column in place; a value outside <see cref="MinZoom"/> and <see cref="MaxZoom"/> is limited to
    /// them, and one that is not a number counts as 1. It works whether or not <see cref="AllowZoomGestures"/> is on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sizes and offsets in the grid's API stay in unzoomed units: <see cref="ScrollState"/>, row heights, column widths
    /// and <see cref="KumikoHitTester"/> mean the same at any zoom. Positions the events report
    /// (<see cref="CellTapped"/>, <see cref="HeaderTapped"/>, <see cref="ContextRequested"/>) are where the pointer was
    /// in the control.
    /// </para>
    /// <para>
    /// <see cref="Kernel.KumikoGridEngine"/>, and so the MAUI and Uno grids, applies the factor. A host that calls
    /// <see cref="HandlePointer"/> and the renderer itself has to scale its canvas by it, set the viewport of the
    /// <see cref="ScrollState"/> to its size divided by it, and divide pointer positions by it.
    /// </para>
    /// </remarks>
    public float ZoomFactor
    {
        get => _zoomFactor;
        set
        {
            _requestedZoom = float.IsNaN(value) ? 1f : value;
            ApplyZoom();
        }
    }

    /// <summary>
    /// The smallest <see cref="ZoomFactor"/>, 0.5 by default. Values below 0.1 count as 0.1. When it is larger than
    /// <see cref="MaxZoom"/>, <see cref="MaxZoom"/> wins.
    /// </summary>
    public float MinZoom
    {
        get => _minZoom;
        set
        {
            _minZoom = float.IsNaN(value) ? DefaultMinZoom : Math.Clamp(value, SmallestZoom, LargestZoom);
            ApplyZoom();
        }
    }

    /// <summary>The largest <see cref="ZoomFactor"/>, 3 by default. Values above 10 count as 10.</summary>
    public float MaxZoom
    {
        get => _maxZoom;
        set
        {
            _maxZoom = float.IsNaN(value) ? DefaultMaxZoom : Math.Clamp(value, SmallestZoom, LargestZoom);
            ApplyZoom();
        }
    }

    /// <summary>
    /// Whether the user can zoom: a pinch with two fingers, a trackpad pinch, and the mouse wheel with Ctrl or Command
    /// held, each about the point under the fingers or the pointer. False by default, when a second finger is ignored and
    /// Ctrl with the wheel scrolls.
    /// </summary>
    public bool AllowZoomGestures { get; set; }

    /// <summary>Raised after <see cref="ZoomFactor"/> changes, by a gesture, in code or through its limits.</summary>
    public event EventHandler? ZoomChanged;

    // The requested factor is kept, so limits set after it (attribute order in XAML) still let it through
    private void ApplyZoom()
    {
        float zoom = Math.Clamp(_requestedZoom, Math.Min(_minZoom, _maxZoom), _maxZoom);
        if (zoom.Equals(_zoomFactor)) return;
        _zoomFactor = zoom;
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        Redraw();
    }

    /// <summary>Whether a drag is in progress that a change of zoom would pull out from under the pointer.</summary>
    internal bool IsDragBlockingZoom =>
        _isDraggingColumn || _isDraggingRow || _isResizingColumn || _scrollBarPress != ScrollBarAxis.None;

    /// <summary>Whether a pointer is down.</summary>
    internal bool IsPressInProgress => _isPointerDown;

    /// <summary>
    /// Ends the press in progress as a cancel does, so a pan, a hold or a tap does not continue under a pinch, and stops
    /// a fling, also the one that canceling a pan starts.
    /// </summary>
    internal void CancelPressForZoom(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (_isPointerDown)
        {
            HandlePointer(new KumikoPointerEventArgs
            {
                Action = InputAction.Cancelled, PointerId = _activePointerId, TimestampMs = _activePointerLastMs,
                DeviceType = KumikoPointerDeviceType.Touch, Button = _pressButton,
            }, scroll, selection, style, dataSource);
        }
        StopFlingForZoom();
    }

    /// <summary>Stops a fling where it is.</summary>
    internal void StopFlingForZoom() => _inertialScroller.Reset();

    /// <summary>A position in grid units as the event arguments report it, in the control's own units.</summary>
    private float ToControl(float gridUnits) => gridUnits * _zoomFactor;

    /// <summary>A point event arguments carry, back in grid units.</summary>
    private KumikoPoint ToGridPoint(float controlX, float controlY) => new(controlX / _zoomFactor, controlY / _zoomFactor);
}
