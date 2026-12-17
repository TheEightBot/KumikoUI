#pragma warning disable KUMIKOEXP002 // the tree grid under test
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI <see cref="KumikoTreeGrid"/> (#461, #462): its properties reach the grid it draws through and follow it, and
/// every way to describe a hierarchy shows the same rows. The rows themselves are tested in Core.
/// </summary>
public class KumikoTreeGridTests
{
    private sealed class Folder(string name, int id, int parent, params Folder[] children)
    {
        public string Name { get; set; } = name;
        public int Id { get; } = id;
        public int Parent { get; } = parent;
        public ObservableCollection<Folder> Children { get; } = new(children);
    }

    private static readonly Folder s_b = new("b", 2, 1);
    private static readonly Folder s_a = new("a", 1, 0, s_b);
    private static readonly Folder s_c = new("c", 3, 0);

    private static KumikoTreeGrid NewTree(bool expanded = true)
    {
        // No announcements: the screen reader is not implemented on the plain net10.0 test host.
        var tree = new KumikoTreeGrid { AnnounceChanges = false, IsExpandedByDefault = expanded };
        tree.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return tree;
    }

    private static string Rows(KumikoTreeGrid tree) =>
        string.Join(" ", Enumerable.Range(0, tree.DataSource.RowCount).Select(r => ((Folder)tree.DataSource.GetItem(r)).Name));

    [Fact]
    public void ChildrenPath_ShowsTheChildren_WhateverTheOrderOfTheProperties()
    {
        var first = NewTree();
        first.ChildrenPath = "Children";
        first.ItemsSource = new[] { s_a, s_c };
        var last = NewTree();
        last.ItemsSource = new[] { s_a, s_c };
        Assert.Equal("a c", Rows(last)); // nothing says how to find children yet
        last.ChildrenPath = "Children";

        Assert.Equal("a b c", Rows(first));
        Assert.Equal("a b c", Rows(last));
    }

    [Fact]
    public void ParentIdPath_WithARootValueFromXaml()
    {
        var tree = NewTree();
        tree.IdPath = "Id";
        tree.ParentIdPath = "Parent";
        tree.RootParentId = "0";
        tree.ItemsSource = new[] { s_b, s_a, s_c };

        Assert.Equal("a b c", Rows(tree));
        Assert.Empty(tree.DataSource.Tree!.Issues); // 0 is a root, not a missing parent
    }

    [Fact]
    public void HierarchyBinding_WinsOverThePaths_AndNullGoesBackToThem()
    {
        var tree = NewTree();
        tree.ChildrenPath = "Children";
        tree.ItemsSource = new[] { s_a, s_c };
        tree.HierarchyBinding = KumikoHierarchyBinding.FromChildren(_ => null);
        Assert.Equal("a c", Rows(tree));

        tree.HierarchyBinding = null;
        Assert.Equal("a b c", Rows(tree));
    }

    [Fact]
    public void IsExpandedByDefault_IsOff()
    {
        var tree = NewTree(expanded: false);
        tree.ChildrenPath = "Children";
        tree.ItemsSource = new[] { s_a, s_c };
        Assert.False(new KumikoTreeGrid().IsExpandedByDefault);
        Assert.Equal("a c", Rows(tree));

        tree.IsExpandedByDefault = true;
        Assert.Equal("a b c", Rows(tree));
    }

    [Fact]
    public void ATreeIsNeverGrouped_EvenBeforeItHasAHierarchy() =>
        Assert.Throws<InvalidOperationException>(() =>
            new KumikoTreeGrid().DataSource.AddGroupDescription(new GroupDescription("Name")));

    [Fact]
    public void Content_CannotBeReplaced()
    {
        var tree = NewTree();
        Assert.Same(tree.Grid, tree.Content);
        Assert.Throws<InvalidOperationException>(() => tree.Content = new ContentView());
    }

    [Fact]
    public void ForwardedProperties_HaveTheDefaultsOfTheDataGrid()
    {
        var tree = new KumikoTreeGrid();
        var grid = new KumikoDataGrid();
        foreach (string name in Forwarded())
        {
            object? own = typeof(KumikoTreeGrid).GetProperty(name)!.GetValue(tree);
            object? expected = typeof(KumikoDataGrid).GetProperty(name)!.GetValue(grid);
            if (expected is ICollection) Assert.Empty((ICollection)own!);
            else if (expected is KumikoStyle) Assert.NotNull(own);
            else Assert.Equal(expected, own);
        }
    }

    [Fact]
    public void ForwardedProperties_ReachTheGrid()
    {
        var tree = new KumikoTreeGrid();
        tree.SetValue(KumikoTreeGrid.RowHeightProperty, 50d);
        tree.SetValue(KumikoTreeGrid.AllowSortingProperty, false);
        tree.SetValue(KumikoTreeGrid.SearchTextProperty, "x");
        Assert.Equal(50d, tree.Grid.RowHeight);
        Assert.Equal(50f, tree.GridStyle.RowHeight);
        Assert.False(tree.Grid.AllowSorting);
        Assert.Equal("x", tree.DataSource.SearchText);

        var columns = new ObservableCollection<KumikoColumn> { new() { PropertyName = "Name" } };
        tree.Columns = columns;
        Assert.Same(columns, tree.Grid.Columns);
        Assert.Single(tree.DataSource.Columns);
        tree.Columns = null!;
        Assert.Empty(tree.Columns);
        Assert.Same(tree.Grid.Columns, tree.GetValue(KumikoTreeGrid.ColumnsProperty));
    }

    [Fact]
    public void TheNewerFeatures_ReachTheGrid_AndWorkOnTheTree()
    {
        var tree = NewTree();
        tree.ItemsSource = new[] { new Folder("a", 1, 0, new Folder("b", 2, 1)) };
        tree.ChildrenPath = "Children";
        double zoom = 0;
        tree.ZoomChanged += (_, _) => zoom = tree.ZoomFactor;
        tree.ZoomFactor = 2;
        tree.ShowFilterRow = true;
        tree.GridSelectionUnit = KumikoSelectionUnit.Cell;
        tree.IsUndoEnabled = true;
        tree.CellReadOnlyResolver = (item, _) => ((Folder)item).Name == "b";
        tree.ColumnBands.Add(new KumikoColumnBand { Key = "k", Header = "Band" });
        tree.Columns[0].BandKey = "k";

        Assert.Equal((2d, 2f, 2d), (tree.Grid.ZoomFactor, tree.InputController.ZoomFactor, zoom));
        Assert.True(tree.GridStyle.ShowFilterRow);
        Assert.Equal(KumikoSelectionUnit.Cell, tree.Selection.Unit);
        Assert.True(tree.EditSession.UndoStack.IsEnabled);
        Assert.True(tree.EditSession.IsCellReadOnly(tree.DataSource.GetItem(1), tree.Columns[0]));
        Assert.Same(tree.Grid.ColumnBands, tree.ColumnBands);

        tree.InputController.ZoomFactor = 1.5f; // a pinch
        Assert.Equal(1.5, tree.ZoomFactor);
    }

    [Fact]
    public void ForwardedEvents_ComeFromTheTree()
    {
        var tree = NewTree();
        object? sender = null;
        tree.ZoomChanged += (s, _) => sender = s;
        tree.InputController.ZoomFactor = 1.5f;
        Assert.Same(tree, sender);
        // Every event of the tree that the grid has too follows the grid's
        var grid = typeof(KumikoDataGrid).GetEvents().Where(e => e.DeclaringType == typeof(KumikoDataGrid)).Select(e => e.Name).ToHashSet();
        foreach (var e in typeof(KumikoTreeGrid).GetEvents().Where(e => e.DeclaringType == typeof(KumikoTreeGrid) && grid.Contains(e.Name)))
        {
            var field = typeof(KumikoDataGrid).GetField(e.Name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field is not null) Assert.True(field.GetValue(tree.Grid) is not null, e.Name); // none: the event is another object's
        }
    }

    [Fact]
    public void Theme_AssignedItsDefault_IsStillAnAssignment()
    {
        var tree = new KumikoTreeGrid();
        Assert.True(tree.FollowSystemTheme);
        tree.Theme = KumikoThemeMode.Light;
        Assert.False(tree.FollowSystemTheme);

        var style = new KumikoStyle();
        tree.GridStyle = style;
        Assert.Same(style, tree.GridStyle);
        Assert.Same(style, tree.GetValue(KumikoTreeGrid.GridStyleProperty));
    }

    [Fact]
    public void SelectedItem_IsTwoWay()
    {
        var tree = NewTree();
        tree.ChildrenPath = "Children";
        tree.ItemsSource = new[] { s_a, s_c };
        var raised = new List<(object? Sender, int Added)>();
        tree.SelectionChanged += (s, e) => raised.Add((s, e.AddedItems.Count));
        var changed = new List<string?>();
        ((INotifyPropertyChanged)tree).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        tree.Selection.Select(s_b);
        Assert.Same(s_b, tree.SelectedItem);
        Assert.Contains("SelectedItem", changed);
        Assert.Same(tree, Assert.Single(raised).Sender);

        tree.SelectedItem = s_c;
        Assert.Equal(new object[] { s_c }, tree.SelectedItems!.Cast<object>());

        tree.SelectedItem = new Folder("other", 9, 0); // not in the tree
        Assert.Null(tree.SelectedItem);
    }

    [Fact]
    public void ScrollToItem_ExpandsTheAncestors()
    {
        var tree = NewTree(expanded: false);
        tree.ChildrenPath = "Children";
        tree.ItemsSource = new[] { s_a, s_c };
        Assert.False(tree.ScrollToItem(s_b, expandAncestors: false));
        Assert.True(tree.ScrollToItem(s_b));
        Assert.Equal("a b c", Rows(tree));
    }

    // ── Nodes (#463, #464) ──

    private static KumikoTreeGrid NewFolders(bool expanded = true)
    {
        var tree = NewTree(expanded);
        tree.ChildrenPath = "Children";
        tree.ItemsSource = new[] { s_a, s_c };
        return tree;
    }

    [Fact]
    public void ExpanderProperties_ReachTheSource()
    {
        var tree = NewFolders();
        Assert.Null(tree.ExpanderColumn);
        Assert.True(double.IsNaN(tree.IndentWidth));
        Assert.Equal(10, tree.MaxIndentLevel);
        Assert.Equal(tree.MaxIndentLevel, tree.DataSource.TreeMaxIndentLevel);

        var id = new KumikoColumn { Header = "Id", PropertyName = "Id" };
        tree.Columns.Add(id);
        Assert.Same(tree.Columns[0], tree.DataSource.TreeExpanderColumn);
        tree.ExpanderColumn = id;
        tree.IndentWidth = 12;
        tree.MaxIndentLevel = 3;
        Assert.Same(id, tree.DataSource.TreeExpanderColumn);
        Assert.Equal(12f, tree.DataSource.TreeIndentWidth);
        Assert.Equal(3, tree.DataSource.TreeMaxIndentLevel);
        tree.IndentWidth = double.NaN;
        Assert.Null(tree.DataSource.TreeIndentWidth);
    }

    [Fact]
    public void ExpandAndCollapse_RaiseTheEventsFromTheTree()
    {
        var tree = NewFolders(expanded: false);
        var log = new List<string>();
        bool cancel = false;
        tree.NodeExpanding += (s, e) => { log.Add("expanding " + Name(s, e.DataItem)); e.Cancel = cancel; };
        tree.NodeExpanded += (s, e) => log.Add("expanded " + Name(s, e.DataItem));
        tree.NodeCollapsing += (s, e) => { log.Add("collapsing " + Name(s, e.DataItem)); e.Cancel = cancel; };
        tree.NodeCollapsed += (s, e) => log.Add("collapsed " + Name(s, e.DataItem));

        Assert.False(tree.IsExpanded(s_a));
        Assert.True(tree.Expand(s_a));
        Assert.True(tree.IsExpanded(s_a));
        Assert.Equal("a b c", Rows(tree));
        cancel = true;
        Assert.False(tree.Collapse(s_a));
        cancel = false;
        Assert.True(tree.Collapse(s_a));
        cancel = true;
        Assert.False(tree.Expand(s_a));
        Assert.False(tree.ExpandToItem(s_b)); // needs a expanded
        Assert.Equal("a c", Rows(tree));
        Assert.Equal(["expanding a", "expanded a", "collapsing a", "collapsing a", "collapsed a", "expanding a", "expanding a"], log);

        Assert.False(tree.Expand(new Folder("other", 9, 0)));
        Assert.False(tree.IsExpanded(s_c)); // no children
        Assert.Throws<ArgumentNullException>(() => tree.Expand(null!));

        string Name(object? sender, object item)
        {
            Assert.Same(tree, sender);
            return ((Folder)item).Name;
        }
    }

    [Fact]
    public void ExpandAll_CollapseAll_AndExpandToItem()
    {
        var tree = NewFolders(expanded: false);
        int events = 0;
        tree.NodeExpanding += (_, _) => events++;
        tree.ExpandAll();
        Assert.Equal("a b c", Rows(tree));
        Assert.True(tree.CollapseAll());
        Assert.Equal("a c", Rows(tree));
        Assert.Equal(0, events);
        Assert.True(tree.ExpandToItem(s_b));
        Assert.Equal("a b c", Rows(tree));
        Assert.Equal(1, events);
        Assert.False(tree.ExpandToItem(new Folder("other", 9, 0)));
    }

    [Fact]
    public void ExpandToMatches_OpensTheWayWhileAFilterIsActive()
    {
        var tree = NewFolders(expanded: false);
        Assert.False(tree.ExpandToMatches);
        tree.DataSource.SetFilter(i => ((Folder)i).Name == "b");
        Assert.Equal("a", Rows(tree));
        tree.ExpandToMatches = true;
        Assert.Equal("a b", Rows(tree));
        tree.DataSource.SetFilter(null);
        Assert.Equal("a c", Rows(tree));
    }

    // ── Saved layout (#468) ──

    private sealed class Store : IKumikoLayoutStore
    {
        public string? Json;
        public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken) => new(Json);
        public ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
        {
            Json = json;
            return ValueTask.CompletedTask;
        }
    }

    private static readonly KumikoLayoutCaptureOptions s_options = new()
    {
        Parts = KumikoLayoutParts.All,
        ItemKeySelector = item => ((Folder)item).Id.ToString(),
    };

    [Fact]
    public void TheLayout_HoldsTheExpansion()
    {
        var tree = NewFolders(expanded: false);
        tree.Expand(s_a);
        string json = tree.GetLayoutState(s_options).ToJson();

        var other = NewFolders(expanded: false);
        other.ApplyLayoutState(KumikoLayoutState.FromJson(json));
        Assert.Equal("a c", Rows(other)); // the columns only
        other.ApplyLayoutState(KumikoLayoutState.FromJson(json), s_options);
        Assert.Equal("a b c", Rows(other));
        Assert.Null(other.GetLayoutState().ExpandedGroups);
    }

    [Fact]
    public async Task LayoutStateKey_SavesAndRestoresTheExpansion()
    {
        var store = new Store();
        var tree = Saving();
        tree.Grid.AttachLayoutAutoSave();
        tree.Expand(s_a);
        await tree.SaveLayoutStateAsync();
        Assert.Contains("\"expandedGroups\"", store.Json);

        var other = Saving();
        Assert.Equal("a c", Rows(other));
        other.Grid.AttachLayoutAutoSave();
        Assert.Equal("a b c", Rows(other));

        KumikoTreeGrid Saving()
        {
            var t = NewFolders(expanded: false);
            t.LayoutStateStore = store;
            t.LayoutStateOptions = s_options;
            t.LayoutSaveDelay = TimeSpan.FromMilliseconds(997);
            t.LayoutStateKey = "tree";
            return t;
        }
    }

    private static IEnumerable<string> Forwarded() =>
        ((IEnumerable<(BindableProperty Own, BindableProperty Inner)>)typeof(KumikoTreeGrid)
            .GetField("s_forwarded", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!)
        .Select(p => p.Own.PropertyName);
}
