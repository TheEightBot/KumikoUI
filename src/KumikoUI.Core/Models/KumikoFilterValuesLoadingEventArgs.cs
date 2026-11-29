namespace KumikoUI.Core.Models;

/// <summary>
/// Provides data for <see cref="KumikoSource.FilterValuesLoading"/>: the column whose filter popup is opening and
/// the value list it will show, which a handler may change.
/// </summary>
public sealed class KumikoFilterValuesLoadingEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoFilterValuesLoadingEventArgs"/> class.</summary>
    /// <param name="column">The column the list is for.</param>
    /// <param name="values">The list the popup will show.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> or <paramref name="values"/> is null.</exception>
    public KumikoFilterValuesLoadingEventArgs(KumikoColumn column, IList<KumikoFilterValue> values)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(values);
        Column = column;
        Values = values;
    }

    /// <summary>The column whose filter popup is opening.</summary>
    public KumikoColumn Column { get; }

    /// <summary>
    /// The list the popup will show, pre-filled with the column's distinct display values (those of the rows the
    /// other columns' filters let through). Add, remove, reorder and relabel entries. An entry no row has can be
    /// added; checking only such entries filters every row out. A relabeled or bucketed entry filters correctly
    /// only when the filter compares the same way: a bucket needs a matching condition or a
    /// <see cref="KumikoSource.SetFilter"/> predicate.
    /// </summary>
    public IList<KumikoFilterValue> Values { get; }

    /// <summary>
    /// True to show <see cref="Values"/> in the order the handler left them; false (the default) sorts them by
    /// display text under the source's culture, as the popup does without a handler. The blank entry (an empty
    /// <see cref="KumikoFilterValue.Value"/>) always sorts first.
    /// </summary>
    public bool KeepOrder { get; set; }
}
