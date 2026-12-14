namespace KumikoUI.Core.Models;

/// <summary>
/// Tracks scroll position and visible row/column ranges.
/// All values are in logical (unscaled) pixels.
/// </summary>
public sealed class ScrollState
{
    private float _offsetX;
    private float _offsetY;
    private float _bottomInset;
    private float _surfaceHeight;
    private float _pagerHeight;
    private double _lostY; // what ScrollBy could not add: past 16 million pixels a float holds only whole even pixels

    /// <summary>
    /// Raised when <see cref="OffsetX"/> or <see cref="OffsetY"/> changes, once per change: setting a property
    /// to its current value, or a <see cref="ClampOffset"/> that moves nothing, raises nothing.
    /// </summary>
    public event EventHandler<KumikoScrollChangedEventArgs>? ScrollChanged;

    /// <summary>Horizontal scroll offset in pixels.</summary>
    public float OffsetX
    {
        get => _offsetX;
        set => SetOffsets(value, _offsetY);
    }

    /// <summary>Vertical scroll offset in pixels.</summary>
    public float OffsetY
    {
        get => _offsetY;
        set => SetOffsets(_offsetX, value);
    }

    /// <summary>Total content width (sum of column widths).</summary>
    public float ContentWidth { get; set; }

    /// <summary>
    /// Total content height: the header, the height of every row, the grouping panel and the summary rows. With
    /// <see cref="KumikoRowHeightMode.Auto"/> rows it uses an estimate for rows not drawn yet, so it settles as the grid
    /// scrolls.
    /// </summary>
    public float ContentHeight { get; set; }

    /// <summary>
    /// Extra room below the content that the grid can scroll into, in pixels (0 by default). A host sets it while an
    /// on-screen keyboard covers the bottom of the grid, so the last rows can still be scrolled above it (#258), and
    /// sets it back to 0 when the keyboard hides. <see cref="MaxOffsetY"/> includes it.
    /// </summary>
    public float BottomInset
    {
        get => _bottomInset;
        set => _bottomInset = float.IsNaN(value) ? 0 : Math.Max(0, value);
    }

    /// <summary>Viewport width.</summary>
    public float ViewportWidth { get; set; }

    /// <summary>
    /// Viewport height. Set it to the height of the grid's surface; while the grid draws its pager
    /// (<see cref="KumikoSource.Paging"/>) it reads as the height above the pager.
    /// </summary>
    public float ViewportHeight
    {
        get => _pagerHeight > 0 ? Math.Max(0, _surfaceHeight - _pagerHeight) : _surfaceHeight;
        set => _surfaceHeight = value;
    }

    /// <summary>The whole height <see cref="ViewportHeight"/> was set to, the pager included.</summary>
    internal float SurfaceHeight => _surfaceHeight;

    /// <summary>Whether the pager is left out of what is laid out and drawn with this state (an image export); the grid's own keeps it.</summary>
    internal bool HidesPager { get; init; }

    /// <summary>The height the pager takes from the bottom of the surface (<see cref="Layout.PagerLayout"/>).</summary>
    internal float PagerHeight
    {
        get => _pagerHeight;
        set => _pagerHeight = value;
    }

    /// <summary>Maximum horizontal scroll offset (content width minus viewport width, minimum 0).</summary>
    public float MaxOffsetX => Math.Max(0, ContentWidth - ViewportWidth);
    /// <summary>Maximum vertical scroll offset (content height plus <see cref="BottomInset"/> minus viewport height, minimum 0).</summary>
    public float MaxOffsetY => Math.Max(0, ContentHeight + _bottomInset - ViewportHeight);

    /// <summary>Clamps the current scroll offset to valid bounds.</summary>
    public void ClampOffset() =>
        SetOffsets(Math.Clamp(_offsetX, 0, MaxOffsetX), Math.Clamp(_offsetY, 0, MaxOffsetY));

    /// <summary>Scrolls by the specified deltas and clamps the result.</summary>
    public void ScrollBy(float dx, float dy)
    {
        double y = Math.Clamp(_offsetY + _lostY + dy, 0, MaxOffsetY);
        SetOffsets(Math.Clamp(_offsetX + dx, 0, MaxOffsetX), (float)y);
        double lost = y - _offsetY;
        _lostY = Math.Abs(lost) > 0.01 ? lost : 0; // slow scrolling moves on even in a table of millions of rows (#360)
    }

    /// <summary>
    /// Scrolls to the given offsets, clamped to the valid range, raising <see cref="ScrollChanged"/> once when either
    /// moved (setting <see cref="OffsetX"/> and then <see cref="OffsetY"/> would raise it twice).
    /// </summary>
    /// <param name="offsetX">The horizontal offset.</param>
    /// <param name="offsetY">The vertical offset.</param>
    public void ScrollTo(float offsetX, float offsetY) =>
        SetOffsets(Math.Clamp(offsetX, 0, MaxOffsetX), Math.Clamp(offsetY, 0, MaxOffsetY));

    private void SetOffsets(float x, float y)
    {
        float oldX = _offsetX, oldY = _offsetY;
        _lostY = 0;
        if (oldX.Equals(x) && oldY.Equals(y)) return;
        _offsetX = x;
        _offsetY = y;
        ScrollChanged?.Invoke(this, new KumikoScrollChangedEventArgs(oldX, oldY, x, y));
    }
}
