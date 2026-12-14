using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Stacked column headers (#346, ← SampleApp.Maui QuarterlySalesPage): <c>ColumnBands</c> puts the quarters, and Sales
/// over both, above the columns whose <c>BandKey</c> names them, with a frozen column and 100,000 rows.
/// </summary>
public sealed partial class QuarterlySalesPage : Page
{
    public QuarterlySalesPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = QuarterlySalesData.Rows();
    }
}
