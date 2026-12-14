using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The one place that decides how much of the grid's surface the pager takes (#345). <see cref="Apply"/> puts the
/// height into the <see cref="ScrollState"/>, whose <see cref="ScrollState.ViewportHeight"/> then is the height above the
/// pager: the renderer, the hit tester, the input controller, the scroller and the scroll bars all lay out from that, so
/// none of them knows about the pager. Each entry point applies it first; applying it again changes nothing.
/// </summary>
internal static class PagerLayout
{
    /// <summary>The pager's height: 0 while paging is off or the app shows its own pager.</summary>
    public static float GetHeight(KumikoSource? source, KumikoStyle style) =>
        source?.PagingOrNull is { IsActive: true, Position: KumikoPagerPosition.Bottom } && style.PagerHeight > 0
            ? style.PagerHeight
            : 0f;

    /// <summary>Reserve the pager's height at the bottom of the surface.</summary>
    public static void Apply(ScrollState scroll, KumikoSource? source, KumikoStyle style) =>
        scroll.PagerHeight = GetHeight(source, style);

    /// <summary>The pager's rectangle on the surface (empty without one), for a scroll state <see cref="Apply"/> was called on.</summary>
    public static KumikoRect GetBounds(ScrollState scroll) =>
        scroll.PagerHeight <= 0 || scroll.SurfaceHeight <= 0
            ? KumikoRect.Empty
            : new KumikoRect(0, scroll.ViewportHeight, scroll.ViewportWidth, scroll.SurfaceHeight - scroll.ViewportHeight);
}
