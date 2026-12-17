using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>Skeleton rows (#390): the shape of rows that are still to come, pulsing between two colors.</summary>
public sealed partial class KumikoRenderer
{
    /// <summary>How often the hosts repaint while skeletons pulse, in milliseconds.</summary>
    internal const int SkeletonFrameIntervalMs = 100;

    private const int SkeletonPeriodMs = 1600;
    private const int SkeletonSteps = SkeletonPeriodMs / SkeletonFrameIntervalMs / 2; // from one color to the other

    private bool _skeletonAnimates;

    /// <summary>
    /// Whether the last frame drew pulsing skeleton rows (<see cref="KumikoSource.ShowSkeletonRows"/>). A host keeps
    /// requesting frames (about one every 100 ms) while this is true and stops as soon as it is false. It stays false with
    /// reduced motion (<see cref="KumikoStyle.EnableAnimations"/> false), which draws the skeletons still.
    /// </summary>
    public bool IsSkeletonAnimating { get; private set; }

    /// <summary>How soon the indicators of the last frame need the next one, in milliseconds; 0 when nothing moves.</summary>
    internal int IndicatorFrameIntervalMs =>
        IsBusyIndicatorAnimating ? BusyFrameIntervalMs : IsSkeletonAnimating ? SkeletonFrameIntervalMs : 0;

    /// <summary>Chooses the color and the corners of this frame's bars: skeletons, or the plain bars of a virtual source (#360).</summary>
    private void BeginPlaceholderFrame(KumikoSource source, KumikoStyle style)
    {
        IsSkeletonAnimating = false;
        _skeletonAnimates = source.ShowSkeletonRows && (_inputController?.CanAnimate(style) ?? style.EnableAnimations);
        _placeholderRadius = source.ShowSkeletonRows ? Math.Max(0, style.SkeletonCornerRadius) : 0;
        if (!source.ShowSkeletonRows)
        {
            _placeholderPaint.Color = style.PlaceholderRowColor;
            return;
        }
        int step = 0;
        if (_skeletonAnimates)
        {
            step = (int)(BusyClock() % SkeletonPeriodMs) / SkeletonFrameIntervalMs;
            if (step > SkeletonSteps) step = 2 * SkeletonSteps - step; // there and back
        }
        _placeholderPaint.Color = KumikoStyle.Mix(style.SkeletonColor, style.SkeletonHighlightColor, step, SkeletonSteps);
    }

    /// <summary>During the first load: as many rows of bars as fit below the header, in the pane's columns.</summary>
    private void DrawFirstLoadSkeleton(IDrawingContext ctx, GridFrame f, KumikoSource source,
        List<(KumikoColumn Column, float X, int OriginalIndex)> cols, ScrollState scroll, KumikoStyle style)
    {
        if (!source.ShowsFirstLoadSkeleton || cols.Count == 0 || f.DataClipHeight <= 0 || style.RowHeight < 1) return;
        using (KumikoPaneClip.Begin(ctx, f.DataClip))
        {
            // The bands after the last row (a load-more row, #318, and a new-item row, #348) keep their place
            float y = f.DataAreaTop + KumikoGridGeometry.BottomSummaryOffset(style, source);
            for (int row = 0; y < f.DataClipBottom; row++, y += style.RowHeight)
                DrawPlaceholderCells(ctx, cols, row, y, style.RowHeight, scroll, style);
        }
    }
}
