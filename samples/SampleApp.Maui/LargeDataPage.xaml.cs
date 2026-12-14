using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;
using KumikoUI.Maui;
using SampleApp.Shared;

namespace SampleApp.Maui;

public partial class LargeDataPage : ContentPage
{
    private static readonly string[] Categories = { "Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Zeta", "Eta", "Theta" };
    private static readonly string[] Regions = { "North", "South", "East", "West", "Central", "Northeast", "Southwest", "Pacific" };
    private static readonly string[] FirstNames = { "Alice", "Bob", "Charlie", "Diana", "Eve", "Frank", "Grace", "Hank", "Iris", "Jack", "Kate", "Leo" };
    private static readonly string[] LastNames = { "Smith", "Johnson", "Williams", "Brown", "Jones", "Garcia", "Miller", "Davis", "Wilson", "Moore", "Taylor", "Anderson" };

    private readonly LargeDataPageViewModel _viewModel = new();
    private readonly Random _random = new(99);
    private readonly BackgroundFeed<LargeDataItem> _feed = new();

    public LargeDataPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;

        // RenderMode: Auto picks the GPU surface where it is the default; ActiveRenderMode is the surface in use.
        renderModePicker.ItemsSource = Enum.GetValues<KumikoRenderMode>();
        renderModePicker.SelectedItem = kumiko.RenderMode;
        ShowSurface();

        // Scroll bars: Auto fades them in while scrolling and on mouse hover; Always keeps them drawn
        scrollBarPicker.ItemsSource = Enum.GetValues<KumikoScrollBarVisibility>();
        scrollBarPicker.SelectedItem = kumiko.VerticalScrollBarVisibility;

        // Busy indicator: sorting or filtering 100K rows runs in the background and the grid shows its bar meanwhile
        busyKindPicker.ItemsSource = Enum.GetValues<KumikoBusyIndicatorKind>();
        busyKindPicker.SelectedItem = kumiko.GridStyle.BusyIndicatorKind;
    }

    private void OnBusyKindChanged(object? sender, EventArgs e)
    {
        if (busyKindPicker.SelectedItem is not KumikoBusyIndicatorKind kind) return;
        var style = kumiko.GridStyle;
        style.BusyIndicatorKind = kind;
        kumiko.GridStyle = style; // assigning the same style repaints
    }

    private void OnScrollBarsChanged(object? sender, EventArgs e)
    {
        if (scrollBarPicker.SelectedItem is not KumikoScrollBarVisibility visibility) return;
        kumiko.VerticalScrollBarVisibility = visibility;
        kumiko.HorizontalScrollBarVisibility = visibility;
    }

    private void OnRenderModeChanged(object? sender, EventArgs e)
    {
        if (renderModePicker.SelectedItem is KumikoRenderMode mode)
            kumiko.RenderMode = mode;
        ShowSurface();
    }

    private void ShowSurface() => surfaceLabel.Text = $"Surface: {kumiko.ActiveRenderMode}";

    // ── Grid-wide search (#317) ──

    private void OnFindNextClicked(object? sender, EventArgs e) => kumiko.FindNext();

    private void OnFindPreviousClicked(object? sender, EventArgs e) => kumiko.FindPrevious();

    private void OnShowSearchPanelClicked(object? sender, EventArgs e) => kumiko.ShowSearchPanel();

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) => kumiko.SearchText = e.NewTextValue ?? string.Empty;

    private void OnSearchFilterChanged(object? sender, CheckedChangedEventArgs e) => kumiko.SearchFiltersRows = e.Value;

    private void OnFilterRowChanged(object? sender, CheckedChangedEventArgs e) => kumiko.ShowFilterRow = e.Value;

    // The count of a large grid arrives after a moment (it is counted in the background): SearchChanged says when.
    // The text follows the grid too, which changes it when the user types in the drawn search panel.
    private void OnSearchChanged(object? sender, EventArgs e)
    {
        string searchText = kumiko.SearchText;
        if (searchEntry.Text != searchText) searchEntry.Text = searchText;
        int count = kumiko.SearchMatchCount;
        searchLabel.Text = kumiko.SearchText.Length == 0 ? string.Empty
            : count < 0 ? "Counting..."
            : $"{count:N0} matches";
    }

    private async void LoadData(int count)
    {
        await StopFeedAsync(); // the feed changes the collection being replaced
        statusLabel.Text = $"Generating {count:N0} rows...";

        // Disable buttons during load to prevent double-taps
        SetButtonsEnabled(false);

        var totalSw = Stopwatch.StartNew();

        // Phase 1: Generate data objects (CPU-bound, off UI thread)
        var genSw = Stopwatch.StartNew();
        var items = await Task.Run(() => GenerateItems(count));
        genSw.Stop();
        var genMs = genSw.ElapsedMilliseconds;

        statusLabel.Text = $"Generated {count:N0} in {genMs:N0}ms — assigning to grid...";

        // Phase 2: Wrap in ObservableCollection and assign to ViewModel.
        // This triggers a SINGLE ItemsSource property change → single SetItems → single RebuildView.
        // IMPORTANT: Do NOT add items one-by-one to an existing ObservableCollection —
        //   each Add fires CollectionChanged, which triggers a full RebuildView (O(n)) when
        //   summaries/sort/filter/grouping are active. That makes it O(n²) total.
        var assignSw = Stopwatch.StartNew();
        _viewModel.Items = new ObservableCollection<LargeDataItem>(items);
        assignSw.Stop();
        var assignMs = assignSw.ElapsedMilliseconds;

        totalSw.Stop();

        statusLabel.Text = $"{count:N0} rows | Generate: {genMs:N0}ms | Assign+Rebuild: {assignMs:N0}ms | Total: {totalSw.ElapsedMilliseconds:N0}ms";
        Debug.WriteLine($"[LargeDataPage] LoadData({count:N0}): generate={genMs}ms, assign={assignMs}ms, total={totalSw.ElapsedMilliseconds}ms");

        SetButtonsEnabled(true);
    }

    private List<LargeDataItem> GenerateItems(int count)
    {
        var rng = new Random(99); // deterministic seed for reproducibility
        var items = new List<LargeDataItem>(count);

        for (int i = 1; i <= count; i++)
        {
            items.Add(new LargeDataItem
            {
                RowNumber = i,
                FullName = $"{FirstNames[rng.Next(FirstNames.Length)]} {LastNames[rng.Next(LastNames.Length)]}",
                Category = Categories[rng.Next(Categories.Length)],
                Value = Math.Round(rng.NextDouble() * 1000, 2),
                Amount = rng.Next(100, 500000),
                CreatedDate = DateTime.Today.AddDays(-rng.Next(1, 3650)),
                IsEnabled = rng.NextDouble() > 0.2,
                Region = Regions[rng.Next(Regions.Length)],
                Score = Math.Round(rng.NextDouble() * 100, 1),
                Notes = $"Record {i}"
            });
        }

        return items;
    }

    private void SetButtonsEnabled(bool enabled)
    {
        btn10K.IsEnabled = enabled;
        btn50K.IsEnabled = enabled;
        btn100K.IsEnabled = enabled;
        btnClear.IsEnabled = enabled;
        btnUpdateRandom.IsEnabled = enabled;
        btnAutoFitAll.IsEnabled = enabled;
    }

    private void OnLoad10KClicked(object? sender, EventArgs e) => LoadData(10_000);
    private void OnLoad50KClicked(object? sender, EventArgs e) => LoadData(50_000);
    private void OnLoad100KClicked(object? sender, EventArgs e) => LoadData(100_000);

    private async void OnClearClicked(object? sender, EventArgs e)
    {
        await StopFeedAsync();
        var sw = Stopwatch.StartNew();
        _viewModel.Items = new ObservableCollection<LargeDataItem>();
        sw.Stop();
        statusLabel.Text = $"Cleared in {sw.ElapsedMilliseconds:N0}ms";
        Debug.WriteLine($"[LargeDataPage] Clear: {sw.ElapsedMilliseconds}ms");
    }

    private async void OnAutoFitAllClicked(object? sender, EventArgs e)
    {
        // Measures every row of the view in chunks, so the grid keeps scrolling; the widths apply at the end
        btnAutoFitAll.IsEnabled = false;
        var sw = Stopwatch.StartNew();
        try
        {
            bool fitted = await kumiko.AutoFitColumnsAsync(KumikoAutoFitScope.AllRows);
            statusLabel.Text = fitted
                ? $"Fitted every column to all rows in {sw.ElapsedMilliseconds:N0}ms"
                : "Not fitted: the grid has no size yet or its view kept changing";
        }
        finally
        {
            btnAutoFitAll.IsEnabled = true;
        }
    }

    private void OnUpdateRandomClicked(object? sender, EventArgs e)
    {
        if (_viewModel.Items.Count == 0) return;

        // Update 100 random rows to demonstrate INPC with large data
        var sw = Stopwatch.StartNew();
        int updateCount = Math.Min(100, _viewModel.Items.Count);
        for (int i = 0; i < updateCount; i++)
        {
            var index = _random.Next(_viewModel.Items.Count);
            _viewModel.Items[index].Value = Math.Round(_random.NextDouble() * 1000, 2);
            _viewModel.Items[index].Score = Math.Round(_random.NextDouble() * 100, 1);
            _viewModel.Items[index].Amount = _random.Next(100, 500000);
        }
        sw.Stop();
        statusLabel.Text = $"Updated {updateCount} rows in {sw.ElapsedMilliseconds:N0}ms";
        Debug.WriteLine($"[LargeDataPage] UpdateRandom({updateCount}): {sw.ElapsedMilliseconds}ms");
    }

    // ── Background feed (#410) ──

    private async void OnFeedChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (e.Value) StartFeed();
        else await StopFeedAsync();
    }

    private void StartFeed()
    {
        var items = _viewModel.Items;
        if (items.Count == 0)
        {
            feedCheck.IsChecked = false;
            statusLabel.Text = "Load data first, then start the feed";
            return;
        }

        // Accept changes made on the feed's thread: the grid applies them on the UI thread at most every 100 ms, as one
        // rebuild, from a copy of the items it takes while holding the feed's lock.
        kumiko.CollectionSyncRoot = _feed.SyncRoot;
        kumiko.CrossThreadUpdateInterval = TimeSpan.FromMilliseconds(100);
        kumiko.CrossThreadChanges = KumikoCrossThreadChanges.Marshal;

        int nextRow = items.Count + 1;
        _feed.Start(items, TimeSpan.FromMilliseconds(20), (list, random) =>
        {
            // Edit a few rows. Only double values are written here: a decimal (Amount) written on this thread could be
            // read half written by the UI thread.
            for (int i = 0; i < 10; i++)
            {
                var item = list[random.Next(list.Count)];
                item.Value = Math.Round(random.NextDouble() * 1000, 2);
                item.Score = Math.Round(random.NextDouble() * 100, 1);
            }

            // Add a row and drop the oldest, so the row count stays the same.
            list.Add(new LargeDataItem
            {
                RowNumber = nextRow++,
                FullName = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                Category = Categories[random.Next(Categories.Length)],
                Value = Math.Round(random.NextDouble() * 1000, 2),
                Amount = random.Next(100, 500000), // set before the item is added, so it is never read half written
                CreatedDate = DateTime.Today,
                IsEnabled = true,
                Region = Regions[random.Next(Regions.Length)],
                Score = Math.Round(random.NextDouble() * 100, 1),
                Notes = "From the feed",
            });
            list.RemoveAt(0);
        });
        statusLabel.Text = "Feed: 10 edits, 1 add and 1 removal every 20 ms on a worker; applied every 100 ms";
    }

    private async Task StopFeedAsync()
    {
        feedCheck.IsChecked = false;
        await _feed.StopAsync(); // its last change is made before this returns
        // Back to the UI-thread-only contract. An update that is still pending applies all the same.
        kumiko.CrossThreadChanges = KumikoCrossThreadChanges.Reject;
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        await StopFeedAsync();
    }
}

/// <summary>ViewModel for the Large Data page.</summary>
public class LargeDataPageViewModel : INotifyPropertyChanged
{
    private ObservableCollection<LargeDataItem> _items = new();

    /// <summary>The collection bound to the grid's ItemsSource.</summary>
    public ObservableCollection<LargeDataItem> Items
    {
        get => _items;
        set
        {
            _items = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

/// <summary>Data item for large dataset stress testing.</summary>
[KumikoUI.Core.Data.KumikoGridItem]
public class LargeDataItem : INotifyPropertyChanged
{
    private int _rowNumber;
    private string _fullName = string.Empty;
    private string _category = string.Empty;
    private double _value;
    private decimal _amount;
    private DateTime _createdDate;
    private bool _isEnabled;
    private string _region = string.Empty;
    private double _score;
    private string _notes = string.Empty;

    public int RowNumber { get => _rowNumber; set { _rowNumber = value; OnPropertyChanged(); } }
    public string FullName { get => _fullName; set { _fullName = value; OnPropertyChanged(); } }
    public string Category { get => _category; set { _category = value; OnPropertyChanged(); } }
    public double Value { get => _value; set { _value = value; OnPropertyChanged(); } }
    public decimal Amount { get => _amount; set { _amount = value; OnPropertyChanged(); } }
    public DateTime CreatedDate { get => _createdDate; set { _createdDate = value; OnPropertyChanged(); } }
    public bool IsEnabled { get => _isEnabled; set { _isEnabled = value; OnPropertyChanged(); } }
    public string Region { get => _region; set { _region = value; OnPropertyChanged(); } }
    public double Score { get => _score; set { _score = value; OnPropertyChanged(); } }
    public string Notes { get => _notes; set { _notes = value; OnPropertyChanged(); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
