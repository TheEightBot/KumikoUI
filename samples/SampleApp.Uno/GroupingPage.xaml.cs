using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Grouping demo (← SampleApp.Maui GroupingPage). Drives group descriptions, expand/collapse,
/// group summary rows and filtering toggling through the control's <c>GroupDescriptions</c> and <c>GroupSummaryRows</c> collections.
/// </summary>
public sealed partial class GroupingPage : Page
{
    private static readonly string[] Departments = { "Engineering", "Marketing", "Sales", "HR", "Finance", "Design", "Support" };
    private static readonly string[] Cities = { "New York", "San Francisco", "Austin", "Seattle", "Chicago", "Denver", "Boston" };
    private static readonly string[] Levels = { "Junior", "Mid", "Senior", "Staff", "Principal", "Director" };
    private static readonly string[] FirstNames = { "Alice", "Bob", "Charlie", "Diana", "Eve", "Frank", "Grace", "Hank", "Iris", "Jack" };
    private static readonly string[] LastNames = { "Smith", "Johnson", "Williams", "Brown", "Jones", "Garcia", "Miller", "Davis", "Wilson", "Moore" };

    private readonly GroupingViewModel _viewModel = new();
    private readonly Random _random = new(123);
    private readonly CountBadgeGroupHeaderRenderer _badgeHeaders = new();
    private bool _hasGroupSummary;

    public GroupingPage()
    {
        this.InitializeComponent();
        DataContext = _viewModel;
        ApplyGridTheme();
        Loaded += (_, _) => ApplyGridTheme();
        ActualThemeChanged += (_, _) => ApplyGridTheme();
        kumiko.GroupHeaderRenderer = _badgeHeaders;
        LoadSampleData();
    }

    // ── Theme ──

    // The page's own style (shared with SampleApp.Maui), in its light or dark variant. Assigning GridStyle stops
    // the grid from following the element theme by itself, so the page follows it instead.
    private void ApplyGridTheme()
    {
        var theme = ActualTheme;
        if (theme == ElementTheme.Default)
            theme = Application.Current?.RequestedTheme == ApplicationTheme.Dark ? ElementTheme.Dark : ElementTheme.Light;
        kumiko.GridStyle = GroupingTheme.Create(theme == ElementTheme.Dark);
    }

    private void LoadSampleData()
    {
        for (int i = 1; i <= 300; i++)
        {
            _viewModel.Employees.Add(new GroupingEmployee
            {
                Id = i,
                Name = $"{FirstNames[_random.Next(FirstNames.Length)]} {LastNames[_random.Next(LastNames.Length)]}",
                Department = Departments[_random.Next(Departments.Length)],
                Salary = _random.Next(45000, 180000),
                IsActive = _random.NextDouble() > 0.15,
                City = Cities[_random.Next(Cities.Length)],
                Level = Levels[_random.Next(Levels.Length)],
            });
        }
    }

    // ── Grouping controls ──

    private void OnGroupByDepartmentClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
        kumiko.GroupDescriptions.Add(new GroupDescription("Department", "Department"));
    }

    private void OnGroupByLevelClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
        kumiko.GroupDescriptions.Add(new GroupDescription("Level", "Level"));
    }

    private void OnGroupByBothClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
        kumiko.GroupDescriptions.Add(new GroupDescription("Department", "Department"));
        kumiko.GroupDescriptions.Add(new GroupDescription("Level", "Level"));
    }

    // Groups sorted by an aggregate instead of by key: the department with the largest total salary first. A tap on
    // the group's chip in the grouping panel flips the order (smallest total first).
    private void OnLargestGroupsFirstClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
        kumiko.GroupDescriptions.Add(new GroupDescription("Department", "Department")
        {
            SortBySummary = new SummaryColumnDescription("Salary", SummaryType.Sum),
            GroupSortDirection = KumikoSortDirection.Descending,
        });
    }

    private void OnClearGroupsClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupDescriptions.Clear();
    }

    private void OnExpandAllClicked(object sender, RoutedEventArgs e)
    {
        kumiko.DataSource.ExpandAllGroups();
    }

    private void OnCollapseAllClicked(object sender, RoutedEventArgs e)
    {
        kumiko.DataSource.CollapseAllGroups();
    }

    private void OnAddGroupSummaryClicked(object sender, RoutedEventArgs e)
    {
        if (_hasGroupSummary)
        {
            kumiko.GroupSummaryRows.Clear();
            _hasGroupSummary = false;
            groupSummaryToggle.Content = "Add Group Summary";
        }
        else
        {
            var summaryRow = new GroupSummaryRow
            {
                Name = "GroupTotals",
                Title = "Group Summary"
            };
            summaryRow.Columns.Add(new SummaryColumnDescription
            {
                PropertyName = "Salary",
                SummaryType = SummaryType.Sum,
                Format = "C0"
            });
            summaryRow.Columns.Add(new SummaryColumnDescription
            {
                PropertyName = "Id",
                SummaryType = SummaryType.Count,
                Label = "Count: "
            });
            kumiko.GroupSummaryRows.Add(summaryRow);

            // The salary average goes in its own row: a summary row shows one aggregate per column
            // (several aggregates of the same property in one row are tracked in #19).
            var averageRow = new GroupSummaryRow
            {
                Name = "GroupAverages",
                Title = "Group Average"
            };
            averageRow.Columns.Add(new SummaryColumnDescription
            {
                PropertyName = "Salary",
                SummaryType = SummaryType.Average,
                Format = "C0",
                Label = "Avg: "
            });
            kumiko.GroupSummaryRows.Add(averageRow);

            // A summary cell drawn by a custom renderer (#334): a group's pay against a 110,000 per head budget,
            // in red when it is over. Salaries are whole numbers, so the aggregate adds them as decimals.
            var budgetRow = new GroupSummaryRow
            {
                Name = "GroupBudget",
                Title = "Vs. Budget"
            };
            budgetRow.Columns.Add(new SummaryColumnDescription
            {
                PropertyName = "Salary",
                SummaryType = SummaryType.Custom,
                CustomAggregate = values => values.Sum(v => Convert.ToDecimal(v)) - values.Count * 110000m,
                Format = "+$#,##0;-$#,##0;$0",
                Label = "Budget: ",
                CustomCellRenderer = new SignedSummaryCellRenderer(),
            });
            kumiko.GroupSummaryRows.Add(budgetRow);
            _hasGroupSummary = true;
            groupSummaryToggle.Content = "Remove Group Summary";
        }
    }

    private void OnToggleFilteringClicked(object sender, RoutedEventArgs e)
    {
        kumiko.AllowFiltering = !kumiko.AllowFiltering;
        filterToggle.Content = kumiko.AllowFiltering ? "Filtering: ON" : "Filtering: OFF";
    }

    // A grouped column repeats what the group headers say (#382): hide it while the rows are grouped by it
    private void OnToggleGroupedColumnsClicked(object? sender, RoutedEventArgs e)
    {
        kumiko.ShowGroupedColumns = !kumiko.ShowGroupedColumns;
        groupedColumnsToggle.Content = kumiko.ShowGroupedColumns ? "Grouped Columns: Shown" : "Grouped Columns: Hidden";
    }

    // The group headers' content is drawn by a custom renderer (#332): the item count in a badge. Null draws the text.
    private void OnToggleBadgeHeadersClicked(object sender, RoutedEventArgs e)
    {
        kumiko.GroupHeaderRenderer = kumiko.GroupHeaderRenderer == null ? _badgeHeaders : null;
    }

    private void OnToggleGridLinesClicked(object sender, RoutedEventArgs e)
    {
        kumiko.ShowHorizontalGridLines = kumiko.ShowHorizontalGridLines != true;
        kumiko.ShowVerticalGridLines = kumiko.ShowVerticalGridLines != true;
    }
}

/// <summary>ViewModel for the Grouping page.</summary>
public class GroupingViewModel
{
    public ObservableCollection<GroupingEmployee> Employees { get; } = new();
}

/// <summary>Employee model for the Grouping page demo.</summary>
[KumikoUI.Core.Data.KumikoGridItem]
public class GroupingEmployee : INotifyPropertyChanged
{
    private int _id;
    private string _name = string.Empty;
    private string _department = string.Empty;
    private decimal _salary;
    private bool _isActive;
    private string _city = string.Empty;
    private string _level = string.Empty;

    public int Id { get => _id; set { _id = value; OnPropertyChanged(); } }
    public string Name { get => _name; set { _name = value; OnPropertyChanged(); } }
    public string Department { get => _department; set { _department = value; OnPropertyChanged(); } }
    public decimal Salary { get => _salary; set { _salary = value; OnPropertyChanged(); } }
    public bool IsActive { get => _isActive; set { _isActive = value; OnPropertyChanged(); } }
    public string City { get => _city; set { _city = value; OnPropertyChanged(); } }
    public string Level { get => _level; set { _level = value; OnPropertyChanged(); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
