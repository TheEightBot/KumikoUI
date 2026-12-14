using System.Collections.ObjectModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's form edit mode (#364): <c>EditMode</c> reaches the edit session, the edit triggers and
/// <c>ShowEditForm</c>/<c>ShowNewItemForm</c> present the built-in page, its native editors write through the Core form
/// model, <c>EditFormTemplate</c> replaces the generated fields, and <c>EditFormOpening</c> can cancel or take over.
/// </summary>
public class KumikoDataGridEditFormTests
{
    public sealed class Person
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public bool Active { get; set; }
    }

    private sealed class Harness
    {
        public ObservableCollection<Person> People { get; } = new()
        {
            new Person { Name = "Alice", Age = 30, Active = true },
            new Person { Name = "Bob", Age = 25 },
        };

        public KumikoDataGrid Grid { get; }
        public List<Page> Presented { get; } = new();
        public List<Page> Dismissed { get; } = new();

        public Harness()
        {
            Grid = new KumikoDataGrid { ItemsSource = People, AnnounceChanges = false };
            Grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
            Grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80, ColumnType = KumikoColumnType.Numeric });
            Grid.Columns.Add(new KumikoColumn { Header = "Active", PropertyName = "Active", Width = 80, ColumnType = KumikoColumnType.Boolean });
            Grid.PresentEditFormPage = page => { Presented.Add(page); return Task.CompletedTask; };
            Grid.DismissEditFormPage = page => { Dismissed.Add(page); return Task.CompletedTask; };
        }

        public KumikoEditFormPage Page => Assert.IsType<KumikoEditFormPage>(Assert.Single(Presented));

        public List<T> Find<T>() where T : class => KumikoEditFormPage.Descendants<T>(Page.Content).ToList();
    }

    [Fact]
    public void EditMode_DefaultsToInCell_AndReachesTheEditSession()
    {
        var h = new Harness();
        Assert.Equal(KumikoEditMode.InCell, h.Grid.EditMode);

        h.Grid.EditMode = KumikoEditMode.Form;

        Assert.Equal(KumikoEditMode.Form, h.Grid.EditSession.EditMode);
    }

    private sealed class Rows : IKumikoVirtualSource
    {
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) => Task.FromResult(1);

        public Task<IReadOnlyList<object>> GetRangeAsync(int startIndex, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<object>>([new Person { Name = "Alice" }]);
    }

    [Fact]
    public void ARowThatGoes_WhileItsFormIsRefused_IsShownAndAnnouncedByThePage()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var h = new Harness();
        h.Grid.VirtualSource = new Rows();
        h.Grid.DataSource.VirtualRowsOrNull!.ObserveFrame(0, 0, 0);
        h.Grid.EditSession.CellValidator = (_, _, _) => CellValidationResult.Error("No.");
        Assert.True(h.Grid.ShowEditForm(h.Grid.DataSource.GetItem(0)));
        var announced = new List<string>();
        h.Page.SaveRefused += (_, message) => announced.Add(message);
        h.Find<Entry>()[0].Text = "Bob";

        h.Grid.DataSource.ToggleSort(h.Grid.DataSource.Columns[0]);

        Assert.True(h.Page.Form.IsOpen);
        Assert.Empty(h.Dismissed);
        Assert.Equal(KumikoStrings.Default.EditFormRowGone, Assert.Single(announced));
        Assert.Contains(h.Find<Label>(), label => label.IsVisible && label.Text == KumikoStrings.Default.EditFormRowGone);
    }

    [Fact]
    public void ShowEditForm_PresentsAPageWithANativeEditorPerField_AndSaveWritesTheRecord()
    {
        var h = new Harness();
        var changed = new List<CellValueChangedEventArgs>();
        h.Grid.CellValueChanged += (_, e) => changed.Add(e);
        KumikoEditFormClosedEventArgs? closed = null;
        h.Grid.EditFormClosed += (_, e) => closed = e;

        Assert.True(h.Grid.ShowEditForm(h.People[0]));

        var page = h.Page;
        Assert.Equal(KumikoStrings.Default.EditFormTitle, page.Title);
        Assert.Same(h.Grid.ActiveEditForm, page.Form);
        var entries = h.Find<Entry>();
        Assert.Equal(new[] { "Alice", "30" }, entries.Select(e => e.Text));
        Assert.Equal(Keyboard.Numeric, entries[1].Keyboard);
        Assert.Equal("Name", SemanticProperties.GetDescription(entries[0]));
        Assert.True(Assert.Single(h.Find<CheckBox>()).IsChecked);
        Assert.Same(entries[0], page.FirstEditor);

        entries[0].Text = "Alicia";
        entries[1].Text = "31";
        page.Save.SendClicked();

        Assert.Equal(("Alicia", 31), (h.People[0].Name, h.People[0].Age));
        Assert.Equal(2, changed.Count);
        Assert.True(closed!.Committed);
        Assert.Same(page, Assert.Single(h.Dismissed));
        Assert.Null(h.Grid.ActiveEditForm);
    }

    [Fact]
    public void ARefusedSave_KeepsThePageOpen_WithTheFieldsMessage()
    {
        var h = new Harness();
        h.Grid.ShowEditForm(h.People[0]);
        var age = h.Find<Entry>()[1];

        age.Text = "old";
        h.Page.Save.SendClicked();

        Assert.Empty(h.Dismissed);
        Assert.Equal(30, h.People[0].Age);
        Assert.Contains(h.Find<Label>(), l => l.IsVisible && l.Text == KumikoStrings.Default.EnterNumber);
    }

    [Fact]
    public void Cancel_WritesNothing_AndClosesThePage()
    {
        var h = new Harness();
        h.Grid.ShowEditForm(h.People[1]);
        h.Find<Entry>()[0].Text = "Changed";

        h.Page.Cancel.SendClicked();

        Assert.Equal("Bob", h.People[1].Name);
        Assert.Single(h.Dismissed);
        Assert.Null(h.Grid.ActiveEditForm);
    }

    [Fact]
    public void ShowNewItemForm_AddsTheRecordOnSave()
    {
        var h = new Harness();
        var person = new Person();

        Assert.True(h.Grid.ShowNewItemForm(person));
        Assert.Equal(KumikoStrings.Default.EditFormNewTitle, h.Page.Title);
        h.Find<Entry>()[0].Text = "Dana";
        h.Page.Save.SendClicked();

        Assert.Equal(3, h.People.Count);
        Assert.Same(person, h.People[2]);
        Assert.Equal("Dana", person.Name);
    }

    [Fact]
    public void FormMode_TheF2Key_OpensTheFormForTheCurrentRow()
    {
        var h = new Harness();
        h.Grid.EditMode = KumikoEditMode.Form;
        h.Grid.Selection.CurrentCell = new CellPosition(1, 0);

        h.Grid.InputController.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.F2 },
            new ScrollState { ViewportWidth = 600, ViewportHeight = 400 }, h.Grid.Selection, h.Grid.GridStyle, h.Grid.DataSource);

        Assert.Same(h.People[1], h.Page.Form.DataItem);
        Assert.False(h.Grid.EditSession.IsEditing);
    }

    [Fact]
    public void OnlyOneFormOpensAtATime_AndAReadOnlyGridOpensNone()
    {
        var h = new Harness();
        Assert.True(h.Grid.ShowEditForm(h.People[0]));
        Assert.False(h.Grid.ShowEditForm(h.People[1]));

        h.Page.Cancel.SendClicked();
        h.Grid.IsReadOnly = true;
        Assert.False(h.Grid.ShowEditForm(h.People[1]));
    }

    [Fact]
    public void EditFormOpening_CanCancel_OrShowItsOwnUI()
    {
        var h = new Harness();
        h.Grid.EditFormOpening += (_, e) => e.Cancel = true;
        Assert.False(h.Grid.ShowEditForm(h.People[0]));
        Assert.Empty(h.Presented);

        var own = new Harness();
        KumikoEditForm? mine = null;
        own.Grid.EditFormOpening += (_, e) => { e.Handled = true; mine = e.Form; };
        Assert.True(own.Grid.ShowEditForm(own.People[0]));
        Assert.Empty(own.Presented);
        Assert.Same(mine, own.Grid.ActiveEditForm);

        mine!["Name"]!.Text = "Mine";
        Assert.True(mine.TryCommit());
        Assert.Equal("Mine", own.People[0].Name);
        Assert.Null(own.Grid.ActiveEditForm);
    }

    [Fact]
    public void EditFormTemplate_ReplacesTheGeneratedFields_WithTheFormAsBindingContext()
    {
        var h = new Harness();
        h.Grid.EditFormTemplate = new DataTemplate(() => new Label { Text = "Custom" });

        h.Grid.ShowEditForm(h.People[0]);

        var custom = Assert.Single(h.Find<Label>(), l => l.Text == "Custom");
        Assert.Same(h.Page.Form, custom.BindingContext);
        Assert.Empty(h.Find<Entry>());
    }
}
