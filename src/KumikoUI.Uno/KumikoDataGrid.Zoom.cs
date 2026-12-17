using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Content zoom (#412): the grid drawn larger or smaller as a whole, in code or by pinch and Ctrl or Command with the
/// wheel. Core's <c>KumikoGridEngine</c> scales the frame and the pointer positions; what this host measures in the
/// control's units (the on-screen keyboard's inset, a column chooser's anchor) is converted here.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _pushingZoom;

    private void InitializeZoom() => _inputController.ZoomChanged += OnControllerZoomChanged;

    /// <summary>Identifies the <see cref="ZoomFactor"/> dependency property.</summary>
    public static readonly DependencyProperty ZoomFactorProperty = DependencyProperty.Register(
        nameof(ZoomFactor), typeof(double), typeof(KumikoDataGrid),
        new PropertyMetadata(1d, (d, e) =>
        {
            var view = (KumikoDataGrid)d;
            if (view._pushingZoom) return;
            view._inputController.ZoomFactor = (float)(double)e.NewValue;
            view.PushZoomFactor(); // the value the limits allow
        }));

    /// <summary>
    /// How much the grid's whole content is magnified: 1 (the default) draws it at its style's sizes, 2 twice as large.
    /// Rows, headers, editors, popups, scroll bars and text scale alike, and star columns fit the area again. Bind it
    /// with <c>Mode=TwoWay</c>: it follows the user's zoom gestures, and setting it zooms, keeping the first visible row
    /// and column in place. It is limited to <see cref="MinZoom"/> and <see cref="MaxZoom"/>, after which the property reads the limited value.
    /// Row heights, column widths, <see cref="VerticalOffset"/> and <see cref="HorizontalOffset"/> stay in unzoomed
    /// units.
    /// </summary>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Identifies the <see cref="MinZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MinZoomProperty = DependencyProperty.Register(
        nameof(MinZoom), typeof(double), typeof(KumikoDataGrid),
        new PropertyMetadata(0.5d, (d, e) => ((KumikoDataGrid)d)._inputController.MinZoom = (float)(double)e.NewValue));

    /// <summary>
    /// The smallest <see cref="ZoomFactor"/>, 0.5 by default and at least 0.1. When it is larger than
    /// <see cref="MaxZoom"/>, <see cref="MaxZoom"/> wins.
    /// </summary>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MaxZoomProperty = DependencyProperty.Register(
        nameof(MaxZoom), typeof(double), typeof(KumikoDataGrid),
        new PropertyMetadata(3d, (d, e) => ((KumikoDataGrid)d)._inputController.MaxZoom = (float)(double)e.NewValue));

    /// <summary>The largest <see cref="ZoomFactor"/>, 3 by default and at most 10.</summary>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowZoomGestures"/> dependency property.</summary>
    public static readonly DependencyProperty AllowZoomGesturesProperty = DependencyProperty.Register(
        nameof(AllowZoomGestures), typeof(bool), typeof(KumikoDataGrid),
        new PropertyMetadata(false, (d, e) =>
        {
            var grid = (KumikoDataGrid)d;
            grid._inputController.AllowZoomGestures = grid._host.ZoomsWithWheel = (bool)e.NewValue;
        }));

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

    /// <summary>A length or position measured in the control's own units, in the drawn grid's units.</summary>
    private float ToGridUnits(double value) => (float)(value / _inputController.ZoomFactor);
}
