using KumikoUI.Core.Input;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// Content zoom (#412): the grid drawn larger or smaller as a whole, in code or by pinch and Ctrl or Command with the
/// wheel. Core's <c>KumikoGridEngine</c> scales the frame and the pointer positions; what this host places over the
/// grid (the native text input, the on-screen keyboard's inset) converts through the helpers here.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _pushingZoom;
    private double _requestedZoom = 1d;

    private void InitializeZoom() => _inputController.ZoomChanged += OnControllerZoomChanged;

    /// <summary>Identifies the <see cref="ZoomFactor"/> bindable property.</summary>
    public static readonly BindableProperty ZoomFactorProperty = BindableProperty.Create(
        nameof(ZoomFactor), typeof(double), typeof(KumikoDataGrid), 1d, BindingMode.TwoWay,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            if (view._pushingZoom) return;
            view._inputController.ZoomFactor = (float)view._requestedZoom;
        },
        coerceValue: (b, v) => ((KumikoDataGrid)b).LimitZoom((double)v));

    // Limited here and not by writing back: MAUI applies a write-back only after the change (and ZoomChanged) is over.
    // The controller still gets the value asked for, so XAML may set ZoomFactor before a wider MaxZoom.
    private double LimitZoom(double value)
    {
        if (double.IsNaN(value)) value = 1d;
        _requestedZoom = value;
        double max = _inputController.MaxZoom, min = Math.Min(_inputController.MinZoom, max);
        return Math.Clamp(value, min, max);
    }

    /// <summary>
    /// How much the grid's whole content is magnified: 1 (the default) draws it at its style's sizes, 2 twice as large.
    /// Rows, headers, editors, popups, scroll bars and text scale alike, and star columns fit the area again. Two-way:
    /// it follows the user's zoom gestures, and setting it zooms, keeping the first visible row and column in place. It
    /// is limited to <see cref="MinZoom"/> and <see cref="MaxZoom"/>, after which the property reads the limited value.
    /// Row heights, column widths, <see cref="VerticalOffset"/> and <see cref="HorizontalOffset"/> stay in unzoomed
    /// units.
    /// </summary>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Identifies the <see cref="MinZoom"/> bindable property.</summary>
    public static readonly BindableProperty MinZoomProperty = BindableProperty.Create(
        nameof(MinZoom), typeof(double), typeof(KumikoDataGrid), 0.5d,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._inputController.MinZoom = (float)(double)n);

    /// <summary>
    /// The smallest <see cref="ZoomFactor"/>, 0.5 by default and at least 0.1. When it is larger than
    /// <see cref="MaxZoom"/>, <see cref="MaxZoom"/> wins.
    /// </summary>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxZoom"/> bindable property.</summary>
    public static readonly BindableProperty MaxZoomProperty = BindableProperty.Create(
        nameof(MaxZoom), typeof(double), typeof(KumikoDataGrid), 3d,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._inputController.MaxZoom = (float)(double)n);

    /// <summary>The largest <see cref="ZoomFactor"/>, 3 by default and at most 10.</summary>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowZoomGestures"/> bindable property.</summary>
    public static readonly BindableProperty AllowZoomGesturesProperty = BindableProperty.Create(
        nameof(AllowZoomGestures), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._inputController.AllowZoomGestures = (bool)n);

    /// <summary>
    /// Whether the user can zoom with a two-finger or trackpad pinch, and with the mouse wheel while Ctrl or Command is
    /// held, about the point under the fingers or the pointer. False by default: a second finger is then ignored and
    /// Ctrl with the wheel scrolls.
    /// </summary>
    public bool AllowZoomGestures
    {
        get => (bool)GetValue(AllowZoomGesturesProperty);
        set => SetValue(AllowZoomGesturesProperty, value);
    }

    /// <summary>Raised after <see cref="ZoomFactor"/> changes, by a gesture or in code.</summary>
    public event EventHandler? ZoomChanged;

    private void OnControllerZoomChanged(object? sender, EventArgs e)
    {
        PushZoomFactor();
        ZoomChanged?.Invoke(this, EventArgs.Empty);
    }

    private void PushZoomFactor()
    {
        float zoom = _inputController.ZoomFactor;
        if (_pushingZoom || ((float)ZoomFactor).Equals(zoom)) return;
        _pushingZoom = true;
        try { ZoomFactor = zoom; }
        finally { _pushingZoom = false; }
    }

    /// <summary>A rectangle of the drawn grid (an editor, a popup) in the control's own units.</summary>
    private KumikoRect ToControlUnits(KumikoRect rect)
    {
        float zoom = _inputController.ZoomFactor;
        return new KumikoRect(rect.X * zoom, rect.Y * zoom, rect.Width * zoom, rect.Height * zoom);
    }

    /// <summary>A length or position measured in the control's own units, in the drawn grid's units.</summary>
    private float ToGridUnits(double value) => (float)(value / _inputController.ZoomFactor);
}
