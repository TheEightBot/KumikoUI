using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using KumikoUI.Core.Data;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Maui;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// The page that eng/device-tests drives: one grid, set up as a test asks, between two native controls (so that keyboard
/// and reader focus have a place to come from and go to), and a log of what the grid reported. Compiled with the DevFlow
/// agent only (Debug builds), opened by its <c>dt-open</c> tool and by nothing in the app.
/// </summary>
public sealed class DeviceTestPage : ContentPage
{
    private readonly List<(int Number, string Event, string Detail)> _log = [];
    private readonly Button _touchCounter;
    private int _number;

    /// <summary>Creates the page.</summary>
    /// <param name="options">
    /// <c>setup</c> (grid, tree, virtual), <c>rows</c>, <c>columns</c> (names, in order), <c>grid</c> and
    /// <c>columnProps</c> (property values by name), <c>culture</c>.
    /// </param>
    public DeviceTestPage(JsonElement options)
    {
        Title = "Device tests";
        string setup = Text(options, "setup") ?? "grid";
        int rows = options.TryGetProperty("rows", out var count) ? count.GetInt32() : 200;
        Items = DeviceTestRow.Create(rows);

        Before = new Entry { Placeholder = "Before the grid", AutomationId = "dt-before", FontSize = 14, HeightRequest = 44 };
        _touchCounter = new Button { Text = "After the grid", AutomationId = "dt-after", FontSize = 14, HeightRequest = 44 };

        if (setup == "tree")
        {
            Tree = new KumikoTreeGrid { GridDescription = "Device test tree", ItemsSource = TreeGridData.Folders(), ChildrenPath = "Children" };
            Tree.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 220 });
            Tree.Columns.Add(new KumikoColumn { Header = "Size", PropertyName = "Size", Width = 90, ColumnType = KumikoColumnType.Numeric });
            Tree.NodeExpanded += (_, e) => Log("NodeExpanded", ((FolderItem)e.DataItem).Name);
            Tree.NodeCollapsed += (_, e) => Log("NodeCollapsed", ((FolderItem)e.DataItem).Name);
            Grid = (KumikoDataGrid)Tree.Content!;
        }
        else
        {
            Grid = new KumikoDataGrid { GridDescription = "Device test grid", UriLauncher = new Launcher(this) };
            var names = options.TryGetProperty("columns", out var list)
                ? list.EnumerateArray().Select(name => name.GetString()!).ToArray()
                : setup == "virtual" ? ["Id", "Customer", "Region", "Total"] : ["Id", "Name", "Department", "Salary", "Active", "HireDate"];
            foreach (string name in names) Grid.Columns.Add(CreateColumn(name));
            if (setup == "virtual") Grid.VirtualSource = Orders = new VirtualOrderService(rows) { Latency = TimeSpan.FromMilliseconds(300) };
        }
        Grid.AutomationId = "dt-grid";
        if (Text(options, "culture") is { } culture)
        {
            Grid.DataSource.Culture = CultureInfo.GetCultureInfo(culture);
            Grid.DataSource.UseCultureStrings = true;
        }
        if (options.TryGetProperty("columnProps", out var columnProps))
            foreach (var column in columnProps.EnumerateObject())
                foreach (var property in column.Value.EnumerateObject())
                    DeviceTestTools.SetProperty(Column(column.Name), property.Name, property.Value);
        if (options.TryGetProperty("grid", out var properties))
            foreach (var property in properties.EnumerateObject())
                DeviceTestTools.SetProperty(Target, property.Name, property.Value);
        Subscribe();
        if (setup == "grid") Grid.ItemsSource = Items;

        var layout = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
        };
        layout.Add(Before, 0, 0);
        layout.Add(Target, 0, 1);
        layout.Add(_touchCounter, 0, 2);
        Content = layout;
    }

    /// <summary>The page while it is open.</summary>
    public static DeviceTestPage? Current => Application.Current?.Windows.FirstOrDefault()?.Page as DeviceTestPage;

    /// <summary>The rows of the <c>grid</c> setup.</summary>
    public ObservableCollection<DeviceTestRow> Items { get; }

    /// <summary>The data service of the <c>virtual</c> setup.</summary>
    public VirtualOrderService? Orders { get; }

    /// <summary>The native text field above the grid.</summary>
    public Entry Before { get; }

    /// <summary>The grid under test; in the <c>tree</c> setup the one inside <see cref="Tree"/>.</summary>
    public KumikoDataGrid Grid { get; }

    /// <summary>The tree grid of the <c>tree</c> setup.</summary>
    public KumikoTreeGrid? Tree { get; }

    /// <summary>The control whose properties a test sets.</summary>
    public View Target => (View?)Tree ?? Grid;

    /// <summary>What the grid reported, oldest first.</summary>
    public IReadOnlyList<(int Number, string Event, string Detail)> Entries => _log;

    /// <summary>Adds a line to <see cref="Entries"/>.</summary>
    public void Log(string name, string detail) => _log.Add((++_number, name, detail));

    /// <summary>The column with this header or property name.</summary>
    public KumikoColumn Column(string name) =>
        Grid.Columns.FirstOrDefault(c => c.PropertyName == name || c.Header == name) ?? throw new ArgumentException($"no column '{name}'");

    private static string? Text(JsonElement options, string name) => options.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static KumikoColumn CreateColumn(string name) => name switch
    {
        "Id" => new() { Header = "Id", PropertyName = "Id", Width = 70, ColumnType = KumikoColumnType.Numeric, IsReadOnly = true },
        "Name" => new() { Header = "Name", PropertyName = "Name", Width = 130 },
        "Department" => new() { Header = "Department", PropertyName = "Department", Width = 130 },
        "Salary" => new() { Header = "Salary", PropertyName = "Salary", Width = 110, ColumnType = KumikoColumnType.Numeric, Format = "0" },
        "Score" => new() { Header = "Score", PropertyName = "Score", Width = 110, ColumnType = KumikoColumnType.Numeric, Format = "0" },
        "Active" => new() { Header = "Active", PropertyName = "Active", Width = 80, ColumnType = KumikoColumnType.Boolean },
        "HireDate" => new() { Header = "Hire date", PropertyName = "HireDate", Width = 120, ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd" },
        "Notes" => new() { Header = "Notes", PropertyName = "Notes", Width = 140 },
        "Link" => new() { Header = "Profile", PropertyName = "Name", Key = "Link", Width = 130, ColumnType = KumikoColumnType.Hyperlink, HyperlinkUriPath = "Link" },
        "Trend" => new() { Header = "Trend", PropertyName = "Trend", Width = 120, ColumnType = KumikoColumnType.Sparkline },
        "Details" => (KumikoColumn)new KumikoRowDetailsColumn(), // the cast makes every new() above a plain column
        "Customer" => new() { Header = "Customer", PropertyName = "Customer", Width = 130 },
        "Region" => new() { Header = "Region", PropertyName = "Region", Width = 100 },
        "Total" => new() { Header = "Total", PropertyName = "Total", Width = 110, ColumnType = KumikoColumnType.Numeric, Format = "0.00" },
        _ => throw new ArgumentException($"no column '{name}'"),
    };

    private void Subscribe()
    {
        _touchCounter.Clicked += (_, _) => Log("AfterButton", "clicked");
        Grid.SelectionChanged += (_, _) => Log("SelectionChanged", $"{Grid.Selection.SelectedRows.Count} rows");
        Grid.SortChanged += (_, e) => Log("SortChanged", $"{e.Column.Header} {e.Column.SortDirection}");
        Grid.FilterChanged += (_, e) => Log("FilterChanged", "");
        Grid.CellTapped += (_, e) => Log("CellTapped", $"{e.RowIndex},{e.Column.Header} x{e.ClickCount}");
        Grid.HeaderTapped += (_, e) => Log("HeaderTapped", e.Column.Header);
        Grid.RowDoubleTapped += (_, e) => Log("RowDoubleTapped", $"{e.RowIndex}");
        Grid.CellBeginEdit += (_, e) => Log("CellBeginEdit", $"{e.RowIndex},{e.Column.Header}");
        Grid.CellEndEdit += (_, e) => Log("CellEndEdit", $"{e.RowIndex},{e.Column.Header} {(e.Committed ? "committed" : "canceled")}");
        Grid.CellValueChanged += (_, e) => Log("CellValueChanged", $"{e.Column.Header}: {Invariant(e.OldValue)} -> {Invariant(e.NewValue)}");
        Grid.CellsPasted += (_, _) => Log("CellsPasted", "");
        Grid.CellsCleared += (_, _) => Log("CellsCleared", "");
        Grid.ColumnReordered += (_, e) => Log("ColumnReordered", $"{e.Column.Header} {e.OldIndex} -> {e.NewIndex}");
        Grid.ColumnResized += (_, e) => Log("ColumnResized", "");
        Grid.ColumnFreezeChanged += (_, e) => Log("ColumnFreezeChanged", $"{e.Column.Header} {e.NewMode}");
        Grid.RowResized += (_, e) => Log("RowResized", $"{e.RowIndex} {Invariant(e.OldHeight)} -> {Invariant(e.NewHeight)}");
        Grid.RowEditEnded += (_, e) => Log("RowEditEnded", $"{(e.Committed ? "committed" : "canceled")} {e.Changes.Count}");
        Grid.NewItemCommitted += (_, _) => Log("NewItemCommitted", "");
        Grid.AddingNewItem += (_, e) => e.NewItem ??= DeviceTestRow.Create1(Items.Count + 1);
        Grid.PageChanged += (_, e) => Log("PageChanged", $"{e.PageIndex + 1} of {e.PageCount}");
        Grid.RowDetailsExpandedChanged += (_, e) => Log("RowDetailsExpandedChanged", $"{((DeviceTestRow)e.DataItem).Id} {e.IsExpanded}");
        Grid.HyperlinkTapped += (_, e) => Log("HyperlinkTapped", $"{e.Uri}");
        Grid.CellPointerEntered += (_, e) => Log("CellPointerEntered", $"{e.Region} {e.RowIndex},{e.Column?.Header}");
        Grid.CellPointerExited += (_, e) => Log("CellPointerExited", $"{e.Region} {e.RowIndex},{e.Column?.Header}");
        Grid.TooltipOpening += (_, e) => Log("TooltipOpening", e.Text ?? "");
        Grid.ZoomChanged += (_, _) => Log("ZoomChanged", Invariant(Grid.ZoomFactor));
        Grid.ContextMenuRequested += (_, e) => Log("ContextMenuRequested", $"{e.Region} {e.RowIndex},{e.Column?.Header} {e.Trigger}");
        Grid.GroupDropping += (_, _) => Log("GroupDropping", "");
        Grid.GroupExpandedChanged += (_, _) => Log("GroupExpandedChanged", "");
        Grid.RowReordered += (_, _) => Log("RowReordered", "");
        Grid.EditSession.UndoStack.Applied += (_, e) => Log(e.IsRedo ? "Redone" : "Undone", $"{e.Changes.Count}");
    }

    private static string Invariant(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

    /// <summary>Records the address instead of opening it, so that a link never leaves the app.</summary>
    private sealed class Launcher(DeviceTestPage page) : IKumikoUriLauncher
    {
        public Task<bool> LaunchAsync(Uri uri)
        {
            page.Log("LaunchRequested", uri.ToString());
            return Task.FromResult(true);
        }
    }
}
