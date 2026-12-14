using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SampleApp.Uno;

/// <summary>
/// Employee model implementing <see cref="INotifyPropertyChanged"/> for live cell updates.
/// Showcases every column type: Text, Numeric, Boolean, Date, ComboBox, Picker, Template.
/// Shared by <see cref="BasicGridPage"/> and <see cref="MvvmActionsPage"/>.
/// </summary>
[KumikoUI.Core.Data.KumikoGridItem]
public class Employee : INotifyPropertyChanged, SampleApp.Shared.IHasHireDate
{
    private int _id;
    private string _name = string.Empty;
    private string _department = string.Empty;
    private string _phone = string.Empty;
    private decimal _salary;
    private System.DateTime _hireDate;
    private System.TimeOnly _shiftStart = new(9, 0);
    private System.DateTime _lastLogin = System.DateTime.Now;
    private bool _isActive;
    private bool? _approved;
    private string _city = string.Empty;
    private string _level = string.Empty;
    private string _mentor = string.Empty;
    private double _performance;
    private int _rating;

    public int Id
    {
        get => _id;
        set { _id = value; OnPropertyChanged(); }
    }

    public string Name
    {
        get => _name;
        set { _name = value; OnPropertyChanged(); }
    }

    /// <summary>ComboBox column — dropdown editor.</summary>
    public string Department
    {
        get => _department;
        set { _department = value; OnPropertyChanged(); }
    }

    /// <summary>Text column with an input mask (<c>(###) ###-####</c>): stored as digits only.</summary>
    public string Phone
    {
        get => _phone;
        set { _phone = value; OnPropertyChanged(); }
    }

    public decimal Salary
    {
        get => _salary;
        set { _salary = value; OnPropertyChanged(); }
    }

    public System.DateTime HireDate
    {
        get => _hireDate;
        set { _hireDate = value; OnPropertyChanged(); }
    }

    /// <summary>Time column — hour and minute editor.</summary>
    public System.TimeOnly ShiftStart
    {
        get => _shiftStart;
        set { _shiftStart = value; OnPropertyChanged(); }
    }

    /// <summary>DateTime column — calendar with a time row.</summary>
    public System.DateTime LastLogin
    {
        get => _lastLogin;
        set { _lastLogin = value; OnPropertyChanged(); }
    }

    /// <summary>Boolean column — checkbox toggle.</summary>
    public bool IsActive
    {
        get => _isActive;
        set { _isActive = value; OnPropertyChanged(); }
    }

    /// <summary>Tri-state Boolean column: unchecked, checked, or indeterminate (null).</summary>
    public bool? Approved
    {
        get => _approved;
        set { _approved = value; OnPropertyChanged(); }
    }

    public string City
    {
        get => _city;
        set { _city = value; OnPropertyChanged(); }
    }

    /// <summary>ComboBox column, auto-complete: searched in a directory as the user types.</summary>
    public string Mentor
    {
        get => _mentor;
        set { _mentor = value; OnPropertyChanged(); }
    }

    /// <summary>Picker column — scroll-wheel selector.</summary>
    public string Level
    {
        get => _level;
        set { _level = value; OnPropertyChanged(); }
    }

    /// <summary>ProgressBar column — drawn as a bar (0-100).</summary>
    public double Performance
    {
        get => _performance;
        set { _performance = value; OnPropertyChanged(); }
    }

    /// <summary>The series a Sparkline column draws (#401).</summary>
    public double[] Trend => _trend ??= Enumerable.Range(0, 8)
        .Select(i => Math.Round(Performance * (0.6 + 0.4 * Math.Sin(Id * 1.7 + i)), 1)).ToArray();
    private double[]? _trend;

    /// <summary>The address the Hyperlink column opens (#375).</summary>
    public string ProfileUrl => $"https://example.com/people/{Id}";

    /// <summary>Template column — edited with numeric up/down (1-5).</summary>
    public int Rating
    {
        get => _rating;
        set { _rating = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
