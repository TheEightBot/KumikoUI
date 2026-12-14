using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Where the filter popup opens: directly under the header, whatever is above or in the header band.</summary>
public class FilterPopupBelowHeaderTests
{
    private static DrawnFilterPopup Open(InputGrid grid)
    {
        var bands = KumikoGridGeometry.Compute(grid.Style, grid.Source);
        float y = bands.GroupPanelHeight + (bands.ColumnHeaderTop + bands.ColumnHeaderBottom) / 2;
        grid.Tap(InteractionGeometry.FilterIconRect(0, grid.Name, grid.Style).X + 2, y);
        return Assert.IsType<DrawnFilterPopup>(grid.Input.ActivePopup);
    }

    /// <summary>A frame as the hosts draw it: the grid, then its popups.</summary>
    private static void DrawFrame(InputGrid grid)
    {
        grid.Render();
        grid.Input.PopupManager.DrawPopups(new RecordingDrawingContext());
    }

    private static InputGrid NewGrid(Action<InputGrid>? configure = null) =>
        new(viewportHeight: 900, viewportWidth: 600, configure: configure);

    [Fact]
    public void WithoutAGroupPanel_ItOpensUnderTheHeader() => Assert.Equal(40, Open(NewGrid()).Bounds.Y, 0.5f);

    [Fact]
    public void UnderAGroupPanel_ItOpensUnderTheHeader_NotOverIt()
    {
        var grid = NewGrid(g => g.Source.AddGroupDescription(new GroupDescription("City")));
        var popup = Open(grid);
        Assert.Equal(80, popup.Bounds.Y, 0.5f); // panel 40 + header 40
        DrawFrame(grid);
        Assert.Equal(80, popup.Bounds.Y, 0.5f);
    }

    [Fact]
    public void ItFollowsTheHeader_WhenTheGroupPanelGoesAway()
    {
        var grid = NewGrid(g => g.Source.AddGroupDescription(new GroupDescription("City")));
        var popup = Open(grid);
        grid.Source.ClearGroupDescriptions();
        DrawFrame(grid);
        Assert.Equal(40, popup.Bounds.Y, 0.5f);
    }

    [Fact]
    public void BandsAndTheFilterRow_AreAboveIt_BelowAGroupPanelToo()
    {
        var grid = NewGrid(g =>
        {
            g.Source.AddGroupDescription(new GroupDescription("City"));
            g.Style.ShowFilterRow = true;
            g.Source.SetColumnBands([new KumikoColumnBand { Key = "a", Header = "A" }]);
            g.Name.BandKey = "a";
        });
        Assert.Equal(KumikoGridGeometry.Compute(grid.Style, grid.Source).ViewportHeaderBottom, Open(grid).Bounds.Y, 0.5f);
    }
}
