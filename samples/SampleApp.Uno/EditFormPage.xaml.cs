using System;
using System.Collections.ObjectModel;
using System.Linq;
using KumikoUI.Core.Editing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SampleApp.Uno;

/// <summary>
/// The form edit mode (#364, ← SampleApp.Maui EditFormPage): with "Edit triggers open the form" on, a double tap, Enter,
/// F2 or typing opens the row's record in a native dialog built from the columns instead of a cell editor. "Edit
/// selected" and "Add person" open the form from code; a new person joins the list only when the form saves. Ages
/// outside 18 to 99 are refused by the grid's validator, in the form as in a cell; the Id column is read-only.
/// </summary>
public sealed partial class EditFormPage : Page
{
    private static readonly string[] Names = { "Ada", "Grace", "Linus", "Margaret", "Alan", "Barbara" };
    private static readonly string[] Cities = { "Oslo", "Rome", "Lima", "Kyiv" };

    private readonly ObservableCollection<Person> _people;

    public EditFormPage()
    {
        this.InitializeComponent();
        _people = new ObservableCollection<Person>(Enumerable.Range(1, 30).Select(i => new Person
        {
            Id = i,
            Name = $"{Names[i % Names.Length]} {i}",
            City = Cities[i % Cities.Length],
            Age = 20 + i % 40,
            Active = i % 3 != 0,
            Joined = new DateTime(2020, 1, 1).AddDays(i * 37.0),
        }));
        kumiko.ItemsSource = _people;
        kumiko.CellValidator = (_, _, value) =>
            value is int age && (age < 18 || age > 99) ? CellValidationResult.Error("Enter an age from 18 to 99.") : CellValidationResult.Valid;
        kumiko.EditFormClosed += (_, e) =>
            statusLabel.Text = e.Committed ? $"Saved {((Person)e.Form.DataItem).Name}" : "Canceled";
    }

    private void OnEditClicked(object sender, RoutedEventArgs e)
    {
        if (kumiko.SelectedItem is Person person)
            kumiko.ShowEditForm(person);
        else
            statusLabel.Text = "Select a row first";
    }

    private void OnAddClicked(object sender, RoutedEventArgs e) =>
        kumiko.ShowNewItemForm(new Person { Id = _people.Count == 0 ? 1 : _people.Max(p => p.Id) + 1, Joined = DateTime.Today, Active = true, Age = 18 });

    private void OnFormModeToggled(object sender, RoutedEventArgs e)
    {
        if (kumiko is null) return; // raised while the page is created, before the grid exists
        kumiko.EditMode = formModeSwitch.IsOn ? KumikoEditMode.Form : KumikoEditMode.InCell;
    }

    private sealed class Person
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string City { get; set; } = "";
        public int Age { get; set; }
        public bool Active { get; set; }
        public DateTime Joined { get; set; }
    }
}
