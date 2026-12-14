using System.Collections.ObjectModel;
using KumikoUI.Maui;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Tree grid (#471): <c>KumikoTreeGrid</c> over both shapes of hierarchical data (<see cref="TreeGridData"/>), items
/// with child collections and a flat list of ids and parent ids, with live changes and a tree of 100,100 items.
/// </summary>
public partial class TreeGridPage : ContentPage
{
    private ObservableCollection<FolderItem> _folders = TreeGridData.Folders();
    private readonly ObservableCollection<StaffMember> _staff = TreeGridData.Staff();
    private readonly IDispatcherTimer _timer;
    private int _step;

    public TreeGridPage()
    {
        InitializeComponent();
        folders.ItemsSource = _folders;
        staff.ItemsSource = _staff;
        folders.Expand(_folders[0]);
        folders.NodeExpanded += (_, e) => status.Text = $"Expanded {((FolderItem)e.DataItem).Name} at level {e.Level}";
        folders.NodeCollapsed += (_, e) => status.Text = $"Collapsed {((FolderItem)e.DataItem).Name} at level {e.Level}";

        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => TreeGridData.Tick(_folders, _step++);
        Unloaded += (_, _) => SetLive(false);
    }

    private KumikoTreeGrid Shown => staff.IsVisible ? staff : folders;

    private void Show(KumikoTreeGrid tree, string text)
    {
        folders.IsVisible = tree == folders;
        staff.IsVisible = tree == staff;
        status.Text = text;
    }

    private void ShowFolders(ObservableCollection<FolderItem> roots, string text)
    {
        folders.ItemsSource = _folders = roots;
        Show(folders, text);
    }

    private void OnFoldersClicked(object? sender, EventArgs e) =>
        ShowFolders(TreeGridData.Folders(), "Tree grid: folders with child collections");

    private void OnLargeClicked(object? sender, EventArgs e) =>
        ShowFolders(TreeGridData.LargeFolders(), "Tree grid: 100,100 items in 100 folders");

    private void OnStaffClicked(object? sender, EventArgs e) =>
        Show(staff, "Tree grid: a flat list, each person names a manager by id");

    private void OnExpandAllClicked(object? sender, EventArgs e) => Shown.ExpandAll();

    private void OnCollapseAllClicked(object? sender, EventArgs e) => Shown.CollapseAll();

    // Changing a child collection or a parent id is enough; ExpandToItem then shows where the row went.
    private void OnChangeClicked(object? sender, EventArgs e)
    {
        if (Shown == staff) staff.ExpandToItem(TreeGridData.MoveFatima(_staff));
        else folders.ExpandToItem(TreeGridData.AddFile(_folders));
    }

    private void OnLiveClicked(object? sender, EventArgs e) => SetLive(!_timer.IsRunning);

    private void SetLive(bool on)
    {
        if (on) _timer.Start();
        else _timer.Stop();
        live.Text = on ? "Stop live updates" : "Start live updates";
    }
}
