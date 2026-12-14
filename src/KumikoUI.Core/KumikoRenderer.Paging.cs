using KumikoUI.Core.Data;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>The pager (#345): the bar below the rows, and the dimmed rows while a server page loads.</summary>
public sealed partial class KumikoRenderer
{
    private const float PageLoadingBarHeight = 3f;
    private const int PageLoadingCycleMs = 1200;

    private readonly KumikoPaint _pageLoadingDim = new();
    private readonly KumikoPaint _pageLoadingBar = new();

    /// <summary>Draws the pager in the band <see cref="PagerLayout"/> reserved, in surface coordinates.</summary>
    private static void DrawPager(IDrawingContext ctx, KumikoSource source, ScrollState scroll, KumikoStyle style)
    {
        if (scroll.PagerHeight <= 0 || source.PagingOrNull is not { } pager) return;
        var bar = pager.Component;
        bar.Bounds = PagerLayout.GetBounds(scroll);
        bar.ApplyTheme(style);
        bar.OnDraw(ctx);
    }

    /// <summary>
    /// While a page loads from a server the rows of the old one stay, faded to 60%, under a thin moving bar at the top of
    /// the data area (still, with reduced motion). Nothing is drawn, and no frame is asked for, otherwise.
    /// </summary>
    private void DrawPageLoading(IDrawingContext ctx, KumikoSource source, KumikoStyle style, float width, float top, float bottom)
    {
        if (source.PagingOrNull is not { IsLoading: true } || bottom <= top || width <= 0) return;
        _pageLoadingDim.Color = style.BackgroundColor.WithAlpha(102);
        ctx.FillRect(new KumikoRect(0, top, width, bottom - top), _pageLoadingDim);

        _pageLoadingBar.Color = style.PagerAccentColor ?? style.AccentColor;
        bool animate = _inputController?.CanAnimate(style) ?? style.EnableAnimations;
        float length = animate ? width / 3 : width;
        float left = 0;
        if (animate)
        {
            float phase = BusyClock() % PageLoadingCycleMs / (float)PageLoadingCycleMs;
            left = -length + phase * (width + length);
        }
        float from = Math.Max(0, left), to = Math.Min(width, left + length);
        if (to > from)
            ctx.FillRect(new KumikoRect(from, top, to - from, Math.Min(PageLoadingBarHeight, bottom - top)), _pageLoadingBar);
        // The hosts repaint on the busy indicator's schedule while this is true (KumikoRenderer.Busy.cs).
        IsBusyIndicatorAnimating |= animate;
    }
}
