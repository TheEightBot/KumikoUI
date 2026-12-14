using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>Pinned rows (#356): favorites bound from the view model, and a rule, over 100,000 rows.</summary>
public partial class FavoritesPage : ContentPage
{
    public FavoritesPage()
    {
        InitializeComponent();
        BindingContext = new FavoritesViewModel();
    }
}
