using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Auto columns (#315): the grid declares no columns and generates them from <see cref="AutoOrder"/> and
/// <see cref="AutoProduct"/> (<c>AutoGenerateColumns="Auto"</c>). <c>AutoGeneratingColumn</c> adjusts a few of them.
/// <c>AnnotationValidation="On"</c> checks edits against the models' DataAnnotations validation attributes (#352).
/// </summary>
public partial class AutoColumnsPage : ContentPage
{
    private bool _products;

    public AutoColumnsPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = AutoColumnsData.Orders();
        kumiko.ValidationFailed += OnValidationFailed;
    }

    // Runs once per generated column, before it is added: tweak, replace or cancel it.
    private void OnAutoGeneratingColumn(object? sender, KumikoAutoGeneratingColumnEventArgs e)
    {
        switch (e.Metadata.PropertyName)
        {
            case nameof(AutoOrder.Id):
                e.Column.Width = 90;
                e.Column.FreezeMode = ColumnFreezeMode.Left;
                break;
            case nameof(AutoOrder.Customer):
            case nameof(AutoProduct.Name):
                e.Column.Width = 160;
                break;
        }
    }

    // A refused commit or toggle: the editor shows the message too, a toggle has no editor to show it on.
    private void OnValidationFailed(object? sender, CellValidationEventArgs e)
    {
        if (!e.Committed)
            validationStatus.Text = $"Refused: {e.Message}";
    }

    private void OnToggleItemsClicked(object? sender, EventArgs e)
    {
        _products = !_products;
        kumiko.ItemsSource = _products ? AutoColumnsData.Products() : AutoColumnsData.Orders();
        itemsToggle.Text = _products ? "Show orders" : "Show products";
    }
}
