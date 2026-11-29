using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Dictionary rows (#361, ← SampleApp.Maui DictionaryRowsPage): the rows are <c>Dictionary&lt;string, object?&gt;</c>
/// and <c>ExpandoObject</c> records (<see cref="DictionaryRowsData"/>). The grid reads, sorts, filters, groups and edits
/// them by key with no accessor code, and <c>KumikoColumnFactory.FromDictionaries</c> builds the columns from the keys.
/// </summary>
public sealed partial class DictionaryRowsPage : Page
{
    private readonly ObservableCollection<object> _rows = DictionaryRowsData.Rows();

    public DictionaryRowsPage()
    {
        InitializeComponent();
        kumiko.ItemsSource = _rows;
        SetColumns();
    }

    private void SetColumns()
    {
        kumiko.Columns.Clear();
        foreach (var column in DictionaryRowsData.Columns(_rows))
            kumiko.Columns.Add(column);
    }

    // Plain dictionaries raise no change notifications; building the columns again reads the new key.
    private void OnAddKeyClicked(object sender, RoutedEventArgs e)
    {
        DictionaryRowsData.AddRating(_rows);
        SetColumns();
        addKey.IsEnabled = false;
    }
}
