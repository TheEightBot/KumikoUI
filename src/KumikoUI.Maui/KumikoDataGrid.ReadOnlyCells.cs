using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Per-cell read-only rules (#358): <see cref="CellReadOnlyResolver"/> locks single cells by their row's item. The rule
/// lives in Core (<see cref="EditSession.CellReadOnlyResolver"/>); this file is the bindable surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="CellReadOnlyResolver"/> bindable property.</summary>
    public static readonly BindableProperty CellReadOnlyResolverProperty = BindableProperty.Create(
        nameof(CellReadOnlyResolver), typeof(Func<object, KumikoColumn, bool>), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
            ((KumikoDataGrid)b)._editSession.CellReadOnlyResolver = n as Func<object, KumikoColumn, bool>);

    /// <summary>
    /// Decides per cell whether it is read-only: called with the row's item and the column, it returns true when that
    /// cell must not be edited. Every way to edit honors it, Tab skips the cells it marks, and
    /// <see cref="KumikoStyle.ReadOnlyCellStyle"/> on the <see cref="GridStyle"/> can give them a look of their own. Null
    /// (the default) leaves only the <c>IsReadOnly</c> of the grid and of the columns. Forwarded to
    /// <see cref="EditSession.CellReadOnlyResolver"/>.
    /// </summary>
    public Func<object, KumikoColumn, bool>? CellReadOnlyResolver
    {
        get => (Func<object, KumikoColumn, bool>?)GetValue(CellReadOnlyResolverProperty);
        set => SetValue(CellReadOnlyResolverProperty, value);
    }
}
