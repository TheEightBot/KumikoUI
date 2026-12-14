namespace KumikoUI.Core.Input;

/// <summary>When a cell or header shows a tooltip while the pointer rests on it (#344).</summary>
public enum KumikoTooltipMode
{
    /// <summary>No tooltip.</summary>
    Never,

    /// <summary>
    /// A tooltip with the full text, only when the text does not fit: a single-line cell or header cut with an
    /// ellipsis, a wrapping column whose text needs more lines than the row shows. A cell that is not text (a check box,
    /// an image, a progress bar, a custom renderer) never qualifies; give it a tooltip with
    /// <see cref="Models.KumikoColumn.TooltipSelector"/> and <see cref="Always"/>.
    /// </summary>
    WhenTruncated,

    /// <summary>
    /// A tooltip whenever there is text for it: the column's <see cref="Models.KumikoColumn.TooltipSelector"/> text, else the
    /// cell's display text, or for a header <see cref="Models.KumikoColumn.HeaderTooltip"/>, else its text.
    /// </summary>
    Always,
}
