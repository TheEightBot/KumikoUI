using System.Collections.ObjectModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's per-cell read-only surface (#358): <c>CellReadOnlyResolver</c> reaches the edit session.</summary>
public class KumikoDataGridReadOnlyCellsTests
{
    private sealed class Person
    {
        public string Name { get; set; } = "";
    }

    [Fact]
    public void CellReadOnlyResolver_IsNullByDefault_AndLocksCells()
    {
        var people = new ObservableCollection<Person> { new() { Name = "Ann" }, new() { Name = "Bob" } };
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false };
        var column = new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 };
        grid.Columns.Add(column);
        Assert.Null(grid.CellReadOnlyResolver);

        Func<object, KumikoColumn, bool> rule = (item, _) => ((Person)item).Name == "Ann";
        grid.CellReadOnlyResolver = rule;

        Assert.Same(rule, grid.EditSession.CellReadOnlyResolver);
        Assert.True(grid.EditSession.IsCellReadOnly(people[0], column));

        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 600 };
        foreach (var (row, opens) in new[] { (0, false), (1, true) })
        {
            grid.Selection.CurrentCell = new CellPosition(row, 0);
            grid.InputController.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.F2 }, scroll, grid.Selection, grid.GridStyle, grid.DataSource);
            Assert.Equal(opens, grid.EditSession.IsEditing);
        }

        grid.CellReadOnlyResolver = null;
        Assert.Null(grid.EditSession.CellReadOnlyResolver);
    }
}
