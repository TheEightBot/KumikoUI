using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Draws the empty view in place of the built-in centered text (<see cref="KumikoRenderer.EmptyViewRenderer"/>, #326).
/// </summary>
/// <remarks>
/// <see cref="Render"/> runs on every frame while the view has no rows. To keep frames free of allocations, draw with
/// paints created once and reused; do not create a <see cref="KumikoPaint"/>, <see cref="KumikoFont"/> or string per
/// call (the same rule as <see cref="ICellRenderer"/>).
/// </remarks>
public interface IKumikoEmptyViewRenderer
{
    /// <summary>Draws the empty view.</summary>
    /// <param name="ctx">Drawing context.</param>
    /// <param name="context">The area, why there are no rows, the built-in text and the style.</param>
    void Render(IDrawingContext ctx, in KumikoEmptyViewContext context);

    /// <summary>
    /// What a screen reader says for the empty view, as the grid's hint and when a filter or search empties it; <c>null</c>
    /// (the default) says <see cref="KumikoEmptyViewContext.Text"/>. Return the text you draw when it is another one.
    /// </summary>
    /// <param name="context">As for <see cref="Render"/>, without <see cref="KumikoEmptyViewContext.Bounds"/>.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    string? GetAccessibleText(in KumikoEmptyViewContext context) => null;
}
