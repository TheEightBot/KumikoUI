using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>Pinned rows (#356, ← SampleApp.Maui FavoritesPage): favorites bound from the view model, and a rule, over 100,000 rows.</summary>
public sealed partial class FavoritesPage : Page
{
    public FavoritesPage()
    {
        this.InitializeComponent();
        DataContext = new FavoritesViewModel();
    }
}
