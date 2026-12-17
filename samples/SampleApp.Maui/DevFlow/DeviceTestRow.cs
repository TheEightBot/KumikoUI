using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;

namespace SampleApp.Maui;

/// <summary>A row of the device test page (<see cref="DeviceTestPage"/>).</summary>
[KumikoGridItem]
public sealed class DeviceTestRow : INotifyPropertyChanged
{
    private static readonly string[] s_departments = ["Sales", "Design", "Support", "Finance"];

    private string _name = "", _department = "", _notes = "";
    private decimal _salary;
    private double _score;
    private bool _active;
    private DateTime _hireDate;

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The row number, from 1.</summary>
    public int Id { get; set; }

    /// <summary>"Person 001" and so on, so that text order is row order.</summary>
    public string Name { get => _name; set => Set(ref _name, value); }

    /// <summary>One of four departments, in turn.</summary>
    public string Department { get => _department; set => Set(ref _department, value); }

    /// <summary>Falls from row to row, so that an ascending sort turns the rows around.</summary>
    public decimal Salary { get => _salary; set => Set(ref _salary, value); }

    /// <summary>0 to 100.</summary>
    public double Score { get => _score; set => Set(ref _score, value); }

    /// <summary>True for every odd row.</summary>
    public bool Active { get => _active; set => Set(ref _active, value); }

    /// <summary>A date per row.</summary>
    public DateTime HireDate { get => _hireDate; set => Set(ref _hireDate, value); }

    /// <summary>Text that is longer than its column.</summary>
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    /// <summary>The address the hyperlink column opens.</summary>
    public string Link => $"https://example.com/person/{Id}";

    /// <summary>The series of the sparkline column.</summary>
    public double[] Trend => [Id % 5, 3, Id % 7, 8, 2, Id % 3];

    /// <summary>Creates the rows, always the same.</summary>
    public static ObservableCollection<DeviceTestRow> Create(int count) => new(Enumerable.Range(1, count).Select(Create1));

    /// <summary>Creates row <paramref name="id"/>.</summary>
    public static DeviceTestRow Create1(int id) => new()
    {
        Id = id,
        Name = $"Person {id:000}",
        Department = s_departments[(id - 1) % s_departments.Length],
        Salary = 100_000m - id * 100m,
        Score = id * 37.0 % 101,
        Active = id % 2 == 1,
        HireDate = new DateTime(2020, 1, 1).AddDays(id),
        Notes = $"Note {id}: this text is a good deal longer than the column that shows it, so that the cell cuts it.",
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
