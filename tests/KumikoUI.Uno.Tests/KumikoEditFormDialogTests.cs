using System.Collections.ObjectModel;
using System.Globalization;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The Uno grid's built-in edit form (#364): the dialog builds a native editor per field of the Core form model, labels
/// each one for assistive technology, and writes through the model on Save. Text boxes and date and time pickers cannot be
/// created without a running Uno app (they read the app's languages), so the dialog is exercised with check box and
/// choice fields, and the date and clock mappings of the other editors are tested on their own.
/// </summary>
public class KumikoEditFormDialogTests
{
    public sealed class Settings
    {
        public bool Active { get; set; }
        public bool? Verified { get; set; }
        public string Team { get; set; } = "";
    }

    private static (ObservableCollection<Settings> Items, KumikoEditForm Form) Form(bool isNewItem = false, Func<int, int, object?, CellValidationResult>? validator = null)
    {
        var items = new ObservableCollection<Settings> { new() { Active = true, Team = "Blue" } };
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean },
            new KumikoColumn { Header = "Verified", PropertyName = "Verified", ColumnType = KumikoColumnType.Boolean, IsThreeState = true },
            new KumikoColumn { Header = "Team", PropertyName = "Team", ColumnType = KumikoColumnType.ComboBox, EditorItemsString = "Blue,Red" },
        });
        source.SetItems(items);
        var session = new EditSession { CellValidator = validator };
        return (items, session.CreateEditForm(source, isNewItem ? new Settings() : items[0], isNewItem));
    }

    private static Control Editor(KumikoEditFormDialog dialog, int field) =>
        (Control)((StackPanel)dialog.FieldsPanel.Children[field]).Children[0];

    [Fact]
    public void TheDialog_HasANativeEditorPerField_LabeledForAssistiveTechnology()
    {
        var (_, form) = Form();

        var dialog = new KumikoEditFormDialog(form, new KumikoStyle(), template: null);

        Assert.Equal(KumikoStrings.Default.EditFormTitle, dialog.Title);
        Assert.Equal(KumikoStrings.Default.EditFormSave, dialog.PrimaryButtonText);
        Assert.Equal(KumikoStrings.Default.EditFormCancel, dialog.CloseButtonText);
        Assert.Equal(ContentDialogButton.Primary, dialog.DefaultButton); // Enter saves
        var active = Assert.IsType<CheckBox>(Editor(dialog, 0));
        Assert.True(active.IsChecked);
        Assert.False(active.IsThreeState);
        Assert.Equal("Active", AutomationProperties.GetName(active));
        var verified = Assert.IsType<CheckBox>(Editor(dialog, 1));
        Assert.True(verified.IsThreeState);
        Assert.Null(verified.IsChecked);
        Assert.Equal(0, Assert.IsType<ComboBox>(Editor(dialog, 2)).SelectedIndex);
        Assert.Same(active, dialog.FirstEditor);
    }

    [Fact]
    public void EditingTheNativeEditors_AndSaving_WritesTheRecord()
    {
        var (items, form) = Form();
        var dialog = new KumikoEditFormDialog(form, new KumikoStyle(), template: null);

        form.Fields[0].Value = false; // the check boxes report through Checked/Unchecked, which need a running app
        ((ComboBox)Editor(dialog, 2)).SelectedIndex = 1;

        Assert.True(dialog.TrySave());
        Assert.Equal((false, "Red"), (items[0].Active, items[0].Team));
        Assert.False(form.IsOpen);
    }

    [Fact]
    public void ARefusedSave_ShowsTheFieldsMessage_AnnouncesIt_AndWritesNothing()
    {
        var (items, form) = Form(validator: (_, _, v) => v is "Red" ? CellValidationResult.Error("Red is full.") : CellValidationResult.Valid);
        var dialog = new KumikoEditFormDialog(form, new KumikoStyle(), template: null);
        string? announced = null;
        dialog.SaveRefused += (_, message) => announced = message;

        ((ComboBox)Editor(dialog, 2)).SelectedIndex = 1;

        Assert.False(dialog.TrySave());
        Assert.Equal("Blue", items[0].Team);
        Assert.True(form.IsOpen);
        Assert.Equal("Team: Red is full.", announced);
        var error = (TextBlock)((StackPanel)dialog.FieldsPanel.Children[2]).Children[1];
        Assert.Equal("Red is full.", error.Text);
    }

    private sealed class Rows : IKumikoVirtualSource
    {
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) => Task.FromResult(1);

        public Task<IReadOnlyList<object>> GetRangeAsync(int startIndex, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<object>>([new Settings { Team = "Blue" }]);
    }

    [Fact]
    public void ARowThatGoes_WhileItsFormIsRefused_IsShownAndAnnouncedByTheDialog()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[] { new KumikoColumn { Header = "Team", PropertyName = "Team", ColumnType = KumikoColumnType.ComboBox, EditorItemsString = "Blue,Red" } });
        source.VirtualSource = new Rows();
        source.VirtualRowsOrNull!.ObserveFrame(0, 0, 0);
        var session = new EditSession { CellValidator = (_, _, _) => CellValidationResult.Error("Red is full.") };
        var dialog = new KumikoEditFormDialog(session.CreateEditForm(source, source.GetItem(0)), new KumikoStyle(), template: null);
        var announced = new List<string>();
        dialog.SaveRefused += (_, message) => announced.Add(message);
        ((ComboBox)Editor(dialog, 0)).SelectedIndex = 1;

        source.ToggleSort(source.Columns[0]);

        Assert.True(dialog.Form.IsOpen);
        Assert.Equal(KumikoStrings.Default.EditFormRowGone, Assert.Single(announced));
        Assert.Equal(KumikoStrings.Default.EditFormRowGone, ((TextBlock)dialog.FieldsPanel.Children[^1]).Text);
    }

    [Fact]
    public void ANewRecordDialog_IsTitledNew_AndAddsTheRecordOnSave()
    {
        var (items, form) = Form(isNewItem: true);
        var dialog = new KumikoEditFormDialog(form, new KumikoStyle(), template: null);

        Assert.Equal(KumikoStrings.Default.EditFormNewTitle, dialog.Title);
        ((ComboBox)Editor(dialog, 2)).SelectedIndex = 1;
        Assert.True(dialog.TrySave());

        Assert.Equal(2, items.Count);
        Assert.Equal("Red", items[1].Team);
    }

    [Fact]
    public void ReadOnlyFields_DisableTheirEditors()
    {
        var (_, form) = Form();
        form.Fields[2].Column.IsReadOnly = true;
        var readOnly = new EditSession().CreateEditForm(form.DataSource, form.DataItem);

        var dialog = new KumikoEditFormDialog(readOnly, new KumikoStyle(), template: null);

        Assert.False(Editor(dialog, 2).IsEnabled);
        Assert.True(Editor(dialog, 0).IsEnabled);
    }

    [Fact]
    public void PickerDates_KeepTheCalendarDay()
    {
        var date = new DateTime(2024, 2, 29, 18, 30, 0);

        Assert.Equal(new DateTime(2024, 2, 29), KumikoEditFormDialog.ToPickerDate(date)!.Value.DateTime);
        Assert.Null(KumikoEditFormDialog.ToPickerDate(null));
        Assert.Equal(new DateTime(2024, 2, 29), KumikoEditFormDialog.FromPickerDate(new DateTimeOffset(date, TimeSpan.FromHours(-8))));
        Assert.Null(KumikoEditFormDialog.FromPickerDate(null));
    }

    [Fact]
    public void TimePickers_UseTheColumnsClock()
    {
        Assert.Equal("24HourClock", KumikoEditFormDialog.ClockFor(true));
        Assert.Equal("12HourClock", KumikoEditFormDialog.ClockFor(false));
    }
}
