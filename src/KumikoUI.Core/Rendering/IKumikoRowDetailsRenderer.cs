using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Draws the details panel of a row on the grid's canvas (<see cref="KumikoRowDetails.Renderer"/>).
/// <see cref="KumikoFieldListRowDetails"/> is the built-in one. Implement <see cref="IKumikoInteractiveRowDetailsRenderer"/>
/// for a panel with buttons or links.
/// </summary>
/// <remarks>
/// One instance draws the panels of every row, so it must keep nothing about a row between calls. <see cref="Render"/>
/// runs for every open panel on screen in every frame: reuse paints and texts, and allocate nothing.
/// </remarks>
public interface IKumikoRowDetailsRenderer
{
    /// <summary>
    /// The height the panel needs at the width of <see cref="KumikoRowDetailsContext.Bounds"/>, with
    /// <see cref="KumikoRowDetailsHeightMode.Auto"/>. The grid calls it when a panel is first shown, and again when the
    /// item, the width or the style changed or the height was invalidated; not in every frame.
    /// </summary>
    /// <param name="ctx">Measures text.</param>
    /// <param name="context">The panel. Its position and height are not final.</param>
    /// <returns>The height in pixels, before <see cref="KumikoRowDetails.MinHeight"/> and <see cref="KumikoRowDetails.MaxHeight"/> apply.</returns>
    float Measure(IDrawingContext ctx, in KumikoRowDetailsContext context);

    /// <summary>
    /// Draws the panel inside <see cref="KumikoRowDetailsContext.Bounds"/>, over the background the grid painted. What
    /// falls outside the bounds is clipped.
    /// </summary>
    /// <param name="ctx">The drawing context.</param>
    /// <param name="context">The panel.</param>
    void Render(IDrawingContext ctx, in KumikoRowDetailsContext context);

    /// <summary>
    /// What the panel says, in plain text for a screen reader. Never called while drawing. The default is <c>null</c>:
    /// nothing to read.
    /// </summary>
    /// <param name="context">The panel.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    string? GetAccessibleText(in KumikoRowDetailsContext context) => null;
}
