using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;
using System.Windows.Input;

namespace SampleApp.Maui;

public partial class MvvmActionsPage : ContentPage
{
    private readonly MvvmActionsViewModel _viewModel;

    public MvvmActionsPage()
    {
        InitializeComponent();

        _viewModel = new MvvmActionsViewModel();
        _viewModel.DeleteRequested += OnDeleteRequested;
        _viewModel.ViewDetailsRequested += OnViewDetailsRequested;

        BindingContext = _viewModel;
        _viewModel.LoadData();
    }

    // The view state outlives the page, so the view model listens to it only while the page is shown.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.StartWatchingView();
    }

    protected override void OnDisappearing()
    {
        _viewModel.StopWatchingView();
        base.OnDisappearing();
    }

    private async void OnDeleteRequested(object? sender, Employee employee)
    {
        bool confirmed = await DisplayAlertAsync(
            "Delete Employee",
            $"Are you sure you want to delete {employee.Name}?",
            "Delete",
            "Cancel");

        if (confirmed)
            _viewModel.Employees.Remove(employee);
    }

    // A double tap on the Details button raises the command twice; only the first may push the page.
    private bool _navigating;

    private async void OnViewDetailsRequested(object? sender, Employee employee)
    {
        if (_navigating) return;
        _navigating = true;
        try
        {
            await Navigation.PushModalAsync(new EmployeeDetailsPage(employee));
        }
        finally
        {
            _navigating = false;
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// ViewModel
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// ViewModel for the MVVM actions demo. Exposes employee data and two commands
/// that raise events — the View (page code-behind) handles UI concerns such as
/// showing confirmation dialogs and pushing modal pages.
/// </summary>
public class MvvmActionsViewModel : INotifyPropertyChanged
{
    private Employee? _selectedEmployee;
    private string _lastChange = "No selection change yet";

    /// <summary>Creates the commands once; the grid reads them on every binding refresh.</summary>
    public MvvmActionsViewModel()
    {
        SelectionChangedCommand = new Command<KumikoSelectionChangedEventArgs>(e =>
        {
            LastChange = $"Last change: +{e.AddedItems.Count} / -{e.RemovedItems.Count}";
            OnPropertyChanged(nameof(SelectionSummary));
        });
        SelectFirstCommand = new Command(() => SelectedEmployee = Employees.FirstOrDefault());
        ClearSelectionCommand = new Command(() => SelectedEmployee = null);
        DeleteCommand = new Command<Employee>(e => DeleteRequested?.Invoke(this, e));
        ViewDetailsCommand = new Command<Employee>(e => ViewDetailsRequested?.Invoke(this, e));
        SortBySalaryCommand = new Command(() =>
        {
            // One batch: the grid rebuilds once
            using (EmployeesView.DeferChanges())
            {
                EmployeesView.Sorts.Clear();
                EmployeesView.Sorts.Add(new KumikoSortState("Salary", KumikoSortDirection.Descending));
                EmployeesView.Sorts.Add(new KumikoSortState("Name", KumikoSortDirection.Ascending));
            }
        });
        ResetViewCommand = new Command(() =>
        {
            using (EmployeesView.DeferChanges())
            {
                EmployeesView.Clear();
                EmployeesView.Sorts.Add(new KumikoSortState("Name", KumikoSortDirection.Ascending));
            }
        });
    }

    // Kept for the life of the app, as an app-level view model or a navigation service would keep it, so the
    // sort and filters survive leaving and re-opening the page (each visit builds a new page and view model).
    private static readonly KumikoViewState SharedEmployeesView = CreateDefaultView();

    private static KumikoViewState CreateDefaultView()
    {
        var view = new KumikoViewState();
        view.Sorts.Add(new KumikoSortState("Name", KumikoSortDirection.Ascending));
        return view;
    }

    /// <summary>
    /// Bound to the grid's <c>ViewState</c>: the sort, filters and grouping. The grid applies it and writes the user's
    /// changes back into it.
    /// </summary>
    public KumikoViewState EmployeesView => SharedEmployeesView;

    /// <summary>The current sort and filters, as the view model sees them.</summary>
    public string ViewSummary
    {
        get
        {
            string sort = EmployeesView.Sorts.Count == 0
                ? "none"
                : string.Join(", ", EmployeesView.Sorts.Select(s =>
                    s.ColumnKey + (s.Direction == KumikoSortDirection.Descending ? " ↓" : " ↑")));
            string filters = EmployeesView.Filters.Count == 0
                ? "none"
                : string.Join(", ", EmployeesView.Filters.Select(f => f.ColumnKey));
            return $"View model's view: sort {sort}; filters {filters}";
        }
    }

    /// <summary>Sorts by salary from the view model; the grid follows.</summary>
    public ICommand SortBySalaryCommand { get; }

    /// <summary>Puts the default view back.</summary>
    public ICommand ResetViewCommand { get; }

    /// <summary>Follow <see cref="EmployeesView"/> to keep <see cref="ViewSummary"/> current.</summary>
    public void StartWatchingView()
    {
        EmployeesView.Changed -= OnViewChanged;
        EmployeesView.Changed += OnViewChanged;
        OnPropertyChanged(nameof(ViewSummary));
    }

    /// <summary>Stop following <see cref="EmployeesView"/>, so the shared state does not keep this view model alive.</summary>
    public void StopWatchingView() => EmployeesView.Changed -= OnViewChanged;

    private void OnViewChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(ViewSummary));

    /// <summary>The collection bound to the KumikoDataGrid.</summary>
    public ObservableCollection<Employee> Employees { get; } = new();

    /// <summary>Two-way bound to the grid's <c>SelectedItem</c>.</summary>
    public Employee? SelectedEmployee
    {
        get => _selectedEmployee;
        set
        {
            if (ReferenceEquals(_selectedEmployee, value)) return;
            _selectedEmployee = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectionSummary));
        }
    }

    /// <summary>The grid's <c>SelectedItems</c>: the grid selects what is in it and keeps it up to date.</summary>
    public ObservableCollection<Employee> SelectedEmployees { get; } = new();

    /// <summary>Selected name and count, shown above the grid.</summary>
    public string SelectionSummary =>
        $"Selected: {SelectedEmployee?.Name ?? "none"}  ({SelectedEmployees.Count} selected)";

    /// <summary>What the last <c>SelectionChanged</c> reported.</summary>
    public string LastChange
    {
        get => _lastChange;
        private set { _lastChange = value; OnPropertyChanged(); }
    }

    /// <summary>Bound to the grid's <c>SelectionChangedCommand</c>; receives the added and removed items.</summary>
    public ICommand SelectionChangedCommand { get; }

    /// <summary>Selects the first employee from code; the grid follows, even after a sort or filter.</summary>
    public ICommand SelectFirstCommand { get; }

    /// <summary>Clears the selection from code.</summary>
    public ICommand ClearSelectionCommand { get; }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Raised to request confirmation and removal of an employee.</summary>
    public event EventHandler<Employee>? DeleteRequested;

    /// <summary>Raised to request navigation to the employee details overlay.</summary>
    public event EventHandler<Employee>? ViewDetailsRequested;

    /// <summary>Fires <see cref="DeleteRequested"/> with the target employee.</summary>
    public ICommand DeleteCommand { get; }

    /// <summary>Fires <see cref="ViewDetailsRequested"/> with the target employee.</summary>
    public ICommand ViewDetailsCommand { get; }

    /// <summary>Populates <see cref="Employees"/> with deterministic sample data.</summary>
    public void LoadData()
    {
        var departments = new[] { "Engineering", "Marketing", "Finance", "HR", "Design", "Product", "Sales" };
        var levels = new[] { "Junior", "Mid", "Senior", "Lead", "Principal" };
        var firstNames = new[]
        {
            "Alice", "Bob", "Carol", "David", "Eva", "Frank", "Grace", "Henry",
            "Iris", "Jack", "Karen", "Leo", "Mia", "Ned", "Olivia", "Paul",
            "Quinn", "Rosa", "Sam", "Tina", "Uma", "Victor", "Wendy", "Xander",
            "Yasmin", "Zack", "Amy", "Brian"
        };
        var lastNames = new[]
        {
            "Anderson", "Brown", "Chen", "Davis", "Evans", "Foster", "Green",
            "Harris", "Ito", "Jones", "Kim", "Lee", "Martinez", "Nguyen",
            "O'Brien", "Patel", "Quinn", "Rivera", "Smith", "Taylor"
        };

        var rng = new Random(42);

        for (int i = 1; i <= 28; i++)
        {
            string firstName = firstNames[(i - 1) % firstNames.Length];
            string lastName = lastNames[(i - 1) % lastNames.Length];
            string level = levels[rng.Next(levels.Length)];
            string dept = departments[rng.Next(departments.Length)];

            decimal baseSalary = level switch
            {
                "Junior" => 60_000,
                "Mid" => 90_000,
                "Senior" => 130_000,
                "Lead" => 165_000,
                _ => 200_000
            };

            Employees.Add(new Employee
            {
                Id = i,
                Name = $"{firstName} {lastName}",
                Department = dept,
                Level = level,
                Salary = baseSalary + rng.Next(-10_000, 20_000),
                HireDate = DateTime.Today.AddDays(-rng.Next(180, 3650)),
                IsActive = rng.NextDouble() > 0.15,
                City = "New York",
                Performance = Math.Round(rng.NextDouble() * 100, 1),
                Rating = rng.Next(1, 6)
            });
        }
    }
}
