using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>The bindable view state: sort, filters and grouping owned by a view model (#393).</summary>
public partial class KumikoDataGrid
{
    // Created with the first state, so a grid without one does not follow its data source for it.
    private KumikoViewStateBinder? _viewStateBinder;

    /// <summary>Identifies the <see cref="ViewState"/> dependency property.</summary>
    public static readonly DependencyProperty ViewStateProperty =
        DependencyProperty.Register(
            nameof(ViewState), typeof(KumikoViewState), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d).OnViewStateChanged((KumikoViewState?)e.NewValue)));

    /// <summary>
    /// The sort, the column filters, a filter predicate and the grouping, as an object a view model owns. The grid
    /// applies the state when it is set and whenever it changes (one rebuild per change or
    /// <see cref="KumikoViewState.DeferChanges"/> batch), and writes the user's sort, filter and grouping changes back
    /// into it, so the view survives the page being recreated. One state can be bound to several grids. Null (the
    /// default) leaves the view to the grid; setting it back to null keeps the current view.
    /// </summary>
    /// <remarks>
    /// Bind it with <c>Mode=TwoWay</c> (or <c>OneWay</c>): the grid changes the state's contents, never the property
    /// itself. While a state is bound, <see cref="GroupDescriptions"/> mirrors <see cref="KumikoViewState.Groups"/>,
    /// and a change to either reaches the other. Columns are matched by <see cref="KumikoColumn.Key"/>, else
    /// <see cref="KumikoColumn.PropertyName"/>.
    /// </remarks>
    public KumikoViewState? ViewState
    {
        get => (KumikoViewState?)GetValue(ViewStateProperty);
        set => SetValue(ViewStateProperty, value);
    }

    private void OnViewStateChanged(KumikoViewState? state)
    {
        if (state == null && _viewStateBinder == null) return;
        _viewStateBinder ??= new KumikoViewStateBinder(_dataSource);
        if (!IsObservingCollections) _viewStateBinder.Disconnect(); // set while disconnected: Reconnect applies it
        _viewStateBinder.SetState(state);
        Invalidate();
    }
}
