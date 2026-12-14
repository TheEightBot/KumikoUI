using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Customizing the filter popup (#353): <c>FilterValuesLoading</c> relabels the State codes and reorders and hides Status
/// values, and <c>FilterPopupFactory</c> gives Amount a popup of ranges. The same page is in the Uno sample.
/// </summary>
public partial class FilterPopupPage : ContentPage
{
    public FilterPopupPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = FilterPopupDemo.CreateRows();
        kumiko.FilterValuesLoading += FilterPopupDemo.OnFilterValuesLoading;
        kumiko.Columns.First(c => c.PropertyName == nameof(FilterPopupRow.Amount)).FilterPopupFactory = FilterPopupDemo.CreateRangePopup;
    }
}
