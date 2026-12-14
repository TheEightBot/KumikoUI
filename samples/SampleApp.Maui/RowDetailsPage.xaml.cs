using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>Row details (#341): the hidden columns or a custom panel under the open rows, over 50,000 rows.</summary>
public partial class RowDetailsPage : ContentPage
{
    public RowDetailsPage()
    {
        InitializeComponent();
        BindingContext = new RowDetailsViewModel();
    }

    private void OnCollapseAll(object? sender, EventArgs e) => kumiko.CollapseAllRowDetails();
}
