using System.Collections.ObjectModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Xaml;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// Computed and unbound columns declared in MAUI XAML (#378): <c>Expression</c>, <c>IsUnbound</c> and a
/// <c>ValueComputer</c> given as a <c>StaticResource</c> reach the grid's source and read their values.
/// </summary>
public class KumikoDataGridComputedColumnsTests
{
    private const string Xaml = """
        <ContentView xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
                     xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
                     xmlns:dg="clr-namespace:KumikoUI.Maui;assembly=KumikoUI.Maui.Tests"
                     xmlns:core="clr-namespace:KumikoUI.Core.Models;assembly=KumikoUI.Core"
                     xmlns:t="clr-namespace:KumikoUI.Maui.Tests;assembly=KumikoUI.Maui.Tests">
            <ContentView.Resources>
                <t:XamlHalfQuantity x:Key="Half" />
            </ContentView.Resources>
            <dg:KumikoDataGrid x:Name="grid" AnnounceChanges="False">
                <dg:KumikoDataGrid.Columns>
                    <core:KumikoColumn Header="Total" Key="Total" Expression="Quantity * UnitPrice" ColumnType="Numeric" Format="C" />
                    <core:KumikoColumn Header="Half" Key="Half" ValueComputer="{StaticResource Half}" />
                    <core:KumikoColumn Header="Note" Key="Note" IsUnbound="True" />
                </dg:KumikoDataGrid.Columns>
            </dg:KumikoDataGrid>
        </ContentView>
        """;

    [Fact]
    public void ComputedColumnsDeclaredInXaml_ReadTheirValues()
    {
        var view = new ContentView().LoadFromXaml(Xaml);
        var grid = Assert.IsType<KumikoDataGrid>(view.Content);
        var lines = new ObservableCollection<XamlLine> { new() { Quantity = 4, UnitPrice = 2.5m } };
        grid.ItemsSource = lines;

        var columns = grid.DataSource.Columns;
        Assert.Equal("Quantity * UnitPrice", columns[0].Expression);
        Assert.IsType<XamlHalfQuantity>(columns[1].ValueComputer);
        Assert.True(columns[2].IsUnbound);

        Assert.Equal(10m, grid.DataSource.GetCellValue(0, columns[0]));
        Assert.Equal(2m, grid.DataSource.GetCellValue(0, columns[1]));
        columns[2].SetUnboundValue(lines[0], "note");
        Assert.Equal("note", grid.DataSource.GetCellValue(0, columns[2]));
    }
}

/// <summary>A row for the XAML test (a top-level type, as the XAML loader resolves them).</summary>
public sealed class XamlLine
{
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

/// <summary>A value computer declared as a XAML resource in the test.</summary>
public sealed class XamlHalfQuantity : IKumikoValueComputer
{
    public object? Compute(object item, KumikoColumn column) => ((XamlLine)item).Quantity / 2m;
}
