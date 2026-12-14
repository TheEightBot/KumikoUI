using KumikoUI.Core.Input;

namespace KumikoUI.Maui;

/// <summary>
/// Drawn tooltips (#344): a mouse or pen resting on a cell or header shows its full text (<see cref="CellTooltipMode"/>,
/// <see cref="HeaderTooltipMode"/>, <see cref="TooltipDelay"/>), and a long press can show it for a finger
/// (<see cref="ShowTooltipOnLongPress"/>). Deciding, measuring and drawing happen in Core; this file is the host
/// surface and the one-shot timer that runs the delay.
/// </summary>
public partial class KumikoDataGrid
{
    private ILongPressTimer? _tooltipTimer;
    private bool _tooltipTimerHooked;

    /// <summary>Identifies the <see cref="CellTooltipMode"/> bindable property.</summary>
    public static readonly BindableProperty CellTooltipModeProperty = BindableProperty.Create(
        nameof(CellTooltipMode), typeof(KumikoTooltipMode), typeof(KumikoDataGrid), KumikoTooltipMode.Never,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b).OnTooltipModeChanged(cell: true, (KumikoTooltipMode)n));

    /// <summary>
    /// When a cell shows a tooltip with its full text while a mouse or pen rests on it: never (the default), only when its
    /// text is cut off, or always. A column's <see cref="KumikoUI.Core.Models.KumikoColumn.TooltipMode"/> overrides it. A finger gets a tooltip
    /// only through <see cref="ShowTooltipOnLongPress"/>.
    /// </summary>
    public KumikoTooltipMode CellTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(CellTooltipModeProperty);
        set => SetValue(CellTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderTooltipMode"/> bindable property.</summary>
    public static readonly BindableProperty HeaderTooltipModeProperty = BindableProperty.Create(
        nameof(HeaderTooltipMode), typeof(KumikoTooltipMode), typeof(KumikoDataGrid), KumikoTooltipMode.Never,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b).OnTooltipModeChanged(cell: false, (KumikoTooltipMode)n));

    /// <summary>
    /// When a column header shows a tooltip while a mouse or pen rests on it: the column's
    /// <see cref="KumikoUI.Core.Models.KumikoColumn.HeaderTooltip"/>, else its header text (in <see cref="KumikoTooltipMode.WhenTruncated"/>
    /// mode only when that is cut off). Default <see cref="KumikoTooltipMode.Never"/>.
    /// </summary>
    public KumikoTooltipMode HeaderTooltipMode
    {
        get => (KumikoTooltipMode)GetValue(HeaderTooltipModeProperty);
        set => SetValue(HeaderTooltipModeProperty, value);
    }

    /// <summary>Identifies the <see cref="TooltipDelay"/> bindable property.</summary>
    public static readonly BindableProperty TooltipDelayProperty = BindableProperty.Create(
        nameof(TooltipDelay), typeof(TimeSpan), typeof(KumikoDataGrid), KumikoInputController.DefaultTooltipDelay,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._inputController.TooltipDelay = (TimeSpan)n);

    /// <summary>
    /// How long the pointer must rest on a cell or header before its tooltip shows. Moving within the same cell does
    /// not restart it. Default 600 ms; a negative value is treated as zero. In XAML: <c>0:0:0.6</c>.
    /// </summary>
    public TimeSpan TooltipDelay
    {
        get => (TimeSpan)GetValue(TooltipDelayProperty);
        set => SetValue(TooltipDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowTooltipOnLongPress"/> bindable property.</summary>
    public static readonly BindableProperty ShowTooltipOnLongPressProperty = BindableProperty.Create(
        nameof(ShowTooltipOnLongPress), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._inputController.ShowTooltipOnLongPress = (bool)n);

    /// <summary>
    /// Whether a long press with a finger or a pen shows the tooltip of the cell or header under it (while
    /// <see cref="CellTooltipMode"/> or <see cref="HeaderTooltipMode"/> allows one) in place of the context menu; it hides
    /// when the finger lifts. Default false: a long press stays the context menu.
    /// </summary>
    public bool ShowTooltipOnLongPress
    {
        get => (bool)GetValue(ShowTooltipOnLongPressProperty);
        set => SetValue(ShowTooltipOnLongPressProperty, value);
    }

    /// <summary>
    /// Raised just before a tooltip shows: set <see cref="KumikoTooltipOpeningEventArgs.Text"/> to show other text or
    /// <see cref="KumikoTooltipOpeningEventArgs.Cancel"/> to show none. It re-surfaces
    /// <see cref="KumikoInputController.TooltipOpening"/>.
    /// </summary>
    public event EventHandler<KumikoTooltipOpeningEventArgs>? TooltipOpening
    {
        add => _inputController.TooltipOpening += value;
        remove => _inputController.TooltipOpening -= value;
    }

    private void OnTooltipModeChanged(bool cell, KumikoTooltipMode mode)
    {
        if (cell) _inputController.CellTooltipMode = mode;
        else _inputController.HeaderTooltipMode = mode;
        if (mode == KumikoTooltipMode.Never || _tooltipTimerHooked) return;
        _tooltipTimerHooked = true;
        _inputController.TooltipTimerRequested += OnTooltipTimerRequested;
    }

    private void OnTooltipTimerRequested(int delayMs)
    {
        if (delayMs < 0)
        {
            _tooltipTimer?.Stop();
            return;
        }

        if (Dispatcher is null) return;
        _tooltipTimer ??= new MauiLongPressTimer(Dispatcher);
        _tooltipTimer.Start(TimeSpan.FromMilliseconds(delayMs), _inputController.TooltipTimerElapsed);
    }
}
