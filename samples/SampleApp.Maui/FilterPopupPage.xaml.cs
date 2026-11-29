using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Customizing the filter popup (#353): <c>FilterValuesLoading</c> relabels the State codes and reorders and hides Status
/// values, and the Amount column's <c>FilterPopupFactory</c> replaces the popup with a list of ranges. The same page is
/// in the Uno sample.
/// </summary>
public partial class FilterPopupPage : ContentPage
{
    public FilterPopupPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = FilterPopupDemo.CreateRows();
        kumiko.FilterValuesLoading += FilterPopupDemo.OnFilterValuesLoading;
        amountColumn.FilterPopupFactory = FilterPopupDemo.CreateRangePopup;
    }
}
