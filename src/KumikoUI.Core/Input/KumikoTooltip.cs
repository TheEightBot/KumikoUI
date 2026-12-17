using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

/// <summary>
/// The state of the drawn tooltip (#344): the cell or header the pointer rests on, whether its delay ran out, and, once
/// shown, its text and rectangle. Owned by <see cref="KumikoInputController"/>; the renderer resolves and draws it.
/// </summary>
internal sealed class KumikoTooltip
{
    /// <summary>Whether a target is armed: the pointer rests on a cell or header that can show a tooltip.</summary>
    internal bool HasTarget;

    /// <summary>What the target is: <see cref="HitRegion.Cell"/> or <see cref="HitRegion.HeaderCell"/>.</summary>
    internal HitRegion Region;

    /// <summary>The target's visible row (-1 for a header).</summary>
    internal int Row = -1;

    /// <summary>The target's column index.</summary>
    internal int Column = -1;

    /// <summary>Where the pointer was when it settled on the target, in viewport coordinates.</summary>
    internal float PointerX, PointerY;

    /// <summary>The delay ran out: the next frame decides whether to show.</summary>
    internal bool ResolvePending;

    /// <summary>A finger's long press asked for it: the tooltip hides when the finger lifts.</summary>
    internal bool FromTouch;

    /// <summary>Whether the tooltip is on screen.</summary>
    internal bool IsVisible;

    /// <summary>The text shown.</summary>
    internal string? Text;

    /// <summary>The tooltip's rectangle, in viewport coordinates.</summary>
    internal KumikoRect Bounds;

    /// <summary>The scroll offsets when it was shown: a view that moved hides it.</summary>
    internal float ShownScrollX, ShownScrollY;

    /// <summary>The row's data item when it was shown (a cell tooltip): another item at the row hides it.</summary>
    internal object? ShownItem;

    /// <summary>The target a hide left alone until the pointer moves to another one (Escape, a click, a key).</summary>
    internal bool HasSuppressed;
    internal HitRegion SuppressedRegion;
    internal int SuppressedRow = -1, SuppressedColumn = -1;

    /// <summary>Whether the armed target is (<paramref name="region"/>, <paramref name="row"/>, <paramref name="column"/>).</summary>
    internal bool IsTarget(HitRegion region, int row, int column) =>
        HasTarget && Region == region && Row == row && Column == column;

    /// <summary>Forgets the target and the shown tooltip (not the suppressed target).</summary>
    internal void Clear()
    {
        HasTarget = false;
        ResolvePending = false;
        FromTouch = false;
        IsVisible = false;
        Text = null;
        ShownItem = null;
        Row = Column = -1;
    }
}
