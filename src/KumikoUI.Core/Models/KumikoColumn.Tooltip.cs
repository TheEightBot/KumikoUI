using KumikoUI.Core.Input;

namespace KumikoUI.Core.Models;

// Drawn tooltips (#344): what this column's cells and header show when the pointer rests on them.
public partial class KumikoColumn
{
    private KumikoTooltipMode? _tooltipMode;
    private Func<object, string?>? _tooltipSelector;
    private string? _headerTooltip;

    /// <summary>
    /// When this column's cells show a tooltip. Null (the default) follows the grid's
    /// <see cref="KumikoInputController.CellTooltipMode"/>; set it to give this column its own mode.
    /// </summary>
    public KumikoTooltipMode? TooltipMode
    {
        get => _tooltipMode;
        set => SetField(ref _tooltipMode, value);
    }

    /// <summary>
    /// The tooltip text of a cell, from its row's data item (a hint such as "Overdue since 3 May"). Null (the default)
    /// shows the cell's display text. A null result shows no tooltip for that row. It runs on the UI thread when a
    /// tooltip is about to show, never per frame. In <see cref="KumikoTooltipMode.WhenTruncated"/> mode the text is
    /// still only shown when the cell's own text is cut.
    /// </summary>
    public Func<object, string?>? TooltipSelector
    {
        get => _tooltipSelector;
        set => SetField(ref _tooltipSelector, value);
    }

    /// <summary>
    /// The tooltip text of this column's header ("Net of returns"). Null (the default) shows the header text itself,
    /// which in <see cref="KumikoTooltipMode.WhenTruncated"/> mode only appears when the header is cut. A header tooltip
    /// follows the grid's <see cref="KumikoInputController.HeaderTooltipMode"/>.
    /// </summary>
    public string? HeaderTooltip
    {
        get => _headerTooltip;
        set => SetField(ref _headerTooltip, value);
    }
}
