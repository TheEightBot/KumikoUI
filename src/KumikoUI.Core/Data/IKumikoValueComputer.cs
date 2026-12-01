using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// A reusable computation of a cell value, assigned to <see cref="KumikoColumn.ValueComputer"/> (typically declared
/// once as a XAML resource and shared by several columns or grids). It is the XAML-friendly counterpart of
/// <see cref="KumikoColumn.ValueAccessor"/> and <see cref="KumikoColumn.ValueSetter"/>.
/// </summary>
/// <remarks>
/// <para>
/// The grid calls <see cref="Compute"/> for display, sorting, grouping, filtering, searching, summaries, copying
/// and export. Background view builds (<see cref="KumikoSource.BackgroundRebuildThreshold"/>) call it on a worker
/// thread, so it must be safe to call from several threads and must not touch UI objects. An exception it throws is
/// caught: the cell reads as null and the error is reported through <see cref="KumikoSource.UnboundValueRequested"/>.
/// </para>
/// <para>
/// A computed value depends on properties the grid cannot see, so a change of any item property refreshes the
/// item's cells in a computer column (as for <see cref="KumikoColumn.ValueAccessor"/>). Sorting, filtering and
/// grouping by the column are reapplied when the view is rebuilt (for example by <see cref="KumikoSource.Refresh"/>).
/// </para>
/// </remarks>
public interface IKumikoValueComputer
{
    /// <summary>Computes the value of <paramref name="column"/> for <paramref name="item"/>.</summary>
    /// <param name="item">The row item (never null).</param>
    /// <param name="column">The column being read.</param>
    /// <returns>The cell value, or null.</returns>
    object? Compute(object item, KumikoColumn column);

    /// <summary>
    /// Whether <see cref="TrySetValue"/> can store an edited value for <paramref name="item"/>. The default is false:
    /// the column is read-only (no editor opens) unless the column is also <see cref="KumikoColumn.IsUnbound"/>.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <param name="column">The column being edited.</param>
    /// <returns>True when an editor may open for the cell.</returns>
    bool CanSetValue(object item, KumikoColumn column) => false;

    /// <summary>
    /// Stores an edited value. Return false when the value cannot be stored; the edit is then refused and the item is
    /// left unchanged. The editor's value is passed as is, converted only to the type of the value it replaces (or the
    /// type <see cref="KumikoColumn.ColumnType"/> implies). The default stores nothing and returns false.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <param name="column">The column being edited.</param>
    /// <param name="value">The new value.</param>
    /// <returns>True when the value was stored.</returns>
    bool TrySetValue(object item, KumikoColumn column, object? value) => false;
}
