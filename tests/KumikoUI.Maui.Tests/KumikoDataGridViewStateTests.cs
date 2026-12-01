using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's <see cref="KumikoDataGrid.ViewState"/> (#393): a view model's state is applied to the grid,
/// user changes are written back, <see cref="KumikoDataGrid.GroupDescriptions"/> mirrors it, and a recreated page
/// gets the same view back.
/// </summary>
public class KumikoDataGridViewStateTests
{
    private sealed record Person(string Name, int Age, string City);

    private static readonly ObservableCollection<Person> People = new(Enumerable.Range(0, 12)
        .Select(i => new Person($"P{i:D2}", 20 + i % 4, i % 2 == 0 ? "Oslo" : "Rome")));

    /// <summary>A grid as a page builds it: properties first or last, columns added one by one.</summary>
    private static KumikoDataGrid NewGrid(KumikoViewState? state, bool stateFirst = true)
    {
        // No announcements: the screen reader is not implemented on the plain net10.0 test host.
        var grid = new KumikoDataGrid { AnnounceChanges = false };
        if (stateFirst) grid.ViewState = state;
        grid.ItemsSource = People;
        foreach (var name in new[] { "Name", "Age", "City" })
            grid.Columns.Add(new KumikoColumn { Header = name, PropertyName = name });
        if (!stateFirst) grid.ViewState = state;
        return grid;
    }

    private static KumikoViewState AgeDescendingInOslo()
    {
        var state = new KumikoViewState();
        using (state.DeferChanges())
        {
            state.Sorts.Add(new KumikoSortState("Age", KumikoSortDirection.Descending));
            state.Filters.Add(KumikoColumnFilterState.FromValues("City", new[] { "Oslo" }));
        }
        return state;
    }

    private static List<Person> Rows(KumikoDataGrid grid) =>
        Enumerable.Range(0, grid.DataSource.RowCount).Where(r => !grid.DataSource.IsNonDataRow(r))
            .Select(r => (Person)grid.DataSource.GetItem(r)).ToList();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ViewState_IsApplied_WhetherItIsSetBeforeOrAfterTheColumns(bool stateFirst)
    {
        var grid = NewGrid(AgeDescendingInOslo(), stateFirst);

        var rows = Rows(grid);
        Assert.All(rows, p => Assert.Equal("Oslo", p.City));
        Assert.Equal(rows.OrderByDescending(p => p.Age).Select(p => p.Age), rows.Select(p => p.Age));
    }

    [Fact]
    public void ARecreatedPage_GetsTheSameView_FromTheViewModelsState()
    {
        var state = AgeDescendingInOslo();
        var first = NewGrid(state);
        first.DataSource.ToggleSort(first.DataSource.Columns[0]); // the user sorts by name

        var second = NewGrid(state); // the page is built again over the same view model

        Assert.Equal(new[] { "Name" }, second.DataSource.ActiveSortColumns.Select(c => c.PropertyName));
        Assert.Equal("City", Assert.Single(second.DataSource.ActiveFilters).Column.PropertyName);
        Assert.Equal(Rows(first), Rows(second));
    }

    [Fact]
    public void UserChanges_AreWrittenBack_AndGroupDescriptionsMirrorTheState()
    {
        var state = new KumikoViewState();
        var grid = NewGrid(state);

        state.Groups.Add(new GroupDescription("City"));
        Assert.Equal(new[] { "City" }, grid.GroupDescriptions.Select(g => g.PropertyName));

        grid.DataSource.ToggleSort(grid.DataSource.Columns[1]);
        Assert.Equal(new[] { new KumikoSortState("Age", KumikoSortDirection.Ascending) }, state.Sorts);

        grid.DataSource.RemoveGroupDescription("City"); // what the grouping panel chip calls
        Assert.Empty(state.Groups);
        Assert.Empty(grid.GroupDescriptions);

        grid.GroupDescriptions.Add(new GroupDescription("Age")); // the other way round
        Assert.Equal(new[] { "Age" }, state.Groups.Select(g => g.PropertyName));
    }

    [Fact]
    public void ApplyLayoutState_IsWrittenIntoTheViewState()
    {
        var state = AgeDescendingInOslo();
        var grid = NewGrid(state);
        var layout = new KumikoLayoutState
        {
            Columns = new() { new KumikoColumnLayoutState { Key = "Name", SortDirection = KumikoSortDirection.Descending, SortOrder = 1 } },
            Groups = null,
        };

        grid.ApplyLayoutState(layout);

        Assert.Equal(new[] { new KumikoSortState("Name", KumikoSortDirection.Descending) }, state.Sorts);
        Assert.Equal("City", Assert.Single(state.Filters).ColumnKey); // the layout does not mention City

    }

    [Fact]
    public void SettingViewStateToNull_KeepsTheView_AndStopsFollowingTheState()
    {
        var state = AgeDescendingInOslo();
        var grid = NewGrid(state);

        grid.ViewState = null;
        state.Sorts.Clear();

        Assert.Equal(new[] { "Age" }, grid.DataSource.ActiveSortColumns.Select(c => c.PropertyName));
    }

    [Fact]
    public void ViewState_BindsTwoWayByDefault()
    {
        Assert.Equal(BindingMode.TwoWay, KumikoDataGrid.ViewStateProperty.DefaultBindingMode);
    }
}
