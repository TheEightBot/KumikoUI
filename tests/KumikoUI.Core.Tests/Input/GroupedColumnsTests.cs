using KumikoUI.Core.Components;
using KumikoUI.Core.Export;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary><see cref="KumikoSource.ShowGroupedColumns"/> off: the columns the rows are grouped by leave the grid (#382).</summary>
public class GroupedColumnsTests
{
    private static InputGrid Grid(Action<InputGrid>? configure = null) => new(viewportWidth: 600, configure: g =>
    {
        g.Source.ShowGroupedColumns = false;
        configure?.Invoke(g);
    });

    private static string Shown(InputGrid g) => string.Join(" ", g.Source.DisplayColumns.Select(c => c.Header));

    private static void Group(InputGrid g, string property) => g.Source.AddGroupDescription(new GroupDescription(property));

    [Fact]
    public void ByDefault_AGroupedColumnStays()
    {
        var g = new InputGrid();
        Assert.True(g.Source.ShowGroupedColumns);
        Group(g, "City");
        Assert.Equal("Name Age City Dept Score", Shown(g));
        Assert.True(g.City.IsShown);
    }

    [Fact]
    public void Grouping_HidesTheColumn_AndUngroupingShowsIt_WithoutTouchingIsVisible()
    {
        var g = Grid();
        Group(g, "City");
        Group(g, "Dept");
        Assert.Equal("Name Age Score", Shown(g));
        Assert.True(g.City.IsVisible);
        Assert.False(g.City.IsShown);

        g.Source.MoveGroupDescription(0, 1);
        Assert.Equal("Name Age Score", Shown(g));
        g.Source.RemoveGroupDescription("City");
        Assert.Equal("Name Age City Score", Shown(g));
        g.Source.ClearGroupDescriptions();
        Assert.Equal("Name Age City Dept Score", Shown(g));
    }

    [Fact]
    public void ReplacingTheGrouping_ChangesTheColumnsOnce()
    {
        var g = Grid();
        Group(g, "City");
        var changes = new List<KumikoColumnsChangeKind>();
        var shown = new List<string?>();
        g.Source.ColumnsChanged += (_, e) => changes.Add(e.Kind);
        g.City.PropertyChanged += (_, e) => shown.Add(e.PropertyName);

        g.Source.SetGroupDescriptions(new[] { new GroupDescription("City"), new GroupDescription("Dept") });
        Assert.Equal(new[] { KumikoColumnsChangeKind.Visibility }, changes); // Dept only; City stayed hidden
        Assert.Empty(shown);

        g.Source.SetGroupDescriptions(null);
        Assert.Equal(new[] { KumikoColumnsChangeKind.Visibility, KumikoColumnsChangeKind.Reset }, changes);
        Assert.Equal(new[] { nameof(KumikoColumn.IsShown) }, shown);
    }

    [Fact]
    public void RemovingTheChip_ShowsTheColumn()
    {
        var g = Grid();
        Group(g, "City");
        g.Render();
        var chip = g.Input.HitTester.ChipBounds(0, g.Style, g.Source);
        float x = chip.Right - 4;
        Assert.Equal(HitRegion.GroupPanelChipRemove, g.Hit(x, chip.Y + chip.Height / 2).Region);
        g.Tap(x, chip.Y + chip.Height / 2);
        Assert.Equal("Name Age City Dept Score", Shown(g));
    }

    [Fact]
    public void TogglingTheProperty_FollowsTheCurrentGrouping()
    {
        var g = new InputGrid();
        Group(g, "City");
        int version = g.Source.ColumnLayoutVersion;
        g.Source.ShowGroupedColumns = false;
        Assert.Equal("Name Age Dept Score", Shown(g));
        Assert.NotEqual(version, g.Source.ColumnLayoutVersion);
        g.Source.ShowGroupedColumns = true;
        Assert.Equal("Name Age City Dept Score", Shown(g));
    }

    [Fact]
    public void AColumnTheUserHid_StaysHiddenAfterUngrouping()
    {
        var g = Grid(g => g.City.IsVisible = false);
        int changes = 0;
        g.Source.ColumnsChanged += (_, _) => changes++;
        Group(g, "City");
        g.Source.ClearGroupDescriptions();
        Assert.False(g.City.IsShown);
        Assert.Equal(0, changes); // nothing on screen changed
    }

    [Fact]
    public void AGroupingThatIsNoColumn_HidesNothing()
    {
        var g = Grid();
        g.Source.AddGroupDescription(new GroupDescription("Initial") { KeySelector = _ => "all" });
        Assert.Equal("Name Age City Dept Score", Shown(g));
    }

    [Fact]
    public void ReplacedColumns_FollowTheGrouping_AndTheOldOnesAreFree()
    {
        var g = Grid();
        Group(g, "City");
        var city = new KumikoColumn { Header = "Town", PropertyName = "City" };
        g.Source.SetColumns(new[] { g.Name, city });
        Assert.Equal("Name", Shown(g));
        Assert.True(g.City.IsShown);

        city.PropertyName = "Dept";
        Assert.Equal("Name Town", Shown(g));
    }

    [Fact]
    public void TheCurrentCell_MovesToTheNearestShownColumn_AndKeysSkipTheHiddenOne()
    {
        var g = Grid();
        g.Source.SetItems(g.Items.Take(4).ToList());
        g.Select(1, 2);
        Group(g, "City");
        Assert.Equal(3, g.Selection.CurrentCell.Column); // Dept

        g.Key(KumikoKey.Left);
        Assert.Equal(1, g.Selection.CurrentCell.Column);
        g.Key(KumikoKey.Right);
        Assert.Equal(3, g.Selection.CurrentCell.Column);
    }

    [Fact]
    public void HitTesting_AndTheFrame_SkipTheHiddenColumn()
    {
        var g = Grid();
        Group(g, "City");
        g.Render();
        Assert.Same(g.Dept, g.Hit(210, g.Style.GroupPanelHeight + InputGrid.HeaderY).Column);
        Assert.Equal(400f, g.Scroll.ContentWidth);
        Assert.DoesNotContain(g.RenderRecorded().Texts, t => t.Text == "Oslo");
    }

    [Fact]
    public void CopyingAndExporting_LeaveTheColumnOut()
    {
        var g = Grid();
        Group(g, "City");
        string copied = KumikoTsvFormatter.Format(g.Source, new[] { 1 }, includeHeaders: true);
        Assert.StartsWith("Name\tAge\tDept\tScore", copied);
        Assert.StartsWith("Name,Age,Dept,Score", g.Source.ExportToCsvString());
        Assert.StartsWith("Name,Age,City,Dept,Score",
            g.Source.ExportToCsvString(new KumikoUI.Core.Export.KumikoExportOptions { IncludeHiddenColumns = true }));
    }

    [Fact]
    public void TheSavedLayout_KeepsTheUsersChoice()
    {
        var g = Grid();
        Group(g, "City");
        var state = KumikoLayoutState.Capture(g.Source);
        Assert.All(state.Columns!, c => Assert.True(c.IsVisible));

        var other = Grid();
        state.ApplyTo(other.Source);
        Assert.Equal("Name Age Dept Score", Shown(other));
        Assert.True(other.City.IsVisible);
        other.Source.ClearGroupDescriptions();
        Assert.Equal("Name Age City Dept Score", Shown(other));
    }

    [Fact]
    public void AnEditOnTheColumn_EndsWhenItIsHidden()
    {
        var g = Grid();
        g.Source.ColumnsChanged += (_, _) => g.Input.OnColumnsChanged(g.Selection, g.Source); // as both hosts connect them
        g.Select(1, 2);
        g.Key(KumikoKey.F2);
        Assert.True(g.Edit.IsEditing);
        Group(g, "City");
        Assert.False(g.Edit.IsEditing);
        Assert.Equal(3, g.Selection.CurrentCell.Column);
    }

    [Fact]
    public void TheLastShownColumn_CannotBeHidden()
    {
        var g = Grid(g => { g.Age.IsVisible = g.Dept.IsVisible = g.Score.IsVisible = false; });
        Group(g, "City");
        Assert.Equal("Name", Shown(g));
        Assert.False(g.Source.SetColumnVisible(g.Name, false));
        Assert.Equal(1, g.Source.VisibleColumnCount);
    }

    [Fact]
    public void GroupingByEveryColumn_StillDraws()
    {
        var g = Grid(g => { g.Age.IsVisible = g.Dept.IsVisible = g.Score.IsVisible = g.Name.IsVisible = false; });
        g.Select(1, 2);
        Group(g, "City");
        g.Render();
        g.Key(KumikoKey.Down);
        g.Tap(50, 130);
        Assert.Empty(g.Source.DisplayColumns);
        g.Source.ClearGroupDescriptions();
        Assert.Equal("City", Shown(g));
    }

    [Fact]
    public void Search_ReadsTheShownColumns()
    {
        var g = Grid();
        g.Source.SearchFiltersRows = true;
        g.Source.SearchText = "Oslo";
        Assert.Equal(15, g.Source.RowCount);
        Group(g, "City");
        Assert.Equal(0, g.Source.RowCount);
        g.Source.ShowGroupedColumns = true;
        Assert.Equal(16, g.Source.RowCount); // one group header
    }
}
