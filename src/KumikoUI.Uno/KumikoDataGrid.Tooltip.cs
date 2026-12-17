using Microsoft.UI.Xaml;
using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;

namespace KumikoUI.Uno;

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

    /// <summary>Identifies the <see cref="CellTooltipMode"/> dependency property.</summary>
    public static readonly DependencyProperty CellTooltipModeProperty =
        DependencyProperty.Register(
            nameof(CellTooltipMode), typeof(KumikoTooltipMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoTooltipMode.Never,
                (d, e) => ((KumikoDataGrid)d).OnTooltipModeChanged(cell: true, (KumikoTooltipMode)e.NewValue)));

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

    /// <summary>Identifies the <see cref="HeaderTooltipMode"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderTooltipModeProperty =
        DependencyProperty.Register(
            nameof(HeaderTooltipMode), typeof(KumikoTooltipMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoTooltipMode.Never,
                (d, e) => ((KumikoDataGrid)d).OnTooltipModeChanged(cell: false, (KumikoTooltipMode)e.NewValue)));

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

    /// <summary>Identifies the <see cref="TooltipDelay"/> dependency property.</summary>
    public static readonly DependencyProperty TooltipDelayProperty =
        DependencyProperty.Register(
            nameof(TooltipDelay), typeof(TimeSpan), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoInputController.DefaultTooltipDelay, (d, e) => ((KumikoDataGrid)d)._inputController.TooltipDelay = (TimeSpan)e.NewValue));

    /// <summary>
    /// How long the pointer must rest on a cell or header before its tooltip shows. Moving within the same cell does
    /// not restart it. Default 600 ms; a negative value is treated as zero. In XAML: <c>0:0:0.6</c>.
    /// </summary>
    public TimeSpan TooltipDelay
    {
        get => (TimeSpan)GetValue(TooltipDelayProperty);
        set => SetValue(TooltipDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowTooltipOnLongPress"/> dependency property.</summary>
    public static readonly DependencyProperty ShowTooltipOnLongPressProperty =
        DependencyProperty.Register(
            nameof(ShowTooltipOnLongPress), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(false, (d, e) => ((KumikoDataGrid)d)._inputController.ShowTooltipOnLongPress = (bool)e.NewValue));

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

        _tooltipTimer ??= new DispatcherLongPressTimer();
        _tooltipTimer.Start(TimeSpan.FromMilliseconds(delayMs), _inputController.TooltipTimerElapsed);
    }
}
