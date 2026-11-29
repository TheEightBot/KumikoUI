using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

// Cross-thread collection and item changes (#410): the three KumikoSource settings as dependency properties, and the
// grid's dispatcher queue as the source's way to the UI thread.
public partial class KumikoDataGrid
{
    /// <summary>
    /// Give the source the grid's dispatcher queue for cross-thread updates (called once, from the constructor, on the
    /// UI thread: the queue is captured there because a background thread cannot look it up).
    /// </summary>
    private void InitializeCrossThread()
    {
        var queue = DispatcherQueue;
        _dataSource.HostContext = new KumikoDispatcherContext(action => queue != null && queue.TryEnqueue(() => action()));
    }

    /// <summary>Identifies the <see cref="CrossThreadChanges"/> dependency property.</summary>
    public static readonly DependencyProperty CrossThreadChangesProperty =
        DependencyProperty.Register(
            nameof(CrossThreadChanges), typeof(KumikoCrossThreadChanges), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoCrossThreadChanges.Reject, OnCrossThreadChangesChanged));

    /// <summary>
    /// What the grid does with a change of <see cref="ItemsSource"/> or an item <c>PropertyChanged</c> raised on a
    /// thread other than the UI thread (forwarded to <see cref="KumikoSource.CrossThreadChanges"/> of
    /// <see cref="DataSource"/>). <see cref="KumikoCrossThreadChanges.Reject"/> (the default) throws to the code that
    /// made the change. <see cref="KumikoCrossThreadChanges.Marshal"/> accepts it and applies it on the UI thread at
    /// most once per <see cref="CrossThreadUpdateInterval"/>, as one rebuild; set <see cref="CollectionSyncRoot"/> to
    /// the lock your background code holds while it changes a collection that is not thread-safe.
    /// </summary>
    public KumikoCrossThreadChanges CrossThreadChanges
    {
        get => (KumikoCrossThreadChanges)GetValue(CrossThreadChangesProperty);
        set => SetValue(CrossThreadChangesProperty, value);
    }

    private static void OnCrossThreadChangesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((KumikoDataGrid)d)._dataSource.CrossThreadChanges = (KumikoCrossThreadChanges)e.NewValue;

    /// <summary>Identifies the <see cref="CrossThreadUpdateInterval"/> dependency property.</summary>
    public static readonly DependencyProperty CrossThreadUpdateIntervalProperty =
        DependencyProperty.Register(
            nameof(CrossThreadUpdateInterval), typeof(TimeSpan), typeof(KumikoDataGrid),
            new PropertyMetadata(TimeSpan.FromMilliseconds(100), OnCrossThreadUpdateIntervalChanged));

    /// <summary>
    /// With <see cref="CrossThreadChanges"/> set to <see cref="KumikoCrossThreadChanges.Marshal"/>, how long after
    /// the first change from another thread the grid applies the changes on the UI thread (forwarded to
    /// <see cref="KumikoSource.CrossThreadUpdateInterval"/>). Default 100 ms. Setting a negative value throws
    /// <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public TimeSpan CrossThreadUpdateInterval
    {
        get => (TimeSpan)GetValue(CrossThreadUpdateIntervalProperty);
        set => SetValue(CrossThreadUpdateIntervalProperty, value);
    }

    private static void OnCrossThreadUpdateIntervalChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((KumikoDataGrid)d)._dataSource.CrossThreadUpdateInterval = (TimeSpan)e.NewValue; // throws for a negative value

    /// <summary>Identifies the <see cref="CollectionSyncRoot"/> dependency property.</summary>
    public static readonly DependencyProperty CollectionSyncRootProperty =
        DependencyProperty.Register(
            nameof(CollectionSyncRoot), typeof(object), typeof(KumikoDataGrid),
            new PropertyMetadata(null, OnCollectionSyncRootChanged));

    /// <summary>
    /// With <see cref="CrossThreadChanges"/> set to <see cref="KumikoCrossThreadChanges.Marshal"/>, the lock your
    /// background code holds while it changes <see cref="ItemsSource"/> (forwarded to
    /// <see cref="KumikoSource.CollectionSyncRoot"/>). Required for collections that are not thread-safe, such as
    /// <c>List&lt;T&gt;</c> and <c>ObservableCollection&lt;T&gt;</c>. Default null (no lock).
    /// </summary>
    public object? CollectionSyncRoot
    {
        get => GetValue(CollectionSyncRootProperty);
        set => SetValue(CollectionSyncRootProperty, value);
    }

    private static void OnCollectionSyncRootChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((KumikoDataGrid)d)._dataSource.CollectionSyncRoot = e.NewValue;
}
