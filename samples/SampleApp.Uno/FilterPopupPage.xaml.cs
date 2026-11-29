using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Customizing the filter popup (#353, ← SampleApp.Maui FilterPopupPage): <c>FilterValuesLoading</c> relabels the State
/// codes and reorders and hides Status values, and the Amount column's <c>FilterPopupFactory</c> replaces the popup with a
/// list of ranges.
/// </summary>
public sealed partial class FilterPopupPage : Page
{
    public FilterPopupPage()
    {
        this.InitializeComponent();
        kumiko.ItemsSource = FilterPopupDemo.CreateRows();
        kumiko.FilterValuesLoading += FilterPopupDemo.OnFilterValuesLoading;
        amountColumn.FilterPopupFactory = FilterPopupDemo.CreateRangePopup;
    }
}
