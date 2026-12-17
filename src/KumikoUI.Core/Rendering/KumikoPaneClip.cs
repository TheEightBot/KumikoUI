using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Clips drawing to a pane for the length of a <c>using</c> block: <see cref="Begin"/> saves the drawing state and
/// clips to the pane's rectangle, and <see cref="Dispose"/> restores it. A value type, so a painter can clip each pane
/// of every frame without allocating.
/// </summary>
/// <example>
/// <code>
/// using (KumikoPaneClip.Begin(ctx, paneBounds))
/// {
///     // draw the pane's band
/// }
/// </code>
/// </example>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoPaneClip : IDisposable
{
    private readonly IDrawingContext? _context;

    private KumikoPaneClip(IDrawingContext context) => _context = context;

    /// <summary>Saves the drawing state of <paramref name="context"/> and clips it to <paramref name="pane"/>.</summary>
    /// <param name="context">The frame's drawing context.</param>
    /// <param name="pane">The pane's rectangle, in the context's current coordinates.</param>
    /// <returns>The clip; dispose it to restore the drawing state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    public static KumikoPaneClip Begin(IDrawingContext context, KumikoRect pane)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Save();
        context.ClipRect(pane);
        return new KumikoPaneClip(context);
    }

    /// <summary>Restores the drawing state saved by <see cref="Begin"/>. A default instance does nothing.</summary>
    public void Dispose() => _context?.Restore();
}
