using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// Predefined column filters (#409) on the MAUI grid: definitions on a column of the grid's column collection filter the
/// rows once their names are checked, and a saved layout holds the names.
/// </summary>
public class KumikoDataGridPredefinedFilterTests
{
    private sealed record Person(string City, int Age);

    private static (KumikoDataGrid Grid, KumikoColumn Age) Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = new ObservableCollection<Person>(new[] { new Person("NY", 20), new Person("LA", 45), new Person("SF", 70) }),
            AnnounceChanges = false, // the announcement needs a real dispatcher
        };
        var age = new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 100, ColumnType = KumikoColumnType.Numeric };
        age.PredefinedFilters.Add(new KumikoPredefinedFilter
        {
            Name = "senior", Text = "65 and over",
            Condition = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThanOrEqual, Value = "65" },
        });
        age.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "young", Text = "Under 30", Predicate = v => v is int n && n < 30 });
        grid.Columns.Add(new KumikoColumn { Header = "City", PropertyName = "City", Width = 100 });
        grid.Columns.Add(age);
        return (grid, age);
    }

    [Fact]
    public void CheckedPredefinedFilters_FilterTheRows_AndTheFilterIsActive()
    {
        var (grid, age) = Grid();
        var filter = new FilterDescription(age) { PredefinedFilterNames = new HashSet<string> { "senior", "young" } };

        grid.DataSource.SetColumnFilter(age, filter);

        Assert.True(age.ActiveFilter!.IsActive);
        Assert.Equal(2, grid.DataSource.RowCount);
    }

    [Fact]
    public void LayoutState_HoldsTheCheckedNames()
    {
        var (grid, age) = Grid();
        grid.DataSource.SetColumnFilter(age, new FilterDescription(age) { PredefinedFilterNames = new HashSet<string> { "young" } });

        var state = KumikoLayoutState.Capture(grid.DataSource);

        Assert.NotNull(state.Columns);
        var saved = Assert.Single(state.Columns, c => c.Filter != null);
        Assert.Equal(new[] { "young" }, saved.Filter!.PredefinedFilters);
    }
}
