using KumikoUI.Core.Layout;

namespace KumikoUI.Core.Models;

/// <summary>
/// The scroll position of a <see cref="KumikoLayoutState"/>: the offsets, and the first visible item so the restore
/// keeps the same rows on screen after the data or the row heights changed.
/// </summary>
public sealed class KumikoScrollLayoutState
{
    /// <summary>The horizontal offset (<see cref="ScrollState.OffsetX"/>).</summary>
    public double OffsetX { get; set; }

    /// <summary>The vertical offset (<see cref="ScrollState.OffsetY"/>).</summary>
    public double OffsetY { get; set; }

    /// <summary>
    /// The key of the first visible data row's item (<see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>), or null
    /// when there was no selector or no data row on screen. Restoring scrolls that item to the top and falls back to
    /// <see cref="OffsetY"/> when it is gone.
    /// </summary>
    public string? FirstVisibleKey { get; set; }

    /// <summary>
    /// Scroll <paramref name="scroll"/> to this position through <see cref="KumikoScroller"/>: the first visible item
    /// (when <see cref="FirstVisibleKey"/> names one of the grid's items) goes to the top, else the vertical offset is
    /// used, and the horizontal offset follows; both are clamped to the content. Applies at once when the view is
    /// current, otherwise when the background rebuild in progress has published it. Call it after the grid has the
    /// rows (a grid has its content extents refreshed here, so a call before the first layout pass is fine).
    /// </summary>
    /// <param name="scroll">The scroll state to move.</param>
    /// <param name="source">The rows.</param>
    /// <param name="style">Row, header and summary heights.</param>
    /// <param name="options">Supplies <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>; null reads offsets only.</param>
    /// <exception cref="ArgumentNullException"><paramref name="scroll"/>, <paramref name="source"/> or <paramref name="style"/> is null.</exception>
    public void ApplyTo(ScrollState scroll, KumikoSource source, KumikoStyle style, KumikoLayoutCaptureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(style);
        var selector = options?.ItemKeySelector;
        KumikoLayoutRestore.WhenViewCurrent(source, KumikoLayoutRestore.ScrollSlot, () => Restore(scroll, source, style, selector));
    }

    private void Restore(ScrollState scroll, KumikoSource source, KumikoStyle style, Func<object, string?>? selector)
    {
        float x = double.IsFinite(OffsetX) ? (float)OffsetX : 0f;
        float y = double.IsFinite(OffsetY) ? (float)OffsetY : 0f;
        KumikoScroller.RefreshContentExtents(scroll, source, style);

        bool anchored = false;
        if (FirstVisibleKey != null && selector != null)
        {
            var item = KumikoLayoutRestore.FindItems(source, selector, new HashSet<string>(StringComparer.Ordinal) { FirstVisibleKey })
                .FirstOrDefault().Value;
            anchored = item != null
                && KumikoScroller.ScrollToItem(scroll, source, style, item, KumikoScrollPosition.Start, expandGroups: false);
        }
        scroll.ScrollTo(x, anchored ? scroll.OffsetY : y);
    }
}
