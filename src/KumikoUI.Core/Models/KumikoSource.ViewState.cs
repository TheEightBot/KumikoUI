namespace KumikoUI.Core.Models;

// Hooks for a bound KumikoViewState (#393): the predicate set with SetFilter, and a notification when the column
// set is replaced, so the state's sort and filters can be applied to the new column objects in the same batch.
public partial class KumikoSource
{
    /// <summary>The predicate set with <see cref="SetFilter"/>, or null.</summary>
    internal Func<object, bool>? FilterPredicate => _filterPredicate;

    /// <summary>
    /// Raised by <see cref="SetColumns"/> after the new columns are in place, inside the batch that rebuilds the view,
    /// so a handler's sort and filter changes join that one rebuild.
    /// </summary>
    internal event EventHandler? ColumnsReplaced;

    private void RaiseColumnsReplaced() => ColumnsReplaced?.Invoke(this, EventArgs.Empty);
}
