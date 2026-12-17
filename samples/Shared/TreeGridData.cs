using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;

namespace SampleApp.Shared;

/// <summary>Raises <see cref="PropertyChanged"/> for the rows of the Tree Grid page.</summary>
public abstract class TreeRow : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Stores a value and says so.</summary>
    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>A folder or file: a tree through child collections (<c>ChildrenPath="Children"</c>).</summary>
[KumikoGridItem]
public sealed class FolderItem : TreeRow
{
    private string _name = "";
    private long _size;

    /// <summary>The name in the expander column.</summary>
    public string Name { get => _name; set => Set(ref _name, value); }

    /// <summary>Size in KB.</summary>
    public long Size { get => _size; set => Set(ref _size, value); }

    /// <summary>When it last changed.</summary>
    public DateTime Modified { get; set; }

    /// <summary>What the folder holds. The grid follows it at every level.</summary>
    public ObservableCollection<FolderItem> Children { get; } = new();
}

/// <summary>A person who names a manager: a tree from a flat list (<c>IdPath="Id" ParentIdPath="ManagerId"</c>).</summary>
[KumikoGridItem]
public sealed class StaffMember : TreeRow
{
    private int _managerId;

    /// <summary>The person's id.</summary>
    public int Id { get; init; }

    /// <summary>The manager's id; 0 for nobody (<c>RootParentId="0"</c>). Changing it moves the row and its reports.</summary>
    public int ManagerId { get => _managerId; set => Set(ref _managerId, value); }

    /// <summary>The name in the expander column.</summary>
    public string Name { get; set; } = "";

    /// <summary>The job title.</summary>
    public string Title { get; set; } = "";

    /// <summary>The office.</summary>
    public string Office { get; set; } = "";
}

/// <summary>The rows of the Tree Grid page (#471) on both hosts, and the changes its buttons make.</summary>
public static class TreeGridData
{
    private static readonly DateTime s_start = new(2026, 1, 5, 9, 0, 0);

    /// <summary>A few folders, three levels deep.</summary>
    public static ObservableCollection<FolderItem> Folders()
    {
        var roots = new ObservableCollection<FolderItem>();
        int n = 0;
        foreach (string root in new[] { "Documents", "Pictures", "Projects", "Empty folder" })
        {
            var folder = Item(root, n++);
            roots.Add(folder);
            if (root == "Empty folder") continue;
            for (int i = 1; i <= 4; i++)
            {
                var sub = Item($"{root} {2022 + i}", n++);
                folder.Children.Add(sub);
                for (int j = 1; j <= 5; j++)
                    sub.Children.Add(Item($"File {i}.{j}", n++));
            }
        }
        return roots;
    }

    /// <summary>100,100 items: 100 folders of 1,000 files.</summary>
    public static ObservableCollection<FolderItem> LargeFolders()
    {
        var roots = new ObservableCollection<FolderItem>();
        for (int i = 0; i < 100; i++)
        {
            var folder = Item($"Archive {i + 1}", i);
            for (int j = 0; j < 1000; j++)
                folder.Children.Add(Item($"Scan {i + 1}-{j + 1}", j));
            roots.Add(folder);
        }
        return roots;
    }

    /// <summary>A company as a flat list, in no useful order: each person names a manager by id.</summary>
    public static ObservableCollection<StaffMember> Staff() => new()
    {
        new() { Id = 5, ManagerId = 2, Name = "Emil Sørensen", Title = "Engineer", Office = "Copenhagen" },
        new() { Id = 1, ManagerId = 0, Name = "Ana Reyes", Title = "Chief executive", Office = "Chicago" },
        new() { Id = 3, ManagerId = 1, Name = "Chidi Obi", Title = "Head of sales", Office = "Lagos" },
        new() { Id = 2, ManagerId = 1, Name = "Bruno Costa", Title = "Head of engineering", Office = "Lisbon" },
        new() { Id = 6, ManagerId = 2, Name = "Fatima Khan", Title = "Engineer", Office = "Chicago" },
        new() { Id = 7, ManagerId = 6, Name = "Goro Sato", Title = "Intern", Office = "Osaka" },
        new() { Id = 4, ManagerId = 3, Name = "Dana Levi", Title = "Account manager", Office = "Chicago" },
        new() { Id = 8, ManagerId = 3, Name = "Hanna Berg", Title = "Account manager", Office = "Copenhagen" },
        new() { Id = 9, ManagerId = 0, Name = "Iris Novak", Title = "Advisor", Office = "Lisbon" },
    };

    /// <summary>Adds a file to the first folder and returns it.</summary>
    public static FolderItem AddFile(ObservableCollection<FolderItem> roots)
    {
        var file = Item($"New file {roots[0].Children.Count + 1}", roots[0].Children.Count);
        roots[0].Children.Add(file);
        return file;
    }

    /// <summary>Moves Fatima, and her intern with her, between the two departments by changing one id.</summary>
    public static StaffMember MoveFatima(ObservableCollection<StaffMember> staff)
    {
        var fatima = staff.First(p => p.Id == 6);
        fatima.ManagerId = fatima.ManagerId == 2 ? 3 : 2;
        return fatima;
    }

    /// <summary>One step of the live updates: new sizes, and a log file that comes and goes in the second folder.</summary>
    public static void Tick(ObservableCollection<FolderItem> roots, int step)
    {
        foreach (var folder in roots)
            folder.Size += 1 + step % 7;
        var children = roots[1].Children;
        if (children.Count > 0 && children[0].Name == "Live log") children.RemoveAt(0);
        else children.Insert(0, Item("Live log", step));
    }

    private static FolderItem Item(string name, int n) =>
        new() { Name = name, Size = 4 + n * 37 % 900, Modified = s_start.AddHours(n * 31 % 4000) };
}
