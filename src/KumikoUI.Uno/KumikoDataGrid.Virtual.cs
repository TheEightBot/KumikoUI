using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Data virtualization (#360): the rows of a table too large to load are requested as the user scrolls. The logic is Core's
/// (<see cref="KumikoSource.VirtualSource"/>); this file maps the dependency properties onto it and announces failures.
/// Same names and defaults as the MAUI grid.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _announcedRowLoading; // the current cell was announced as loading: say its value once it is there

    private void InitializeVirtual()
    {
        _dataSource.RangeLoadFailed += OnRangeLoadFailed;
        _dataSource.VirtualLoadingChanged += OnVirtualLoadingChanged;
    }

    /// <summary>Identifies the <see cref="VirtualSource"/> dependency property.</summary>
    public static readonly DependencyProperty VirtualSourceProperty =
        DependencyProperty.Register(
            nameof(VirtualSource), typeof(IKumikoVirtualSource), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d)._dataSource.VirtualSource = (IKumikoVirtualSource?)e.NewValue));

    /// <summary>
    /// The table the rows are loaded from as the user scrolls (see <see cref="IKumikoVirtualSource"/>; a
    /// <see cref="KumikoRemoteVirtualSource"/> uses an <see cref="IKumikoRemoteSource"/>). While set, the scroll extent is that of
    /// the whole table, rows that are still to come show a placeholder, and <see cref="ItemsSource"/> is not shown. The sort
    /// and the column filters are sent to it; grouping is off. Default null.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PageSize"/> is above 0, or an <see cref="IncrementalSource"/>, a <see cref="RemoteSource"/>, a filter predicate or
    /// a filter expression its server does not take is set. Setting one of them while a virtual source is set throws too.
    /// </exception>
    public IKumikoVirtualSource? VirtualSource
    {
        get => (IKumikoVirtualSource?)GetValue(VirtualSourceProperty);
        set => SetValue(VirtualSourceProperty, value);
    }

    /// <summary>Identifies the <see cref="VirtualPageSize"/> dependency property.</summary>
    public static readonly DependencyProperty VirtualPageSizeProperty =
        DependencyProperty.Register(
            nameof(VirtualPageSize), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(100, (d, e) => ((KumikoDataGrid)d)._dataSource.Virtualization.PageSize = Math.Max(1, (int)e.NewValue)));

    /// <summary>How many rows each request to the <see cref="VirtualSource"/> asks for (<see cref="KumikoVirtualizationOptions.PageSize"/>). Default 100. Values below 1 count as 1.</summary>
    public int VirtualPageSize
    {
        get => (int)GetValue(VirtualPageSizeProperty);
        set => SetValue(VirtualPageSizeProperty, value);
    }

    /// <summary>Identifies the <see cref="VirtualMaxCachedPages"/> dependency property.</summary>
    public static readonly DependencyProperty VirtualMaxCachedPagesProperty =
        DependencyProperty.Register(
            nameof(VirtualMaxCachedPages), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(50, (d, e) => ((KumikoDataGrid)d)._dataSource.Virtualization.MaxCachedPages = Math.Max(1, (int)e.NewValue)));

    /// <summary>How many pages of rows are kept; the ones not shown for the longest time go first (<see cref="KumikoVirtualizationOptions.MaxCachedPages"/>). Default 50. Values below 1 count as 1.</summary>
    public int VirtualMaxCachedPages
    {
        get => (int)GetValue(VirtualMaxCachedPagesProperty);
        set => SetValue(VirtualMaxCachedPagesProperty, value);
    }

    /// <summary>Identifies the <see cref="VirtualPrefetchPages"/> dependency property.</summary>
    public static readonly DependencyProperty VirtualPrefetchPagesProperty =
        DependencyProperty.Register(
            nameof(VirtualPrefetchPages), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(1, (d, e) => ((KumikoDataGrid)d)._dataSource.Virtualization.PrefetchPages = Math.Max(0, (int)e.NewValue)));

    /// <summary>How many pages are loaded ahead in the direction of the scroll (<see cref="KumikoVirtualizationOptions.PrefetchPages"/>). Default 1. Values below 0 count as 0.</summary>
    public int VirtualPrefetchPages
    {
        get => (int)GetValue(VirtualPrefetchPagesProperty);
        set => SetValue(VirtualPrefetchPagesProperty, value);
    }

    /// <summary>Identifies the <see cref="VirtualScrollDebounce"/> dependency property.</summary>
    public static readonly DependencyProperty VirtualScrollDebounceProperty =
        DependencyProperty.Register(
            nameof(VirtualScrollDebounce), typeof(TimeSpan), typeof(KumikoDataGrid),
            new PropertyMetadata(TimeSpan.FromMilliseconds(80), (d, e) => ((KumikoDataGrid)d)._dataSource.Virtualization.ScrollDebounce =
                    (TimeSpan)e.NewValue < TimeSpan.Zero ? TimeSpan.Zero : (TimeSpan)e.NewValue));

    /// <summary>
    /// How long the scroll must rest on the same pages before they are requested, so that a fling asks only for where it ends
    /// (<see cref="KumikoVirtualizationOptions.ScrollDebounce"/>). Default 80 ms. Negative values count as zero.
    /// </summary>
    public TimeSpan VirtualScrollDebounce
    {
        get => (TimeSpan)GetValue(VirtualScrollDebounceProperty);
        set => SetValue(VirtualScrollDebounceProperty, value);
    }

    /// <summary>
    /// Raised on the UI thread when the row count or a range of rows of the <see cref="VirtualSource"/> could not be loaded. The
    /// rows keep their placeholders; <see cref="InvalidateRange"/> tries again. A handler can set
    /// <see cref="KumikoRangeLoadFailedEventArgs.ErrorText"/>, which is announced. The sender is the grid.
    /// </summary>
    public event EventHandler<KumikoRangeLoadFailedEventArgs>? RangeLoadFailed;

    /// <summary>
    /// Loads rows of the <see cref="VirtualSource"/> again, because they changed or could not be loaded: at once where they are on
    /// screen, when they are shown next elsewhere.
    /// </summary>
    /// <param name="start">The first row.</param>
    /// <param name="count">The number of rows.</param>
    public void InvalidateRange(int start, int count) => _dataSource.InvalidateRange(start, count);

    private void OnRangeLoadFailed(object? sender, KumikoRangeLoadFailedEventArgs e)
    {
        RangeLoadFailed?.Invoke(this, e);
        Announce(KumikoAnnouncements.RangeLoadFailed(_dataSource.Strings, e, _dataSource.Culture), important: true);
        Invalidate();
    }

    private void OnVirtualLoadingChanged()
    {
        if (_announcedRowLoading && _dataSource.IsRowLoaded(_selection.CurrentCell.Row))
        {
            _announcedRowLoading = false;
            OnAccessibilityCurrentCellChanged(this, EventArgs.Empty);
        }
        Invalidate();
    }
}
