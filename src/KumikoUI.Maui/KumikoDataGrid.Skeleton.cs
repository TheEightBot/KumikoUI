using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Skeleton rows (#390): drawn by Core's renderer in place of rows that are still to come. This file maps the bindable
/// properties onto <see cref="KumikoSource"/> and announces them once; KumikoDataGrid.Busy.cs repaints while they pulse.
/// Same names and defaults as the Uno grid.
/// </summary>
public partial class KumikoDataGrid
{
    private readonly SkeletonAnnouncer _skeletonAnnouncer = new();

    /// <summary>Identifies the <see cref="ShowSkeletonRows"/> bindable property.</summary>
    public static readonly BindableProperty ShowSkeletonRowsProperty = BindableProperty.Create(
        nameof(ShowSkeletonRows), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, v) => ((KumikoDataGrid)b)._dataSource.ShowSkeletonRows = (bool)v);

    /// <summary>
    /// Whether rows that are still to come are drawn as skeletons: one pulsing rounded bar per cell
    /// (<see cref="KumikoStyle.SkeletonColor"/>). They fill the grid during the first load (<see cref="IsLoading"/>, or a
    /// <see cref="VirtualSource"/> or <see cref="RemoteSource"/> that has not answered yet) while there are no rows, and take
    /// the place of the plain bars of the rows a <see cref="VirtualSource"/> has not loaded. Default false.
    /// </summary>
    public bool ShowSkeletonRows
    {
        get => (bool)GetValue(ShowSkeletonRowsProperty);
        set => SetValue(ShowSkeletonRowsProperty, value);
    }

    /// <summary>Identifies the <see cref="IsLoading"/> bindable property.</summary>
    public static readonly BindableProperty IsLoadingProperty = BindableProperty.Create(
        nameof(IsLoading), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, v) => ((KumikoDataGrid)b)._dataSource.IsLoading = (bool)v);

    /// <summary>
    /// Whether the first rows are being loaded. Set it while the app fetches its data and clear it when the rows are there:
    /// while it is true and there are no rows, the empty view does not show, and with <see cref="ShowSkeletonRows"/> the grid
    /// is filled with skeleton rows. It has no effect once there are rows; <see cref="IsBusy"/> shows an indicator over them.
    /// Default false.
    /// </summary>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    /// <summary>After each frame: say "Loading" once when skeleton rows filled the grid.</summary>
    private void AnnounceSkeleton()
    {
        if (_skeletonAnnouncer.Observe(_dataSource, _renderer.IsBusy) is { } text) Announce(text);
    }
}
