using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>Hiding the columns the rows are grouped by (#382). <see cref="KumikoSource"/> does it.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="ShowGroupedColumns"/> bindable property.</summary>
    public static readonly BindableProperty ShowGroupedColumnsProperty = BindableProperty.Create(
        nameof(ShowGroupedColumns), typeof(bool), typeof(KumikoDataGrid), true,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._dataSource.ShowGroupedColumns = (bool)n);

    /// <summary>
    /// Whether a column stays in the grid while the rows are grouped by it. When false, grouping by a column hides it and
    /// ungrouping shows it again, without changing <see cref="KumikoColumn.IsVisible"/>. Default: true.
    /// </summary>
    public bool ShowGroupedColumns
    {
        get => (bool)GetValue(ShowGroupedColumnsProperty);
        set => SetValue(ShowGroupedColumnsProperty, value);
    }
}
