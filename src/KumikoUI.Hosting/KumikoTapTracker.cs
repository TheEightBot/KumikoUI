namespace KumikoUI.Hosting;

/// <summary>
/// Double-tap detection for every host (compiled once into each host, #450): a press within
/// <see cref="ThresholdMs"/> and <see cref="DistanceThreshold"/> of the previous one is a double tap
/// (<see cref="KumikoUI.Core.Input.KumikoPointerEventArgs.ClickCount"/> 2); a third press starts over. The host stores
/// the count on the press and gives the release the same count.
/// </summary>
internal struct KumikoTapTracker
{
    /// <summary>The longest time between two presses of a double tap, in milliseconds.</summary>
    internal const long ThresholdMs = 400;

    /// <summary>The farthest two presses of a double tap may be apart, in logical units.</summary>
    internal const float DistanceThreshold = 20f;

    private long _lastTapTimeMs;
    private float _lastTapX;
    private float _lastTapY;

    /// <summary>Registers a press and returns its click count: 2 for the second press of a double tap, else 1.</summary>
    /// <param name="nowMs">The press time, in milliseconds.</param>
    /// <param name="x">The press position's x.</param>
    /// <param name="y">The press position's y.</param>
    /// <returns>The click count.</returns>
    internal int RegisterPress(long nowMs, float x, float y)
    {
        int clickCount = 1;
        float dx = x - _lastTapX;
        float dy = y - _lastTapY;
        if (nowMs - _lastTapTimeMs < ThresholdMs && MathF.Sqrt(dx * dx + dy * dy) < DistanceThreshold)
        {
            clickCount = 2;
            _lastTapTimeMs = 0; // reset so a third tap doesn't also count as double
        }
        else
        {
            _lastTapTimeMs = nowMs;
        }
        _lastTapX = x;
        _lastTapY = y;
        return clickCount;
    }
}
