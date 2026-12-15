#if KUMIKO_DEVICE_TESTS
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SampleApp.Uno.DeviceTests;

/// <summary>One row of the device test scenes: a value per column type, the same on every target and run.</summary>
[KumikoUI.Core.Data.KumikoGridItem]
public sealed class DeviceTestRow : INotifyPropertyChanged
{
    private static readonly string[] s_names = ["Ada", "Grace", "Linus", "Margaret", "Alan", "Barbara", "Edsger", "Donald"];
    private static readonly string[] s_departments = ["Design", "Engineering", "Marketing", "Sales", "Support"];

    private string _name = "";
    private string _department = "";
    private decimal _salary;
    private DateTime _hired;
    private bool _active;
    private int _quantity;
    private string _notes = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Id { get; set; }

    public string Name { get => _name; set => Set(ref _name, value); }

    public string Department { get => _department; set => Set(ref _department, value); }

    public decimal Salary { get => _salary; set => Set(ref _salary, value); }

    public DateTime Hired { get => _hired; set => Set(ref _hired, value); }

    public bool Active { get => _active; set => Set(ref _active, value); }

    public int Quantity { get => _quantity; set => Set(ref _quantity, value); }

    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public string Site => $"https://example.com/people/{Id}";

    public IReadOnlyList<double> Trend { get; set; } = [];

    /// <summary>Row <paramref name="i"/>, counted from 0. Names are unique and, with the padded number, sort as they are numbered.</summary>
    public static DeviceTestRow Create(int i) => new()
    {
        Id = i + 1,
        Name = $"{s_names[i % s_names.Length]} {i + 1:000}",
        Department = s_departments[i % s_departments.Length],
        Salary = 1000 + i * 10,
        Hired = new DateTime(2020, 1, 1).AddDays(i),
        Active = i % 2 == 0,
        Quantity = (i * 37) % 101,
        Notes = $"Note {i + 1}: a sentence that is a good deal longer than the column it is shown in",
        Trend = [1 + i % 3, 4, 2, 5, 3 + i % 2],
    };

    public static ObservableCollection<DeviceTestRow> CreateMany(int count) => new(Enumerable.Range(0, count).Select(Create));

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
#endif
