using System.Windows.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Row details (#341): <see cref="RowDetailsRenderer"/> draws a panel under the cells of the rows that are open. The open
/// rows and every option live in Core (<see cref="KumikoSource.RowDetails"/>); this file is the property surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="RowDetailsRenderer"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsRendererProperty =
        DependencyProperty.Register(
            nameof(RowDetailsRenderer), typeof(IKumikoRowDetailsRenderer), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.Renderer = (IKumikoRowDetailsRenderer?)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// Draws the panels: a <see cref="KumikoFieldListRowDetails"/> for a list of labels and values, or your own. Null (the
    /// default) turns row details off (see <see cref="KumikoRowDetails.Renderer"/>).
    /// </summary>
    public IKumikoRowDetailsRenderer? RowDetailsRenderer
    {
        get => (IKumikoRowDetailsRenderer?)GetValue(RowDetailsRendererProperty);
        set => SetValue(RowDetailsRendererProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsTriggers"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsTriggersProperty =
        DependencyProperty.Register(
            nameof(RowDetailsTriggers), typeof(KumikoRowDetailsTriggers), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoRowDetailsTriggers.Toggle, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.Triggers = (KumikoRowDetailsTriggers)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// What the user does to open and close details; the values combine. Default:
    /// <see cref="KumikoRowDetailsTriggers.Toggle"/>, the chevron of a <see cref="KumikoRowDetailsColumn"/> and the keyboard.
    /// </summary>
    public KumikoRowDetailsTriggers RowDetailsTriggers
    {
        get => (KumikoRowDetailsTriggers)GetValue(RowDetailsTriggersProperty);
        set => SetValue(RowDetailsTriggersProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeightMode"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsHeightModeProperty =
        DependencyProperty.Register(
            nameof(RowDetailsHeightMode), typeof(KumikoRowDetailsHeightMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoRowDetailsHeightMode.Fixed, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.HeightMode = (KumikoRowDetailsHeightMode)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// Whether every panel is <see cref="RowDetailsHeight"/> tall (the default) or as tall as its renderer measures it.
    /// </summary>
    public KumikoRowDetailsHeightMode RowDetailsHeightMode
    {
        get => (KumikoRowDetailsHeightMode)GetValue(RowDetailsHeightModeProperty);
        set => SetValue(RowDetailsHeightModeProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsHeightProperty =
        DependencyProperty.Register(
            nameof(RowDetailsHeight), typeof(double), typeof(KumikoDataGrid),
            new PropertyMetadata(120d, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.Height = (float)(double)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// The height of a panel, 1 or more. With <see cref="KumikoRowDetailsHeightMode.Auto"/>, the height assumed for one that
    /// was not measured yet. Default: 120.
    /// </summary>
    public double RowDetailsHeight
    {
        get => (double)GetValue(RowDetailsHeightProperty);
        set => SetValue(RowDetailsHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMinHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsMinHeightProperty =
        DependencyProperty.Register(
            nameof(RowDetailsMinHeight), typeof(double), typeof(KumikoDataGrid),
            new PropertyMetadata(double.NaN, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.MinHeight = double.IsNaN((double)e.NewValue) ? null : (float)(double)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>The least height of a measured panel. Default: <see cref="double.NaN"/>, no limit.</summary>
    public double RowDetailsMinHeight
    {
        get => (double)GetValue(RowDetailsMinHeightProperty);
        set => SetValue(RowDetailsMinHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsMaxHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsMaxHeightProperty =
        DependencyProperty.Register(
            nameof(RowDetailsMaxHeight), typeof(double), typeof(KumikoDataGrid),
            new PropertyMetadata(double.NaN, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.MaxHeight = double.IsNaN((double)e.NewValue) ? null : (float)(double)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// The greatest height of a measured panel; what does not fit is cut off. Default: <see cref="double.NaN"/>, no limit.
    /// </summary>
    public double RowDetailsMaxHeight
    {
        get => (double)GetValue(RowDetailsMaxHeightProperty);
        set => SetValue(RowDetailsMaxHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowMultipleRowDetails"/> dependency property.</summary>
    public static readonly DependencyProperty AllowMultipleRowDetailsProperty =
        DependencyProperty.Register(
            nameof(AllowMultipleRowDetails), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(true, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.AllowMultipleExpanded = (bool)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>Whether several rows can show details at a time. Default: true. With false, opening one closes the others.</summary>
    public bool AllowMultipleRowDetails
    {
        get => (bool)GetValue(AllowMultipleRowDetailsProperty);
        set => SetValue(AllowMultipleRowDetailsProperty, value);
    }

    /// <summary>Identifies the <see cref="HasRowDetailsPredicate"/> dependency property.</summary>
    public static readonly DependencyProperty HasRowDetailsPredicateProperty =
        DependencyProperty.Register(
            nameof(HasRowDetailsPredicate), typeof(Func<object, bool>), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._dataSource.RowDetails.HasDetails = (Func<object, bool>?)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// Which items have details. Null (the default): every item. It is called while rows are drawn, so it must be fast
    /// (see <see cref="KumikoRowDetails.HasDetails"/>).
    /// </summary>
    public Func<object, bool>? HasRowDetailsPredicate
    {
        get => (Func<object, bool>?)GetValue(HasRowDetailsPredicateProperty);
        set => SetValue(HasRowDetailsPredicateProperty, value);
    }

    /// <summary>Identifies the <see cref="RowDetailsExpandedCommand"/> dependency property.</summary>
    public static readonly DependencyProperty RowDetailsExpandedCommandProperty =
        DependencyProperty.Register(
            nameof(RowDetailsExpandedCommand), typeof(ICommand), typeof(KumikoDataGrid), new PropertyMetadata(null));

    /// <summary>
    /// Executed after the details of a row opened or closed, with the <see cref="KumikoRowDetailsChangedEventArgs"/> as its
    /// parameter. Use it to load what the panel shows.
    /// </summary>
    public ICommand? RowDetailsExpandedCommand
    {
        get => (ICommand?)GetValue(RowDetailsExpandedCommandProperty);
        set => SetValue(RowDetailsExpandedCommandProperty, value);
    }

    /// <summary>Opens the details of <paramref name="item"/> and announces it to the screen reader.</summary>
    /// <param name="item">The row's item.</param>
    /// <returns>Whether they are open (see <see cref="KumikoRowDetails.SetExpanded"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool ExpandRowDetails(object item) => SetRowDetails(item, true);

    /// <summary>Closes the details of <paramref name="item"/> and announces it to the screen reader.</summary>
    /// <param name="item">The row's item.</param>
    /// <returns>Whether they are closed (see <see cref="KumikoRowDetails.SetExpanded"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool CollapseRowDetails(object item) => SetRowDetails(item, false);

    /// <summary>Opens the details of <paramref name="item"/>, or closes them when they are open.</summary>
    /// <param name="item">The row's item.</param>
    /// <returns>Whether it changed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool ToggleRowDetails(object item) => SetRowDetails(item, !IsRowDetailsExpanded(item));

    /// <summary>Opens the details of every item that has them (see <see cref="KumikoRowDetails.ExpandAll"/>).</summary>
    public void ExpandAllRowDetails()
    {
        _dataSource.RowDetails.ExpandAll();
        Invalidate();
    }

    /// <summary>Closes the details of every item.</summary>
    public void CollapseAllRowDetails()
    {
        _dataSource.RowDetails.CollapseAll();
        Invalidate();
    }

    /// <summary>Whether the details of <paramref name="item"/> are open.</summary>
    /// <param name="item">The row's item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool IsRowDetailsExpanded(object item) => _dataSource.RowDetails.IsExpanded(item);

    /// <summary>
    /// Raised before the details of a row open or close; a handler can cancel it. It re-surfaces
    /// <see cref="KumikoRowDetails.Expanding"/>.
    /// </summary>
    public event EventHandler<KumikoRowDetailsExpandingEventArgs>? RowDetailsExpanding
    {
        add => _dataSource.RowDetails.Expanding += value;
        remove => _dataSource.RowDetails.Expanding -= value;
    }

    /// <summary>
    /// Raised after the details of a row opened or closed, by the user or by code. It re-surfaces
    /// <see cref="KumikoRowDetails.ExpandedChanged"/>.
    /// </summary>
    public event EventHandler<KumikoRowDetailsChangedEventArgs>? RowDetailsExpandedChanged
    {
        add => _dataSource.RowDetails.ExpandedChanged += value;
        remove => _dataSource.RowDetails.ExpandedChanged -= value;
    }

    private bool SetRowDetails(object item, bool expanded)
    {
        bool before = _dataSource.RowDetails.IsExpanded(item);
        bool result = _dataSource.RowDetails.SetExpanded(item, expanded);
        if (_dataSource.RowDetails.IsExpanded(item) != before) AnnounceRowDetails(item);
        Invalidate();
        return result;
    }

    private void OnRowDetailsToggled(object? sender, KumikoRowDetailsChangedEventArgs e) => AnnounceRowDetails(e.DataItem);

    private void OnRowDetailsExpandedForCommand(object? sender, KumikoRowDetailsChangedEventArgs e)
        => KumikoCommands.TryExecute(RowDetailsExpandedCommand, e);

    private void AnnounceRowDetails(object item)
    {
        var details = _dataSource.RowDetails;
        if (!details.IsEnabled || _dataSource.IndexOfItem(item) < 0) return; // nothing shows
        bool expanded = details.IsExpanded(item);
        Announce(KumikoAnnouncements.RowDetailsChanged(_dataSource.Strings, expanded,
            expanded ? details.GetAccessibleText(item, _style) : null), important: true);
    }
}
