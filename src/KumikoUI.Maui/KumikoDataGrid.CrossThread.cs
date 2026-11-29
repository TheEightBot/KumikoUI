using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

// Cross-thread collection and item changes (#410): the three KumikoSource settings as bindable properties, and the
// grid's dispatcher as the source's way to the UI thread.
public partial class KumikoDataGrid
{
    /// <summary>Give the source the grid's dispatcher for cross-thread updates (called once, from the constructor).</summary>
    private void InitializeCrossThread() =>
        _dataSource.HostContext = new KumikoDispatcherContext(action => Dispatcher is { } dispatcher && dispatcher.Dispatch(action));

    /// <summary>Identifies the <see cref="CrossThreadChanges"/> bindable property.</summary>
    public static readonly BindableProperty CrossThreadChangesProperty = BindableProperty.Create(
        nameof(CrossThreadChanges), typeof(KumikoCrossThreadChanges), typeof(KumikoDataGrid),
        KumikoCrossThreadChanges.Reject,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._dataSource.CrossThreadChanges = (KumikoCrossThreadChanges)n);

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

    /// <summary>Identifies the <see cref="CrossThreadUpdateInterval"/> bindable property.</summary>
    public static readonly BindableProperty CrossThreadUpdateIntervalProperty = BindableProperty.Create(
        nameof(CrossThreadUpdateInterval), typeof(TimeSpan), typeof(KumikoDataGrid),
        TimeSpan.FromMilliseconds(100),
        validateValue: (_, value) => (TimeSpan)value >= TimeSpan.Zero,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._dataSource.CrossThreadUpdateInterval = (TimeSpan)n);

    /// <summary>
    /// With <see cref="CrossThreadChanges"/> set to <see cref="KumikoCrossThreadChanges.Marshal"/>, how long after
    /// the first change from another thread the grid applies the changes on the UI thread (forwarded to
    /// <see cref="KumikoSource.CrossThreadUpdateInterval"/>). Default 100 ms. A negative value is rejected by
    /// the property's validation.
    /// </summary>
    public TimeSpan CrossThreadUpdateInterval
    {
        get => (TimeSpan)GetValue(CrossThreadUpdateIntervalProperty);
        set => SetValue(CrossThreadUpdateIntervalProperty, value);
    }

    /// <summary>Identifies the <see cref="CollectionSyncRoot"/> bindable property.</summary>
    public static readonly BindableProperty CollectionSyncRootProperty = BindableProperty.Create(
        nameof(CollectionSyncRoot), typeof(object), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._dataSource.CollectionSyncRoot = n);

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
}
