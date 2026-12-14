using System.Collections.ObjectModel;
using KumikoUI.Uno;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Tree grid (#471, ← SampleApp.Maui TreeGridPage): <c>KumikoTreeGrid</c> over both shapes of hierarchical data (<see cref="TreeGridData"/>), items
/// with child collections and a flat list of ids and parent ids, with live changes and a tree of 100,100 items.
/// </summary>
public sealed partial class TreeGridPage : Page
{
    private ObservableCollection<FolderItem> _folders = TreeGridData.Folders();
    private readonly ObservableCollection<StaffMember> _staff = TreeGridData.Staff();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _step;

    public TreeGridPage()
    {
        InitializeComponent();
        folders.ItemsSource = _folders;
        staff.ItemsSource = _staff;
        folders.Expand(_folders[0]);
        folders.NodeExpanded += (_, e) => status.Text = $"Expanded {((FolderItem)e.DataItem).Name} at level {e.Level}";
        folders.NodeCollapsed += (_, e) => status.Text = $"Collapsed {((FolderItem)e.DataItem).Name} at level {e.Level}";

        _timer.Tick += (_, _) => TreeGridData.Tick(_folders, _step++);
        Unloaded += (_, _) => SetLive(false);
    }

    private KumikoTreeGrid Shown => staff.Visibility == Visibility.Visible ? staff : folders;

    private void Show(KumikoTreeGrid tree, string text)
    {
        folders.Visibility = tree == folders ? Visibility.Visible : Visibility.Collapsed;
        staff.Visibility = tree == staff ? Visibility.Visible : Visibility.Collapsed;
        status.Text = text;
    }

    private void ShowFolders(ObservableCollection<FolderItem> roots, string text)
    {
        folders.ItemsSource = _folders = roots;
        Show(folders, text);
    }

    private void OnFoldersClicked(object sender, RoutedEventArgs e) =>
        ShowFolders(TreeGridData.Folders(), "Tree grid: folders with child collections");

    private void OnLargeClicked(object sender, RoutedEventArgs e) =>
        ShowFolders(TreeGridData.LargeFolders(), "Tree grid: 100,100 items in 100 folders");

    private void OnStaffClicked(object sender, RoutedEventArgs e) =>
        Show(staff, "Tree grid: a flat list, each person names a manager by id");

    private void OnExpandAllClicked(object sender, RoutedEventArgs e) => Shown.ExpandAll();

    private void OnCollapseAllClicked(object sender, RoutedEventArgs e) => Shown.CollapseAll();

    // Changing a child collection or a parent id is enough; ExpandToItem then shows where the row went.
    private void OnChangeClicked(object sender, RoutedEventArgs e)
    {
        if (Shown == staff) staff.ExpandToItem(TreeGridData.MoveFatima(_staff));
        else folders.ExpandToItem(TreeGridData.AddFile(_folders));
    }

    private void OnLiveClicked(object sender, RoutedEventArgs e) => SetLive(!_timer.IsEnabled);

    private void SetLive(bool on)
    {
        if (on) _timer.Start();
        else _timer.Stop();
        live.Content = on ? "Stop live updates" : "Start live updates";
    }
}
