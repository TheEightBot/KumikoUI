using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The cross-column filter expression (#408), as on the MAUI grid: <see cref="FilterExpression"/> mirrors
/// <see cref="KumikoSource.FilterExpression"/>, a tree of AND/OR groups of column conditions that a row must pass as
/// well as the column filters. The model and its evaluation live in Core; this file binds them to the control.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _syncingFilterExpression;

    /// <summary>Identifies the <see cref="FilterExpression"/> dependency property.</summary>
    public static readonly DependencyProperty FilterExpressionProperty =
        DependencyProperty.Register(
            nameof(FilterExpression), typeof(KumikoFilterExpression), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
                ((KumikoDataGrid)d).OnFilterExpressionPropertyChanged(e.NewValue as KumikoFilterExpression)));

    /// <summary>
    /// The cross-column filter expression, or null (the default) for none: a row is shown only when it passes it, the
    /// column filters and the predicate set with <see cref="KumikoSource.SetFilter"/>. Setting it calls
    /// <see cref="KumikoSource.SetFilterExpression"/>, which keeps a read-only copy; the property then holds that copy,
    /// and follows the source when the expression changes there (<see cref="KumikoSource.ClearAllFilters"/>, a layout
    /// applied with <see cref="ApplyLayoutState(KumikoLayoutState)"/>). Bind it with <c>Mode=TwoWay</c> to follow those changes. To
    /// change the expression, assign a new tree (or a changed <see cref="KumikoFilterExpression.Clone"/>).
    /// </summary>
    public KumikoFilterExpression? FilterExpression
    {
        get => (KumikoFilterExpression?)GetValue(FilterExpressionProperty);
        set => SetValue(FilterExpressionProperty, value);
    }

    /// <summary>Raised after <see cref="FilterExpression"/> changed (see <see cref="KumikoSource.FilterExpressionChanged"/>).</summary>
    public event EventHandler<KumikoFilterExpressionChangedEventArgs>? FilterExpressionChanged;

    // The source is the grid's own, so nothing here needs removing.
    private void InitializeFilterExpression() =>
        _dataSource.FilterExpressionChanged += OnDataSourceFilterExpressionChanged;

    private void OnFilterExpressionPropertyChanged(KumikoFilterExpression? expression)
    {
        if (_syncingFilterExpression || ReferenceEquals(expression, _dataSource.FilterExpression)) return;
        _dataSource.SetFilterExpression(expression);
    }

    private void OnDataSourceFilterExpressionChanged(object? sender, KumikoFilterExpressionChangedEventArgs e)
    {
        if (!ReferenceEquals(FilterExpression, _dataSource.FilterExpression))
        {
            _syncingFilterExpression = true;
            try { FilterExpression = _dataSource.FilterExpression; }
            finally { _syncingFilterExpression = false; }
        }
        FilterExpressionChanged?.Invoke(this, e);
    }
}
