using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>Hiding the columns the rows are grouped by (#382). <see cref="KumikoSource"/> does it.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="ShowGroupedColumns"/> dependency property.</summary>
    public static readonly DependencyProperty ShowGroupedColumnsProperty =
        DependencyProperty.Register(
            nameof(ShowGroupedColumns), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(true, (d, e) =>
                ((KumikoDataGrid)d)._dataSource.ShowGroupedColumns = (bool)e.NewValue));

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
