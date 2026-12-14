namespace KumikoUI.Core.Data;

/// <summary>
/// How a grid with an <see cref="IKumikoVirtualSource"/> loads and keeps rows (<see cref="Models.KumikoSource.Virtualization"/>,
/// #360). Every property can be changed at any time; a new <see cref="PageSize"/> loads the rows again.
/// </summary>
public sealed class KumikoVirtualizationOptions
{
    private int _pageSize = 100;
    private int _maxCachedPages = 50;
    private int _prefetchPages = 1;
    private TimeSpan _scrollDebounce = TimeSpan.FromMilliseconds(80);

    /// <summary>Raised when a property changed.</summary>
    internal event Action? Changed;

    /// <summary>The number of rows per request, and per entry of the cache. Default 100.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 1.</exception>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (_pageSize == value) return;
            _pageSize = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// How many pages of rows are kept; the ones not shown for the longest time go first. The pages on screen and the
    /// prefetched ones always stay, even when there are more of them. Default 50.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 1.</exception>
    public int MaxCachedPages
    {
        get => _maxCachedPages;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (_maxCachedPages == value) return;
            _maxCachedPages = value;
            Changed?.Invoke();
        }
    }

    /// <summary>How many pages beyond the screen are loaded ahead, in the direction of the last scroll. Default 1; 0 loads none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int PrefetchPages
    {
        get => _prefetchPages;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (_prefetchPages == value) return;
            _prefetchPages = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// How long the pages on screen must stay the same before they are requested while the user scrolls, so that a fling or
    /// a drag of the scroll bar asks only for where it ends. The first page change after a pause is requested at once.
    /// Default 80 ms; zero asks for every page that comes into view.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan ScrollDebounce
    {
        get => _scrollDebounce;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            if (_scrollDebounce == value) return;
            _scrollDebounce = value;
            Changed?.Invoke();
        }
    }
}
