using System.Collections.ObjectModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.Maui.Graphics;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// Tests that the bindable properties of the MAUI <see cref="KumikoDataGrid"/> reach the KumikoUI.Core objects
/// the grid owns (style, data source, selection model, edit session, input controller).
/// </summary>
public class KumikoDataGridMappingTests
{
    private sealed record Person(string Name, int Age);

    private static ObservableCollection<Person> People(int count) =>
        new(Enumerable.Range(0, count).Select(i => new Person($"P{i}", 20 + i)));

    // ── Defaults ─────────────────────────────────────────────────

    [Fact]
    public void NewGrid_BindableDefaults_MatchTheCoreStyleDefaults()
    {
        var grid = new KumikoDataGrid();

        Assert.Equal(grid.RowHeight, grid.GridStyle.RowHeight);
        Assert.Equal(grid.HeaderHeight, grid.GridStyle.HeaderHeight);
    }

    // ── Style sizing ─────────────────────────────────────────────

    [Fact]
    public void RowHeight_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { RowHeight = 52 };

        Assert.Equal(52f, grid.GridStyle.RowHeight);
    }

    [Fact]
    public void HeaderHeight_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { HeaderHeight = 64 };

        Assert.Equal(64f, grid.GridStyle.HeaderHeight);
    }

    // ── Style / theme ────────────────────────────────────────────

    [Fact]
    public void GridStyle_Set_ReplacesTheStyleAndFlowsToTheEditSession()
    {
        var grid = new KumikoDataGrid();
        var style = new KumikoStyle { RowHeight = 77 };

        grid.GridStyle = style;

        Assert.Same(style, grid.GridStyle);
        Assert.Same(style, grid.EditSession.Style);
    }

    [Fact]
    public void Theme_Set_AppliesThePresetToTheStyleAndEditSession()
    {
        var grid = new KumikoDataGrid();

        grid.Theme = KumikoThemeMode.Dark;

        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).BackgroundColor, grid.GridStyle.BackgroundColor);
        Assert.Same(grid.GridStyle, grid.EditSession.Style);
    }

    [Fact]
    public void StyleOptions_SurviveAThemeChange()
    {
        var grid = new KumikoDataGrid { ShowHorizontalGridLines = false };

        grid.Theme = KumikoThemeMode.Dark;

        Assert.False(grid.GridStyle.ShowHorizontalGridLines);
    }

    [Fact]
    public void StyleOptions_AreReappliedToAnAssignedStyle()
    {
        var grid = new KumikoDataGrid { ShowVerticalGridLines = false };
        var style = new KumikoStyle { ShowVerticalGridLines = true };

        grid.GridStyle = style;

        Assert.False(style.ShowVerticalGridLines);
    }

    // ── Nullable style options ───────────────────────────────────

    [Fact]
    public void ShowHorizontalGridLines_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { ShowHorizontalGridLines = false };

        Assert.False(grid.GridStyle.ShowHorizontalGridLines);
    }

    [Fact]
    public void ShowVerticalGridLines_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { ShowVerticalGridLines = false };

        Assert.False(grid.GridStyle.ShowVerticalGridLines);
    }

    [Fact]
    public void AllowRowDragDrop_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { AllowRowDragDrop = true };

        Assert.True(grid.GridStyle.AllowRowDragDrop);
    }

    [Fact]
    public void AllowRowResize_Set_ReachesTheStyle_AndSurvivesAnother()
    {
        var grid = new KumikoDataGrid { AllowRowResize = true };
        Assert.True(grid.GridStyle.AllowRowResize);

        grid.GridStyle = new KumikoStyle();
        Assert.True(grid.GridStyle.AllowRowResize);
    }

    [Fact]
    public void ShowRowDragHandle_Set_ReachesTheStyle()
    {
        var grid = new KumikoDataGrid { ShowRowDragHandle = true };

        Assert.True(grid.GridStyle.ShowRowDragHandle);
    }

    [Fact]
    public void UnsetStyleOptions_LeaveTheStyleDefaultsAlone()
    {
        var baseline = new KumikoStyle();
        var grid = new KumikoDataGrid();

        Assert.Equal(baseline.ShowHorizontalGridLines, grid.GridStyle.ShowHorizontalGridLines);
        Assert.Equal(baseline.ShowVerticalGridLines, grid.GridStyle.ShowVerticalGridLines);
        Assert.Equal(baseline.AllowRowDragDrop, grid.GridStyle.AllowRowDragDrop);
        Assert.Equal(baseline.ShowRowDragHandle, grid.GridStyle.ShowRowDragHandle);
        Assert.Equal(baseline.AlternateRowBackground, grid.GridStyle.AlternateRowBackground);
    }

    [Fact]
    public void AlternateRowBackground_Set_ConvertsTheColorAndTurnsShadingOn()
    {
        var grid = new KumikoDataGrid { AlternateRowBackground = Color.FromRgba(255, 0, 128, 255) };

        Assert.True(grid.GridStyle.AlternateRowBackground);
        Assert.Equal(new KumikoColor(255, 0, 128, 255), grid.GridStyle.AlternateRowColor);
    }

    // ── Selection ────────────────────────────────────────────────

    [Theory]
    [InlineData(KumikoSelectionMode.None)]
    [InlineData(KumikoSelectionMode.Single)]
    [InlineData(KumikoSelectionMode.Multiple)]
    [InlineData(KumikoSelectionMode.Extended)]
    public void GridSelectionMode_Set_ReachesTheSelectionModel(KumikoSelectionMode mode)
    {
        var grid = new KumikoDataGrid { GridSelectionMode = KumikoSelectionMode.Single };

        grid.GridSelectionMode = mode;

        Assert.Equal(mode, grid.Selection.Mode);
    }

    [Fact]
    public void ClearSelectionOnEmptyAreaTap_Set_ReachesTheSelectionModel()
    {
        var grid = new KumikoDataGrid { ClearSelectionOnEmptyAreaTap = false };

        Assert.False(grid.Selection.ClearSelectionOnEmptyAreaTap);
    }

    // ── Data source ──────────────────────────────────────────────

    // ── Grid-wide search (#317) ─────────────────────────────────

    private static KumikoDataGrid SearchGrid()
    {
        // No screen reader in the portable MAUI assembly the tests run against
        var grid = new KumikoDataGrid { ItemsSource = People(12), AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", ColumnType = KumikoColumnType.Numeric });
        return grid;
    }

    [Fact]
    public void SearchProperties_ReachTheDataSourceAndTheInputController()
    {
        var grid = SearchGrid();
        Assert.Equal(string.Empty, grid.SearchText);
        Assert.False(grid.SearchFiltersRows);
        Assert.False(grid.AllowSearchPanel);

        grid.SearchText = "P1";
        grid.SearchFiltersRows = true;
        grid.AllowSearchPanel = true;

        Assert.Equal("P1", grid.DataSource.SearchText);
        Assert.True(grid.DataSource.SearchFiltersRows);
        Assert.True(grid.InputController.AllowSearchPanel);
        Assert.Equal(3, grid.DataSource.RowCount); // P1, P10, P11
        Assert.Equal(3, grid.SearchMatchCount);
    }

    [Fact]
    public void SearchText_FollowsTheDataSource_AndSearchChangedIsRaised()
    {
        var grid = SearchGrid();
        int changes = 0;
        grid.SearchChanged += (_, _) => changes++;

        grid.DataSource.SearchText = "P3";

        Assert.Equal("P3", grid.SearchText);
        Assert.Equal(1, changes);
    }

    // ── Filter expression (#408) ─────────────────────────────────

    [Fact]
    public void FilterExpression_ReachesTheDataSource_AndHoldsItsReadOnlyCopy()
    {
        var grid = SearchGrid();
        int changes = 0;
        grid.FilterExpressionChanged += (_, _) => changes++;
        var expression = KumikoFilterExpression.Or(
            KumikoFilterExpression.Where("Name", new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "P2" }),
            KumikoFilterExpression.Where("Age", new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 30d }));

        grid.FilterExpression = expression;

        Assert.Same(grid.DataSource.FilterExpression, grid.FilterExpression);
        Assert.True(grid.FilterExpression!.IsReadOnly);
        Assert.Equal(1, changes);
        Assert.Equal(2, grid.DataSource.RowCount); // P2 and P11 (age 31)

        grid.FilterExpression = null;
        Assert.Null(grid.DataSource.FilterExpression);
        Assert.Equal(12, grid.DataSource.RowCount);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void FilterExpression_FollowsTheDataSource()
    {
        var grid = SearchGrid();
        grid.DataSource.SetFilterExpression(
            KumikoFilterExpression.Where("Name", new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "P1" }));
        Assert.Same(grid.DataSource.FilterExpression, grid.FilterExpression);

        grid.DataSource.ClearAllFilters();

        Assert.Null(grid.FilterExpression);
    }

    [Fact]
    public void FindNext_And_FindPrevious_MoveTheCurrentCellBetweenMatches()
    {
        var grid = SearchGrid();
        grid.SearchText = "1"; // P1 and Age 21, then P10, P11 and Age 31

        Assert.True(grid.FindNext());
        Assert.Equal(new CellPosition(1, 0), grid.Selection.CurrentCell);
        Assert.True(grid.FindNext());
        Assert.Equal(new CellPosition(1, 1), grid.Selection.CurrentCell);
        Assert.True(grid.FindPrevious());
        Assert.Equal(new CellPosition(1, 0), grid.Selection.CurrentCell);
    }

    [Fact]
    public void ShowSearchPanel_OpensIt_AndCloseSearchPanelClearsTheSearch()
    {
        var grid = SearchGrid();
        grid.SearchText = "P1";

        grid.ShowSearchPanel();
        Assert.True(grid.InputController.IsSearchPanelOpen);
        Assert.NotNull(grid.InputController.ActiveTextInput);

        grid.CloseSearchPanel();
        Assert.False(grid.InputController.IsSearchPanelOpen);
        Assert.Equal(string.Empty, grid.SearchText);
    }

    [Fact]
    public void CtrlF_OpensThePanel_OnlyWhenAllowed()
    {
        var grid = SearchGrid();
        var key = new KumikoKeyEventArgs { Key = KumikoKey.F, Modifiers = InputModifiers.Control };
        grid.InputController.HandleKey(key, new ScrollState { ViewportWidth = 600, ViewportHeight = 400 }, grid.Selection,
            grid.GridStyle, grid.DataSource);
        Assert.False(key.Handled);

        grid.AllowSearchPanel = true;
        key = new KumikoKeyEventArgs { Key = KumikoKey.F, Modifiers = InputModifiers.Control };
        grid.InputController.HandleKey(key, new ScrollState { ViewportWidth = 600, ViewportHeight = 400 }, grid.Selection,
            grid.GridStyle, grid.DataSource);
        Assert.True(key.Handled);
        Assert.True(grid.InputController.IsSearchPanelOpen);
    }

    [Fact]
    public void FrozenRowCount_Set_ReachesTheDataSource()
    {
        var grid = new KumikoDataGrid { FrozenRowCount = 3 };

        Assert.Equal(3, grid.DataSource.FrozenRowCount);
    }

    [Fact]
    public void ItemsSource_Set_LoadsTheRowsIntoTheDataSource()
    {
        var grid = new KumikoDataGrid { ItemsSource = People(4) };

        Assert.Equal(4, grid.DataSource.RowCount);
    }

    [Fact]
    public void ItemsSource_Null_ClearsTheRows()
    {
        var grid = new KumikoDataGrid { ItemsSource = People(4) };

        grid.ItemsSource = null;

        Assert.Equal(0, grid.DataSource.RowCount);
    }

    [Fact]
    public void ItemsSource_ObservableCollection_FollowsAdditions()
    {
        var items = People(2);
        var grid = new KumikoDataGrid { ItemsSource = items };

        items.Add(new Person("New", 40));

        Assert.Equal(3, grid.DataSource.RowCount);
    }

    [Fact]
    public void ItemsSource_Replaced_StopsFollowingTheOldCollection()
    {
        var old = People(2);
        var grid = new KumikoDataGrid { ItemsSource = old };
        grid.ItemsSource = People(5);

        old.Add(new Person("Late", 99));

        Assert.Equal(5, grid.DataSource.RowCount);
    }

    // ── Columns and summary rows ─────────────────────────────────

    [Fact]
    public void Columns_DefaultsToAnEmptyCollection()
    {
        var grid = new KumikoDataGrid();

        Assert.NotNull(grid.Columns);
        Assert.Empty(grid.Columns);
        Assert.Empty(grid.DataSource.Columns);
    }

    [Fact]
    public void Columns_AddAndRemove_AreMirroredInTheDataSource()
    {
        var grid = new KumikoDataGrid();
        var name = new KumikoColumn { Header = "Name", PropertyName = "Name" };

        grid.Columns.Add(name);
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age" });
        Assert.Equal(2, grid.DataSource.Columns.Count);

        grid.Columns.Remove(name);
        Assert.Single(grid.DataSource.Columns);
        Assert.Equal("Age", grid.DataSource.Columns[0].Header);
    }

    [Fact]
    public void Columns_ReplacedCollection_IsMirroredAndTheOldOneIsDetached()
    {
        var grid = new KumikoDataGrid();
        var old = grid.Columns;
        var replacement = new ObservableCollection<KumikoColumn> { new() { Header = "A", PropertyName = "Name" } };

        grid.Columns = replacement;
        old.Add(new KumikoColumn { Header = "Stale", PropertyName = "Age" });

        Assert.Single(grid.DataSource.Columns);
        Assert.Equal("A", grid.DataSource.Columns[0].Header);
    }

    [Fact]
    public void Columns_Null_IsCoercedToAnEmptyCollection()
    {
        var grid = new KumikoDataGrid();
        grid.Columns.Add(new KumikoColumn { Header = "A", PropertyName = "Name" });

        grid.Columns = null!;

        Assert.NotNull(grid.Columns);
        Assert.Empty(grid.DataSource.Columns);
    }

    // ── Column order and saved layouts ───────────────────────────

    private static KumikoDataGrid GridWithColumns(out KumikoColumn name, out KumikoColumn age)
    {
        // No announcements: the screen reader is not implemented on the plain net10.0 test host.
        var grid = new KumikoDataGrid { ItemsSource = People(5), AnnounceChanges = false };
        name = new KumikoColumn { Header = "Name", PropertyName = "Name" };
        age = new KumikoColumn { Header = "Age", PropertyName = "Age" };
        grid.Columns.Add(name);
        grid.Columns.Add(age);
        return grid;
    }

    [Fact]
    public void ColumnMovedInTheDataSource_IsMovedInColumns_AndSurvivesALaterColumnChange()
    {
        var grid = GridWithColumns(out var name, out var age);

        grid.DataSource.ReorderColumn(0, 1); // what a header drag does
        Assert.Equal(new[] { age, name }, grid.Columns);

        grid.DataSource.SetDisplayIndex(age, 1);
        Assert.Equal(new[] { name, age }, grid.Columns);

        grid.DataSource.ReorderColumn(0, 1);
        var extra = new KumikoColumn { Header = "Extra", PropertyName = "Name", Key = "extra" };
        grid.Columns.Add(extra); // copies Columns into the source: the moved order must not be undone
        Assert.Equal(new[] { age, name, extra }, grid.DataSource.Columns);
    }

    [Fact]
    public void HeaderDrag_MovesTheColumn_ThenRaisesColumnReordered()
    {
        var grid = GridWithColumns(out var name, out var age); // 120 px each, in a 400 px viewport
        var scroll = new ScrollState { ViewportWidth = 400, ViewportHeight = 300 };
        var seen = new List<(object? Sender, int NewIndex, KumikoColumn[] Columns)>();
        grid.ColumnReordered += (sender, e) => seen.Add((sender, e.NewIndex, grid.Columns.ToArray()));

        foreach (var (action, x) in new[] { (InputAction.Pressed, 60f), (InputAction.Moved, 80f), (InputAction.Released, 200f) })
        {
            grid.InputController.HandlePointer(
                new KumikoPointerEventArgs { Action = action, X = x, Y = 20 },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        }

        var e = Assert.Single(seen);
        Assert.Same(grid, e.Sender);
        Assert.Equal(1, e.NewIndex);
        Assert.Equal(new[] { age, name }, e.Columns); // already moved when the event is raised
        Assert.Equal(new[] { age, name }, grid.DataSource.Columns);
    }

    [Fact]
    public void GroupDescriptions_FollowAGroupRemovedFromTheSource_AsTheGroupPanelChipDoes()
    {
        var grid = GridWithColumns(out _, out _);
        var name = new GroupDescription("Name");
        var age = new GroupDescription("Age");
        grid.GroupDescriptions.Add(name);
        grid.GroupDescriptions.Add(age);
        int changes = 0;
        grid.GroupDescriptions.CollectionChanged += (_, _) => changes++;

        grid.DataSource.RemoveGroupDescription("Name"); // what KumikoInputController.ApplyChipTap calls

        Assert.Equal(new[] { age }, grid.GroupDescriptions);
        Assert.Equal(new[] { age }, grid.DataSource.GroupDescriptions);
        Assert.True(changes > 0);

        // A later change from the view model must not bring the removed group back
        grid.GroupDescriptions.Add(new GroupDescription("Name2"));
        Assert.Equal(new[] { "Age", "Name2" }, grid.DataSource.GroupDescriptions.Select(g => g.PropertyName));
    }

    [Fact]
    public void GroupDescriptions_ChangedByTheCollection_DoNotBounceBackThroughTheSource()
    {
        var grid = GridWithColumns(out _, out _);
        int changes = 0;
        grid.GroupDescriptions.CollectionChanged += (_, _) => changes++;

        grid.GroupDescriptions.Add(new GroupDescription("Name"));
        grid.GroupDescriptions.Add(new GroupDescription("Age"));

        Assert.Equal(2, changes);
        Assert.Equal(new[] { "Name", "Age" }, grid.DataSource.GroupDescriptions.Select(g => g.PropertyName));
    }

    [Fact]
    public void ApplyLayoutState_RestoresTheLayout_AndMirrorsGroupDescriptions()
    {
        var grid = GridWithColumns(out var name, out var age);
        grid.DataSource.ReorderColumn(0, 1);
        age.Width = 140;
        grid.DataSource.SetSort(name, KumikoSortDirection.Descending);
        grid.GroupDescriptions.Add(new GroupDescription("Age"));
        string json = grid.GetLayoutState().ToJson();

        var restored = GridWithColumns(out var name2, out var age2);
        restored.ApplyLayoutState(KumikoLayoutState.FromJson(json));

        Assert.Equal(new[] { age2, name2 }, restored.Columns);
        Assert.Equal(new[] { age2, name2 }, restored.DataSource.Columns);
        Assert.Equal(140, age2.Width);
        Assert.Equal(KumikoSortDirection.Descending, name2.SortDirection);
        var group = Assert.Single(restored.GroupDescriptions);
        Assert.Equal("Age", group.PropertyName);
        Assert.Same(group, Assert.Single(restored.DataSource.GroupDescriptions));
        Assert.Equal(json, restored.GetLayoutState().ToJson());
    }

    [Fact]
    public void ApplyLayoutState_WithParts_RestoresExpansionSelectionScrollAndSummaries()
    {
        var options = new KumikoLayoutCaptureOptions
        {
            Parts = KumikoLayoutParts.All,
            ItemKeySelector = item => ((Person)item).Name,
        };
        var grid = GridWithColumns(out _, out _);
        grid.GroupDescriptions.Add(new GroupDescription("Age"));
        grid.DataSource.ToggleGroupExpansion(2); // the second group is collapsed (row 0 and 2 are headers)
        grid.TableSummaryRows.Add(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        grid.Selection.SetSelectedItems(new[] { grid.DataSource.GetItem(1) });
        string json = grid.GetLayoutState(options).ToJson();

        var restored = GridWithColumns(out _, out _);
        restored.ApplyLayoutState(KumikoLayoutState.FromJson(json), options);

        Assert.Single(restored.GroupDescriptions);
        var headers = Enumerable.Range(0, restored.DataSource.RowCount)
            .Select(restored.DataSource.GetGroupHeaderInfo).Where(info => info != null).ToList();
        Assert.Contains(headers, info => !info!.IsExpanded);
        Assert.Single(restored.TableSummaryRows);                  // the bound collection follows the source
        Assert.Single(restored.DataSource.TableSummaryRows);
        Assert.Equal("P0", ((Person)Assert.Single(restored.Selection.SelectedItems)).Name);

        // A later change of the bound collection does not bring the old rows back
        restored.TableSummaryRows.Clear();
        Assert.Empty(restored.DataSource.TableSummaryRows);
    }

    [Fact]
    public void ApplyLayoutState_WithoutOptions_LeavesTheNewPartsAlone()
    {
        var options = new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All, ItemKeySelector = item => ((Person)item).Name };
        var grid = GridWithColumns(out _, out _);
        grid.TableSummaryRows.Add(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        var state = grid.GetLayoutState(options);

        var other = GridWithColumns(out _, out _);
        other.ApplyLayoutState(state);

        Assert.Empty(other.TableSummaryRows);
        Assert.Equal(KumikoLayoutState.LatestVersion, grid.GetLayoutState().Version);
        Assert.Null(grid.GetLayoutState().TableSummaryRows);
    }

    [Fact]
    public void TableSummaryRows_AddAndRemove_AreMirroredInTheDataSource()
    {
        var grid = new KumikoDataGrid();
        var summary = new TableSummaryRow { Name = "Totals" };

        grid.TableSummaryRows.Add(summary);
        Assert.Single(grid.DataSource.TableSummaryRows);

        grid.TableSummaryRows.Remove(summary);
        Assert.Empty(grid.DataSource.TableSummaryRows);
    }

    [Fact]
    public void TableSummaryRows_Null_ClearsTheDataSourceRows()
    {
        var grid = new KumikoDataGrid();
        grid.TableSummaryRows.Add(new TableSummaryRow { Name = "Totals" });

        grid.TableSummaryRows = null!;

        Assert.NotNull(grid.TableSummaryRows);
        Assert.Empty(grid.DataSource.TableSummaryRows);
    }

    // ── Editing ──────────────────────────────────────────────────

    [Fact]
    public void EditTriggers_Set_ReachesTheEditSession()
    {
        var grid = new KumikoDataGrid { EditTriggers = EditTrigger.SingleTap | EditTrigger.F2Key };

        Assert.Equal(EditTrigger.SingleTap | EditTrigger.F2Key, grid.EditSession.EditTriggers);
    }

    [Fact]
    public void EditTextSelectionMode_Set_ReachesTheEditSession()
    {
        var grid = new KumikoDataGrid { EditTextSelectionMode = EditTextSelectionMode.CursorAtEnd };

        Assert.Equal(EditTextSelectionMode.CursorAtEnd, grid.EditSession.TextSelectionMode);
    }

    [Fact]
    public void DismissKeyboardOnEnter_Set_ReachesTheEditSession()
    {
        var grid = new KumikoDataGrid { DismissKeyboardOnEnter = false };

        Assert.False(grid.EditSession.DismissKeyboardOnEnter);
    }

    [Fact]
    public void CellValidator_SetAndCleared_ReachesTheEditSession()
    {
        var grid = new KumikoDataGrid();
        Func<int, int, object?, CellValidationResult> validator = (_, _, _) => CellValidationResult.Valid;

        grid.CellValidator = validator;
        Assert.Same(validator, grid.EditSession.CellValidator);

        grid.CellValidator = null;
        Assert.Null(grid.EditSession.CellValidator);
    }

    [Fact]
    public void AnnotationValidation_DefaultsToOff_AndReachesTheEditSession()
    {
        var grid = new KumikoDataGrid();
        Assert.Equal(KumikoAnnotationValidation.Off, grid.AnnotationValidation);
        Assert.Equal(KumikoAnnotationValidation.Off, grid.EditSession.AnnotationValidation);

        grid.AnnotationValidation = KumikoAnnotationValidation.On;
        Assert.Equal(KumikoAnnotationValidation.On, grid.EditSession.AnnotationValidation);

        grid.AnnotationValidation = KumikoAnnotationValidation.Off;
        Assert.Equal(KumikoAnnotationValidation.Off, grid.EditSession.AnnotationValidation);
    }

    // ── Scrolling ────────────────────────────────────────────────

    [Fact]
    public void ScrollSettings_Set_ReachesTheInputController()
    {
        var grid = new KumikoDataGrid();
        var settings = new ScrollSettings();

        grid.ScrollSettings = settings;

        Assert.Same(settings, grid.InputController.ScrollSettings);
    }

    // ── Content ──────────────────────────────────────────────────

    [Fact]
    public void Content_Replaced_Throws()
    {
        var grid = new KumikoDataGrid();

        // The handler also tries to restore the grid's own content before throwing; the outer SetValue then
        // overwrites that restore, so the replaced content is deliberately not asserted here.
        Assert.Throws<InvalidOperationException>(() => grid.Content = new Microsoft.Maui.Controls.Label());
    }
}
