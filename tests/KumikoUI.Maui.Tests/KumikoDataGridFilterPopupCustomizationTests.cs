using System.Collections.ObjectModel;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's filter popup customization (#353): <c>FilterValuesLoading</c> and <c>FilterPopupShown</c>
/// re-surface the events of the source and the input controller.
/// </summary>
public class KumikoDataGridFilterPopupCustomizationTests
{
    private sealed record Person(string City);

    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = new ObservableCollection<Person>(new[] { new Person("NY"), new Person("LA") }),
            AnnounceChanges = false, // the announcement needs a real dispatcher
        };
        grid.Columns.Add(new KumikoColumn { Header = "City", PropertyName = "City", Width = 150 });
        return grid;
    }

    [Fact]
    public void FilterValuesLoading_IsRaisedWhenTheFilterOpens_AndRelabelsTheList()
    {
        var grid = Grid();
        var loading = new List<KumikoFilterValuesLoadingEventArgs>();
        grid.FilterValuesLoading += (_, e) =>
        {
            loading.Add(e);
            e.Values.Single(v => v.Value == "NY").DisplayText = "New York";
        };

        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 600 };
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
        {
            grid.InputController.HandlePointer(
                new KumikoPointerEventArgs { X = 137, Y = 20, Action = action },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        }

        var popup = Assert.IsType<DrawnFilterPopup>(grid.InputController.ActivePopup);
        Assert.Single(loading);
        Assert.Equal(new[] { "LA", "New York" }, popup.VisibleDisplayTexts);
    }

    [Fact]
    public void TheEvent_CanBeUnsubscribed()
    {
        var grid = Grid();
        int calls = 0;
        EventHandler<KumikoFilterValuesLoadingEventArgs> loading = (_, _) => calls++;
        grid.FilterValuesLoading += loading;
        grid.FilterValuesLoading -= loading;

        grid.DataSource.GetFilterValues(grid.Columns[0]);

        Assert.Equal(0, calls);
    }

    [Fact]
    public void FilterPopupShown_ReportsTheColumnsOwnPopup()
    {
        var grid = Grid();
        var box = new DrawnTextBox { Bounds = new KumikoRect(0, 0, 160, 30) };
        grid.Columns[0].FilterPopupFactory = _ => box;
        var shown = new List<KumikoFilterPopupEventArgs>();
        grid.FilterPopupShown += (_, e) => shown.Add(e);

        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 600 };
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
        {
            grid.InputController.HandlePointer(
                new KumikoPointerEventArgs { X = 137, Y = 20, Action = action },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        }

        var args = Assert.Single(shown);
        Assert.Same(grid.Columns[0], args.Column);
        Assert.Same(box, args.Popup);
        Assert.Same(box, grid.InputController.ActiveTextInput);
    }
}
