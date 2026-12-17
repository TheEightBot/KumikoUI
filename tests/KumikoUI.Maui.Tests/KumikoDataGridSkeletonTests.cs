namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's skeleton rows (#390): the bindable properties reach the source.</summary>
public class KumikoDataGridSkeletonTests
{
    [Fact]
    public void TheProperties_AreOff_AndReachTheSource()
    {
        var grid = new KumikoDataGrid { AnnounceChanges = false };
        Assert.False(grid.ShowSkeletonRows || grid.IsLoading || grid.DataSource.ShowSkeletonRows || grid.DataSource.IsLoading);

        grid.ShowSkeletonRows = true;
        Assert.True(grid.DataSource.ShowSkeletonRows);
        grid.IsLoading = true;
        Assert.True(grid.DataSource.IsLoading);

        grid.IsLoading = false;
        Assert.False(grid.DataSource.IsLoading);
    }
}
