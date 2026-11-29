using KumikoUI.Core.Models;

namespace KumikoUI.Core.Components;

/// <summary>
/// What a column's <see cref="KumikoColumn.FilterPopupFactory"/> gets to build a filter popup of its own: the
/// column, the source, the filter the column has now, and the two ways to finish, <see cref="Apply"/> and
/// <see cref="Close"/>. The grid owns the placement, theme and focus of the component the factory returns.
/// </summary>
public sealed class KumikoFilterPopupContext
{
    private readonly Action _close;

    /// <summary>Initializes a new instance of the <see cref="KumikoFilterPopupContext"/> class.</summary>
    /// <param name="column">The column being filtered.</param>
    /// <param name="source">The data source the filter is set on.</param>
    /// <param name="style">The grid's style, for the component to theme itself with.</param>
    /// <param name="close">Closes the popup.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public KumikoFilterPopupContext(KumikoColumn column, KumikoSource source, KumikoStyle style, Action close)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(close);
        Column = column;
        Source = source;
        Style = style;
        _close = close;
        ActiveFilter = column.ActiveFilter;
    }

    /// <summary>The column being filtered.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The data source the filter is set on.</summary>
    public KumikoSource Source { get; }

    /// <summary>
    /// The grid's style when the popup opened. The grid themes the known components itself
    /// (<see cref="Editing.CellEditorFactory.ApplyThemeToEditor"/>); a component of your own takes its colors,
    /// fonts and icons from here, for example <see cref="KumikoStyle.AccentColor"/> and <see cref="KumikoStyle.IconProvider"/>.
    /// </summary>
    public KumikoStyle Style { get; }

    /// <summary>The filter the column had when the popup opened, or null when it had none.</summary>
    public FilterDescription? ActiveFilter { get; }

    /// <summary>
    /// Sets <paramref name="filter"/> on the column (<see cref="KumikoSource.SetColumnFilter"/>, so
    /// <c>FilterChanging</c> and <c>FilterChanged</c> are raised and a handler may cancel it), then closes the
    /// popup. A null filter clears the column's filter.
    /// </summary>
    /// <param name="filter">The filter to set, or null to clear the column's filter.</param>
    public void Apply(FilterDescription? filter)
    {
        Source.SetColumnFilter(Column, filter);
        Close();
    }

    /// <summary>Closes the popup without changing the filter. Does nothing when it is already closed.</summary>
    public void Close() => _close();
}
