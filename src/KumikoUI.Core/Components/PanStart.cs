namespace KumikoUI.Core.Components;

/// <summary>
/// Where a drag that scrolls a drawn list starts to count, as native scrolling does: the press point moved the threshold
/// toward the pointer. The list then follows the pointer 1:1 less the threshold, however far past it the first move event
/// is, with no lag and no jump.
/// </summary>
internal static class PanStart
{
    /// <summary>The position the scrolling is measured from once the pointer is past <paramref name="threshold"/>.</summary>
    /// <param name="press">Where the pointer was pressed, along the axis that scrolls.</param>
    /// <param name="current">Where it is now, past the threshold.</param>
    /// <param name="threshold">The distance a press may move before it scrolls.</param>
    internal static float Origin(float press, float current, float threshold) => press + MathF.CopySign(threshold, current - press);
}
