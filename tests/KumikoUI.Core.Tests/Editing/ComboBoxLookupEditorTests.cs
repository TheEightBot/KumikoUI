using System.Collections;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// The ComboBox column's lookup editors in a grid (#377): the column's multi-column drop-down, auto-complete and free-text
/// settings reach the editor; the cell's value survives opening an auto-complete editor; a picked result, typed free text
/// and a refused no-match commit as specified; and the editor's announcements reach the edit session.
/// </summary>
public class ComboBoxLookupEditorTests
{
    private sealed class Order
    {
        public int CustomerId { get; set; }
        public string Customer { get; set; } = "";
    }

    private sealed record Customer(int Id, string Code, string Name);

    private static readonly Customer[] Directory =
    {
        new(1, "ACME-001", "Acme Corp"),
        new(2, "GLOB-002", "Globex"),
        new(3, "INIT-003", "Initech"),
    };

    /// <summary>A grid with a lookup column (CustomerId, picked by name) and a free-text column (Customer).</summary>
    private sealed class Grid : IDisposable
    {
        private readonly SynchronizationContext? _previous = SynchronizationContext.Current;

        public KumikoSource Source { get; } = new();
        public KumikoStyle Style { get; } = new();
        public ScrollState Scroll { get; } = new() { ViewportWidth = 600, ViewportHeight = 400 };
        public KumikoSelectionModel Selection { get; }
        public EditSession Edit { get; } = new();
        public KumikoInputController Input { get; } = new();
        public List<string> Searches { get; } = new();

        public KumikoColumn Lookup { get; } = new()
        {
            Header = "Customer", PropertyName = "CustomerId", Width = 200, ColumnType = KumikoColumnType.ComboBox,
            EditorDisplayMemberPath = "Name", EditorValueMemberPath = "Id", EditorSearchDelay = TimeSpan.FromSeconds(5),
        };

        public KumikoColumn FreeText { get; } = new()
        {
            Header = "Name", PropertyName = "Customer", Width = 200, ColumnType = KumikoColumnType.ComboBox,
            EditorIsFilterable = true, EditorAllowsFreeText = true, EditorItemsString = "Acme Corp,Globex,Initech",
        };

        public Grid()
        {
            // No synchronization context (the test runner installs one): a search starts at once
            SynchronizationContext.SetSynchronizationContext(null);
            Lookup.EditorDropdownColumns.Add(new DrawnComboBoxColumn { Header = "Code", MemberPath = "Code", Width = 90 });
            Lookup.EditorDropdownColumns.Add(new DrawnComboBoxColumn { Header = "Name", MemberPath = "Name", Width = 0 });
            Lookup.EditorItemsProvider = (text, _) =>
            {
                Searches.Add(text);
                return Task.FromResult<IEnumerable>(Directory.Where(c => c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList());
            };

            Selection = new KumikoSelectionModel(Source);
            Source.SetColumns(new[] { Lookup, FreeText });
            Source.SetItems(new List<Order> { new() { CustomerId = 42, Customer = "Old Name" } });
            Input.EditSession = Edit;
            new KumikoRenderer().Render(new RecordingDrawingContext(), Source, Scroll, Selection, Style, editSession: Edit);
        }

        public Order Row => (Order)Source.GetItem(0)!;

        public DrawnComboBox Combo => Assert.IsType<DrawnComboBox>(Edit.ActiveEditor);

        public void BeginEdit(int column, char? typed = null)
        {
            Selection.SetCurrentCell(0, column);
            Assert.True(Edit.BeginEdit(0, column, Source.Columns[column], Source, new KumikoRect(column * 200f, 40, 200, 32), typed));
            Selection.IsEditing = true;
        }

        public void Key(KumikoKey key, char? character = null) =>
            Input.HandleKey(new KumikoKeyEventArgs { Key = key, Character = character }, Scroll, Selection, Style, Source);

        public void Type(string text)
        {
            foreach (char c in text) Key(KumikoKey.Character, c);
        }

        public void Dispose() => SynchronizationContext.SetSynchronizationContext(_previous);
    }

    [Fact]
    public void TheFactory_CopiesTheColumnsLookupSettingsToTheEditor()
    {
        Func<string, CancellationToken, Task<IEnumerable>> provider = (_, _) => Task.FromResult<IEnumerable>(Array.Empty<object>());
        var column = new KumikoColumn
        {
            ColumnType = KumikoColumnType.ComboBox, EditorItemsProvider = provider, EditorAllowsFreeText = true,
            EditorMinimumSearchLength = 3, EditorSearchDelay = TimeSpan.FromMilliseconds(400),
        };
        var code = new DrawnComboBoxColumn { Header = "Code" };
        column.EditorDropdownColumns.Add(code);

        var combo = Assert.IsType<DrawnComboBox>(CellEditorFactory.CreateEditor(column, null, new KumikoRect(0, 0, 100, 30)));

        Assert.Same(code, Assert.Single(combo.DropdownColumns));
        Assert.Same(provider, combo.ItemsProvider);
        Assert.True(combo.AllowsFreeText);
        Assert.Equal(3, combo.MinimumSearchLength);
        Assert.Equal(TimeSpan.FromMilliseconds(400), combo.SearchDelay);
    }

    [Fact]
    public void TheCellsValue_SurvivesOpeningTheAutoCompleteEditor_AndCommitsUnchanged()
    {
        using var g = new Grid();
        var ended = new List<CellEndEditEventArgs>();
        var changed = 0;
        g.Edit.CellEndEdit += (_, e) => ended.Add(e);
        g.Edit.CellValueChanged += (_, _) => changed++;

        g.BeginEdit(0);
        Assert.Equal("42", g.Combo.SelectedText); // the cell's value, though no item has it yet
        Assert.True(((IValueEditor)g.Combo).HasValue);

        g.Type("ini");
        Assert.Equal(new[] { "i", "in", "ini" }, g.Searches);
        g.Key(KumikoKey.Escape); // back to the value it opened with
        Assert.True(g.Edit.CommitEdit(g.Source));

        Assert.False(g.Edit.IsEditing);
        Assert.Equal(42, g.Row.CustomerId);
        Assert.Equal(0, changed);
        Assert.True(Assert.Single(ended).Committed);
    }

    [Fact]
    public void PickingASearchResult_WritesItsValue()
    {
        using var g = new Grid();
        g.BeginEdit(0, typed: 'g'); // the typed character starts the search
        Assert.Equal(new[] { "g" }, g.Searches);
        Assert.Equal(new[] { "GLOB-002", "Globex" }, Assert.Single(g.Combo.Items).ColumnTexts);

        g.Key(KumikoKey.Enter);

        Assert.False(g.Edit.IsEditing);
        Assert.Equal(2, g.Row.CustomerId);
    }

    [Fact]
    public void NoMatch_WithoutFreeText_EnterKeepsTheEditorOpenWithAnError()
    {
        using var g = new Grid();
        g.BeginEdit(0);
        g.Type("zzz");

        g.Key(KumikoKey.Enter);

        Assert.True(g.Edit.IsEditing);
        Assert.Equal(ValidationState.Error, g.Combo.Validation);
        Assert.Equal(42, g.Row.CustomerId);
    }

    [Fact]
    public void FreeText_TypedTextThatMatchesNoItem_IsWrittenToTheCell()
    {
        using var g = new Grid();
        g.BeginEdit(1);
        g.Type("Umbrella");

        g.Key(KumikoKey.Enter);

        Assert.False(g.Edit.IsEditing);
        Assert.Equal("Umbrella", g.Row.Customer);
    }

    [Fact]
    public void FreeText_TheCellsValueSurvivesWhenItIsNoItem_AndTabWritesTypedText()
    {
        using var g = new Grid();
        g.BeginEdit(1);
        Assert.Equal("Old Name", g.Combo.SelectedText);

        g.Type("Hooli");
        g.Key(KumikoKey.Tab);

        Assert.Equal("Hooli", g.Row.Customer);
    }

    [Fact]
    public void TheEditSession_GivesTheEditorTheGridsStringsAndComparer_AndPassesOnItsAnnouncements()
    {
        using var g = new Grid();
        g.Source.Strings = KumikoStrings.Default with { ComboBoxNoMatches = "Rien" };
        var heard = new List<string>();
        g.Edit.EditorAnnouncementRequested += heard.Add;

        g.BeginEdit(0);
        Assert.Same(g.Source.Strings, g.Combo.Strings);
        Assert.Same(g.Source.Comparer, g.Combo.Comparer);

        g.Type("acme");
        Assert.Equal("Code: ACME-001, Name: Acme Corp", heard.Last());
        g.Type("x");
        Assert.Equal("Rien", heard.Last());

        // Ended: the old editor's announcements no longer reach the session
        var combo = g.Combo;
        g.Key(KumikoKey.Escape);
        g.Key(KumikoKey.Escape);
        Assert.False(g.Edit.IsEditing);
        int count = heard.Count;
        combo.AddItem("Zed");
        combo.OpenDropdown();
        combo.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Down });
        Assert.Equal(count, heard.Count);
    }
}
