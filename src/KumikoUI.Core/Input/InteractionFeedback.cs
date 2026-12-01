using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Something the grid draws hover and pressed feedback on (#101): a header, its filter icon, a grouping panel chip or
/// its remove button, a group header's chevron, or a control inside a cell (a check box, an action button).
/// </summary>
/// <param name="Region">
/// <see cref="HitRegion.HeaderCell"/>, <see cref="HitRegion.HeaderFilterIcon"/>, <see cref="HitRegion.GroupPanelChip"/>,
/// <see cref="HitRegion.GroupPanelChipRemove"/>, <see cref="HitRegion.GroupHeaderRow"/> (its chevron) or
/// <see cref="HitRegion.Cell"/>; <see cref="HitRegion.None"/> for nothing.
/// </param>
/// <param name="Row">The visible row of a group header or cell, else -1.</param>
/// <param name="Column">The column index of a header, filter icon or cell, else -1.</param>
/// <param name="Group">The group description index of a chip, else -1.</param>
/// <param name="Control">The control inside a cell (an action button's index; 0 for a check box), else -1.</param>
internal readonly record struct FeedbackTarget(HitRegion Region, int Row, int Column, int Group, int Control)
{
    /// <summary>No target.</summary>
    public static readonly FeedbackTarget None = new(HitRegion.None, -1, -1, -1, -1);

    /// <summary>Whether this is no target.</summary>
    public bool IsNone => Region == HitRegion.None;
}

/// <summary>
/// The grid's <see cref="KumikoPointerFeedback{TTarget}"/>, keyed on <see cref="FeedbackTarget"/>: the pointer feedback the controller keeps for the renderer to draw (#101): what the mouse hovers, what is pressed
/// and whether the pointer is still over it, and where the pointer is (for controls inside a cell). The controller
/// asks for a redraw only when a target changes, not on every move. Targets that depend on the scroll position (headers,
/// group rows, cells) are drawn only while the grid has not scrolled since they were set.
/// </summary>
internal sealed class InteractionFeedback : KumikoPointerFeedback<FeedbackTarget>
{
    public InteractionFeedback() : base(FeedbackTarget.None)
    {
    }

    // The scroll offsets when the targets were set
    private float _scrollX, _scrollY;

    /// <summary>Whether the targets were set at these scroll offsets (else row and column targets are stale).</summary>
    public bool IsCurrent(ScrollState scroll) =>
        MathF.Abs(scroll.OffsetX - _scrollX) < 0.5f && MathF.Abs(scroll.OffsetY - _scrollY) < 0.5f;

    /// <summary>Sets the hovered target; true when it changed or the grid scrolled under it (a redraw is needed).</summary>
    public bool SetHover(FeedbackTarget target, float x, float y, ScrollState scroll)
    {
        bool stale = !target.IsNone && !IsCurrent(scroll);
        bool changed = SetHover(target, x, y) || stale;
        _scrollX = scroll.OffsetX;
        _scrollY = scroll.OffsetY;
        return changed;
    }

    /// <summary>Starts a press on <paramref name="target"/>; true when that changed what is drawn.</summary>
    public bool BeginPress(FeedbackTarget target, float x, float y, ScrollState scroll)
    {
        bool changed = BeginPress(target, x, y);
        _scrollX = scroll.OffsetX;
        _scrollY = scroll.OffsetY;
        return changed;
    }
}
