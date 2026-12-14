using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>Row details (#341, ← SampleApp.Maui RowDetailsPage): the hidden columns or a custom panel under the open rows, over 50,000 rows.</summary>
public sealed partial class RowDetailsPage : Page
{
    public RowDetailsPage()
    {
        this.InitializeComponent();
        DataContext = new RowDetailsViewModel();
    }

    private void OnCollapseAll(object sender, RoutedEventArgs e) => kumiko.CollapseAllRowDetails();
}
