using KumikoUI.Core.Models;

namespace KumikoUI.Uno.Tests;

/// <summary>Grid properties that are written into the style win over it, also when the value is the property's default.</summary>
public class KumikoDataGridStyleValuesTests
{
    private static KumikoStyle TallStyle() => new()
    {
        RowHeight = 60,
        HeaderHeight = 70,
        RowHeightMode = KumikoRowHeightMode.Auto,
        MinRowHeight = 20,
        MaxRowHeight = 200,
        CellVerticalPadding = 1,
        VerticalScrollBarVisibility = KumikoScrollBarVisibility.Never,
        RowHeightResolver = (in KumikoRowHeightContext _) => 10,
    };

    private static void SetDefaults(KumikoDataGrid grid)
    {
        grid.RowHeight = 36;
        grid.HeaderHeight = 40;
        grid.RowHeightMode = KumikoRowHeightMode.Fixed;
        grid.MinRowHeight = double.NaN;
        grid.MaxRowHeight = double.NaN;
        grid.CellVerticalPadding = 6;
        grid.VerticalScrollBarVisibility = KumikoScrollBarVisibility.Auto;
        grid.RowHeightResolver = null;
    }

    private static void AssertDefaults(KumikoStyle style)
    {
        Assert.Equal((36f, 40f, KumikoRowHeightMode.Fixed), (style.RowHeight, style.HeaderHeight, style.RowHeightMode));
        Assert.Equal((null, null, 6f), (style.MinRowHeight, style.MaxRowHeight, style.CellVerticalPadding));
        Assert.Equal(KumikoScrollBarVisibility.Auto, style.VerticalScrollBarVisibility);
        Assert.Null(style.RowHeightResolver);
    }

    [Fact]
    public void ADefaultValueSetBeforeTheStyle_WinsOverIt()
    {
        var grid = new KumikoDataGrid();
        SetDefaults(grid);
        grid.GridStyle = TallStyle();
        AssertDefaults(grid.GridStyle);
    }

    [Fact]
    public void ADefaultValueSetAfterTheStyle_WinsOverIt()
    {
        var grid = new KumikoDataGrid { GridStyle = TallStyle() };
        SetDefaults(grid);
        AssertDefaults(grid.GridStyle);
    }

    [Fact]
    public void ADefaultValueSetAsAXamlParserMay_WinsWhenTheStyleIsReplaced()
    {
        var grid = new KumikoDataGrid();
        grid.SetValue(KumikoDataGrid.RowHeightProperty, 36d);
        grid.GridStyle = TallStyle();
        Assert.Equal(36f, grid.GridStyle.RowHeight);
    }

    [Fact]
    public void ValuesNotSet_LeaveTheStyleAlone()
    {
        var grid = new KumikoDataGrid { GridStyle = TallStyle() };
        Assert.Equal((60f, 70f, 20f), (grid.GridStyle.RowHeight, grid.GridStyle.HeaderHeight, grid.GridStyle.MinRowHeight));
    }
}
