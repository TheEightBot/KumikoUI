using System.Collections.ObjectModel;
using System.Collections.Specialized;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Stacked column headers (#346): the bands over the column headers. Core lays them out, draws them and handles their
/// resizing and dragging; this file binds the collection to the control.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="ColumnBands"/> bindable property.</summary>
    public static readonly BindableProperty ColumnBandsProperty = BindableProperty.Create(
        nameof(ColumnBands),
        typeof(ObservableCollection<KumikoColumnBand>),
        typeof(KumikoDataGrid),
        defaultValue: null,
        coerceValue: (_, v) => v ?? new ObservableCollection<KumikoColumnBand>(),
        propertyChanged: (b, o, n) => ((KumikoDataGrid)b).OnColumnBandsChanged(
            o as ObservableCollection<KumikoColumnBand>));

    /// <summary>
    /// The bands over the column headers, each a label above the columns whose <see cref="KumikoColumn.BandKey"/> is its
    /// <see cref="KumikoColumnBand.Key"/>. Bands nest through <see cref="KumikoColumnBand.ParentKey"/>; add a parent before
    /// its children, and remove it after them. Never null: assigning null sets an empty collection. Empty (the default)
    /// leaves the header as it is. Changing a band that is already in the collection needs a repaint, or the band removed
    /// and added again when its keys change.
    /// </summary>
    /// <exception cref="ArgumentException">The bands are not valid; see <see cref="KumikoSource.SetColumnBands"/>.</exception>
    public ObservableCollection<KumikoColumnBand> ColumnBands
    {
        get => (ObservableCollection<KumikoColumnBand>)GetValue(ColumnBandsProperty);
        set => SetValue(ColumnBandsProperty, value);
    }

    private void OnColumnBandsChanged(ObservableCollection<KumikoColumnBand>? oldCollection)
    {
        if (oldCollection != null) oldCollection.CollectionChanged -= OnColumnBandsCollectionChanged;
        if (IsObservingCollections) ColumnBands.CollectionChanged += OnColumnBandsCollectionChanged;
        SyncColumnBands();
    }

    private void OnColumnBandsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => SyncColumnBands();

    private void SyncColumnBands()
    {
        _dataSource.SetColumnBands(ColumnBands);
        InvalidateSurface();
    }

    // The collection is not observed while the grid is off its page: follow it again, and take what changed meanwhile.
    private void ReconnectColumnBands()
    {
        ColumnBands.CollectionChanged += OnColumnBandsCollectionChanged;
        if (!ColumnBands.SequenceEqual(_dataSource.ColumnBands)) SyncColumnBands();
    }

    private void DisconnectColumnBands() => ColumnBands.CollectionChanged -= OnColumnBandsCollectionChanged;
}
