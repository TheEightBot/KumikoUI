using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Uno.Tests.Accessibility;

namespace KumikoUI.Uno.Tests;

/// <summary>Grouping by the user on the Uno <see cref="KumikoDataGrid"/> (#347): its properties, its event, and the bound collection.</summary>
[Collection(UnoControlCollection.Name)]
public class KumikoDataGridGroupPanelTests
{
    [Fact]
    public void ShowGroupPanel_IsTheStyles_UntilSet_AndThenSurvivesAThemeAndAReplacedStyle()
    {
        var grid = new KumikoDataGrid();
        Assert.Null(grid.ShowGroupPanel);
        Assert.False(grid.GridStyle.ShowGroupPanel);
        grid.ShowGroupPanel = true;
        grid.Theme = KumikoThemeMode.Dark;
        Assert.True(grid.GridStyle.ShowGroupPanel);
        grid.GridStyle = new KumikoStyle();
        Assert.True(grid.GridStyle.ShowGroupPanel);
    }

    [Fact]
    public void AllowGroupingByDrag_IsOnByDefault_AndReachesTheController()
    {
        var grid = new KumikoDataGrid();
        Assert.True(grid.AllowGroupingByDrag);
        Assert.True(grid.InputController.AllowGroupingByDrag);
        grid.AllowGroupingByDrag = false;
        Assert.False(grid.InputController.AllowGroupingByDrag);
    }

    [Fact]
    public void GroupDescriptions_FollowsADroppedHeader_AMovedChip_AndOneDraggedOut()
    {
        var grid = new KumikoDataGrid { AnnounceChanges = false, ShowGroupPanel = true };
        grid.Columns.Add(new KumikoColumn { Header = "City", PropertyName = "City", Width = 100 });
        grid.Columns.Add(new KumikoColumn { Header = "Dept", PropertyName = "Dept", Width = 100 });
        grid.GroupDescriptions.Add(new GroupDescription("Dept"));
        var asked = new List<string>();
        grid.GroupDropping += (_, e) => asked.Add(e.Column.Header + e.InsertIndex);

        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 300 };
        var selection = new KumikoSelectionModel(grid.DataSource);
        void Send(InputAction action, float x, float y) => grid.InputController.HandlePointer(
            new KumikoPointerEventArgs { Action = action, X = x, Y = y, Button = PointerButton.Primary, ClickCount = 1 },
            scroll, selection, grid.GridStyle, grid.DataSource);
        void Drag(float x, float y, float toX, float toY)
        {
            Send(InputAction.Pressed, x, y);
            Send(InputAction.Moved, (x + toX) / 2, (y + toY) / 2);
            Send(InputAction.Moved, toX, toY);
            Send(InputAction.Released, toX, toY);
        }
        string Groups() => string.Join(',', grid.GroupDescriptions.Select(g => g.PropertyName));

        Drag(30, 60, 500, 20);
        Assert.Equal("Dept,City", Groups());
        Assert.Equal(["City1"], asked);
        Drag(130, 20, 590, 20); // the first chip, past the last one
        Assert.Equal("City,Dept", Groups());
        Drag(130, 20, 130, 200);
        Assert.Equal("Dept", Groups());
    }

    [Fact]
    public void ShowGroupedColumns_ReachesTheSource_AndFollowsTheBoundGrouping()
    {
        var grid = new KumikoDataGrid { AnnounceChanges = false };
        Assert.True(grid.ShowGroupedColumns);
        grid.ShowGroupedColumns = false;
        grid.Columns.Add(new KumikoColumn { PropertyName = "Name" });
        grid.Columns.Add(new KumikoColumn { PropertyName = "City" });
        grid.GroupDescriptions.Add(new GroupDescription("City"));
        Assert.False(grid.Columns[1].IsShown);
        Assert.True(grid.Columns[1].IsVisible);
        grid.GroupDescriptions.Clear();
        Assert.True(grid.Columns[1].IsShown);
    }
}
