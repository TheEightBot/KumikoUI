using KumikoUI.Core.Models;

namespace KumikoUI.Uno.Tests;

/// <summary>The grid's bindable <see cref="KumikoDataGrid.GroupDescriptions"/> follows a grouping change made in the grid (#418).</summary>
[Collection("KumikoDataGrid")] // Uno registers dependency properties without a lock
public class GroupDescriptionsSyncTests
{
    [Fact]
    public void GroupDescriptions_FollowAGroupRemovedFromTheSource_AsTheGroupPanelChipDoes()
    {
        var grid = new KumikoDataGrid();
        var age = new GroupDescription("Age");
        grid.GroupDescriptions.Add(new GroupDescription("Name"));
        grid.GroupDescriptions.Add(age);

        grid.DataSource.RemoveGroupDescription("Name"); // what KumikoInputController.ApplyChipTap calls

        Assert.Equal(new[] { age }, grid.GroupDescriptions);
        Assert.Equal(new[] { age }, grid.DataSource.GroupDescriptions);
    }

    [Fact]
    public void GroupDescriptions_ChangedByTheCollection_DoNotBounceBackThroughTheSource()
    {
        var grid = new KumikoDataGrid();
        int changes = 0;
        grid.GroupDescriptions.CollectionChanged += (_, _) => changes++;

        grid.GroupDescriptions.Add(new GroupDescription("Name"));
        grid.GroupDescriptions.Add(new GroupDescription("Age"));

        Assert.Equal(2, changes);
        Assert.Equal(new[] { "Name", "Age" }, grid.DataSource.GroupDescriptions.Select(g => g.PropertyName));
    }
}
