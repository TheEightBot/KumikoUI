using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Components;

/// <summary>
/// Predefined filters (#409): the evaluation (OR among the checked ones, AND with values and conditions, the condition
/// and predicate forms, unknown names), the glyph state, background builds, the toggles in the popup (mouse and
/// keyboard, OK, Cancel, Clear) and the layout round trip.
/// </summary>
public class DrawnFilterPopupPredefinedTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public double Salary { get; set; }
    }

    private static KumikoColumn[] Columns(bool predefined = true)
    {
        var name = new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 150 };
        var salary = new KumikoColumn { Header = "Salary", PropertyName = "Salary", Width = 150, ColumnType = KumikoColumnType.Numeric };
        if (predefined)
        {
            salary.PredefinedFilters.Add(new KumikoPredefinedFilter
            {
                Name = "high", Text = "Over 100K",
                Condition = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = "100000" },
            });
            salary.PredefinedFilters.Add(new KumikoPredefinedFilter
            {
                Name = "low", Text = "Under 20K",
                Predicate = v => v is double d && d < 20_000,
            });
            salary.PredefinedFilters.Add(new KumikoPredefinedFilter
            {
                Name = "evenK", Text = "Round thousands",
                Condition = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 0 },
                Predicate = v => v is double d && d % 1000 == 0,
            });
        }
        return new[] { name, salary };
    }

    private static List<Row> Rows() => new()
    {
        new() { Name = "A", Salary = 150_000 },
        new() { Name = "B", Salary = 50_000 },
        new() { Name = "C", Salary = 10_000 },
        new() { Name = "D", Salary = 120_500 },
        new() { Name = "E", Salary = 1_234 },
    };

    private static KumikoSource Create(out KumikoColumn[] columns, bool predefined = true)
    {
        columns = Columns(predefined);
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(columns);
        source.SetItems(Rows());
        return source;
    }

    private static FilterDescription Names(KumikoColumn column, params string[] names) =>
        new(column) { PredefinedFilterNames = new HashSet<string>(names) };

    private static List<string> VisibleNames(KumikoSource source) =>
        Enumerable.Range(0, source.RowCount).Select(r => ((Row)source.GetItem(r)).Name).ToList();

    // ── Evaluation ───────────────────────────────────────────────

    [Fact]
    public void CheckedFilters_AreOrCombined()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "high", "low"));
        Assert.Equal(new[] { "A", "C", "D", "E" }, VisibleNames(source));
    }

    [Fact]
    public void ConditionForm_ReadsAXamlTextValueAsANumber()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "high"));
        Assert.Equal(new[] { "A", "D" }, VisibleNames(source));
    }

    [Fact]
    public void ConditionAndPredicate_BothMustPass()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "evenK"));
        Assert.Equal(new[] { "A", "B", "C" }, VisibleNames(source));
    }

    [Fact]
    public void PredefinedFilters_AndTheValueListAndConditions_AreAnded()
    {
        var source = Create(out var columns);
        var filter = Names(columns[1], "high", "low");
        filter.SelectedValues = new HashSet<string> { source.GetCellDisplayText(0, columns[1])!, source.GetCellDisplayText(2, columns[1])! };
        source.SetColumnFilter(columns[1], filter);
        Assert.Equal(new[] { "A", "C" }, VisibleNames(source));

        filter = Names(columns[1], "high", "low");
        filter.Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 140_000.0 };
        source.SetColumnFilter(columns[1], filter);
        Assert.Equal(new[] { "C", "D", "E" }, VisibleNames(source));
    }

    [Fact]
    public void UnknownNames_AreIgnored_AndDoNotMakeTheFilterActive()
    {
        var source = Create(out var columns);
        var filter = Names(columns[1], "gone");
        Assert.False(filter.IsActive);
        source.SetColumnFilter(columns[1], filter);
        Assert.Equal(5, source.RowCount);

        filter = Names(columns[1], "gone", "high");
        Assert.True(filter.IsActive);
        source.SetColumnFilter(columns[1], filter);
        Assert.Equal(new[] { "A", "D" }, VisibleNames(source));
    }

    [Fact]
    public void IsActive_FollowsTheCheckedNames()
    {
        var source = Create(out var columns);
        Assert.False(new FilterDescription(columns[1]).IsActive);
        Assert.False(Names(columns[1]).IsActive);
        Assert.True(Names(columns[1], "low").IsActive);
        Assert.Empty(source.ActiveFilters);
        source.SetColumnFilter(columns[1], Names(columns[1], "low"));
        Assert.Single(source.ActiveFilters);
    }

    [Fact]
    public void Evaluate_PublicOverload_HonorsPredefinedFilters()
    {
        Create(out var columns);
        var filter = Names(columns[1], "low");
        Assert.True(filter.Evaluate(10_000.0, "10,000"));
        Assert.False(filter.Evaluate(50_000.0, "50,000"));
    }

    // ── Background builds ────────────────────────────────────────

    [Fact]
    public async Task BackgroundBuild_AgreesWithTheSynchronousOne_AndNeverReadsTheLiveDefinitions()
    {
        var rows = Enumerable.Range(0, 3000).Select(i => new Row { Name = $"R{i}", Salary = i * 100.0 }).ToList();
        var columns = Columns();
        var sync = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        sync.SetColumns(columns);
        sync.SetItems(rows);
        sync.SetColumnFilter(columns[1], Names(columns[1], "high", "low"));
        var expected = Enumerable.Range(0, sync.RowCount).Select(r => ((Row)sync.GetItem(r)).Name).ToList();
        Assert.Equal(200 + 1999, expected.Count);

        using var ui = new TestUiThread();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var (background, bgColumns) = ui.Invoke(() =>
        {
            var cols = Columns();
            // The first row evaluation of "low" parks the worker mid-build
            var low = cols[1].PredefinedFilters.First(f => f.Name == "low");
            var inner = low.Predicate!;
            low.Predicate = v => { entered.Set(); release.Wait(TimeSpan.FromSeconds(60)); return inner(v); };
            var s = new KumikoSource { Culture = CultureInfo.InvariantCulture };
            s.SetColumns(cols);
            s.SetItems(rows);
            s.BackgroundRebuildThreshold = 1000;
            s.SetColumnFilter(cols[1], Names(cols[1], "high", "low"));
            return (s, cols);
        });
        Assert.True(await Task.Run(() => entered.Wait(TimeSpan.FromSeconds(60))));

        // The build is running: change the live definitions; it must not see the change
        ui.Invoke(() =>
        {
            var high = bgColumns[1].PredefinedFilters.First(f => f.Name == "high");
            high.Condition!.Value = "0";
            bgColumns[1].PredefinedFilters.Remove(bgColumns[1].PredefinedFilters.First(f => f.Name == "low"));
            return 0;
        });
        release.Set();
        await ui.Invoke(background.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));

        var actual = ui.Invoke(() => Enumerable.Range(0, background.RowCount).Select(r => ((Row)background.GetItem(r)).Name).ToList());
        Assert.Equal(expected, actual);
    }

    // ── Layout state ─────────────────────────────────────────────

    [Fact]
    public void LayoutState_RoundTrips_CheckedNamesAndIgnoresUnknownOnes()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "low", "high", "gone"));

        var json = KumikoLayoutState.Capture(source).ToJson();
        Assert.Contains("\"predefinedFilters\"", json);

        var other = Create(out var otherColumns, predefined: false);
        otherColumns[1].PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "low", Text = "Low", Predicate = v => v is double d && d < 20_000 });
        KumikoLayoutState.FromJson(json).ApplyTo(other);

        var restored = otherColumns[1].ActiveFilter!;
        Assert.Equal(new[] { "gone", "high", "low" }, restored.PredefinedFilterNames!.OrderBy(n => n));
        Assert.Equal(new[] { "C", "E" }, VisibleNames(other)); // "high" and "gone" are not defined here
    }

    [Fact]
    public void LayoutState_WithoutPredefinedFilters_SavesNothingForThem()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], new FilterDescription(columns[1])
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 1.0 },
        });
        Assert.DoesNotContain("predefinedFilters", KumikoLayoutState.Capture(source).ToJson());
    }

    // ── The popup ────────────────────────────────────────────────

    private static (DrawnFilterPopup Popup, PopupManager Manager) Open(KumikoSource source, KumikoColumn column)
    {
        var popup = new DrawnFilterPopup(column, source);
        var manager = new PopupManager();
        manager.Show(popup, new KumikoRect(0, 0, 150, 0));
        var focus = new DrawnFocusManager();
        focus.Register(popup);
        focus.SetFocus(popup);
        popup.OnDraw(new RecordingDrawingContext());
        return (popup, manager);
    }

    // The first toggle row's center: 6 padding, 28 sort row, 4 + 1 + 4 separator, then the 26 + 4 mode switch of a
    // column with condition filters.
    private static float RowY(DrawnFilterPopup popup, int row) => popup.Bounds.Y + 6 + 28 + 9 + 30 + row * 24f + 12;

    private static void Tap(PopupManager manager, float x, float y)
    {
        manager.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = InputAction.Pressed });
        manager.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = InputAction.Released });
    }

    private static void Key(DrawnFilterPopup popup, KumikoKey key, char? character = null) =>
        popup.OnKeyDown(new KumikoKeyEventArgs { Key = key, Character = character });

    private static List<string> Draw(DrawnFilterPopup popup)
    {
        var ctx = new RecordingDrawingContext();
        popup.OnDraw(ctx);
        return ctx.Texts.Select(t => t.Text!).ToList();
    }

    [Fact]
    public void Popup_ShowsTheToggles_OnlyWhenTheColumnDefinesFilters()
    {
        var source = Create(out var columns);
        var (popup, _) = Open(source, columns[1]);
        Assert.Equal(new[] { "Over 100K", "Under 20K", "Round thousands" }, popup.PredefinedFilterTexts);
        Assert.Contains("Over 100K", Draw(popup));

        var (plain, _) = Open(source, columns[0]);
        Assert.Empty(plain.PredefinedFilterTexts);
        Assert.DoesNotContain("Over 100K", Draw(plain));
    }

    [Fact]
    public void Popup_WithoutPredefinedFilters_KeepsItsHeight()
    {
        var source = Create(out var columns);
        var (withToggles, _) = Open(source, columns[1]);
        columns[1].PredefinedFilters.Clear();
        var (without, _) = Open(source, columns[1]);
        Assert.Equal(3 * 24 + 9, withToggles.Bounds.Height - without.Bounds.Height);
    }

    [Fact]
    public void Popup_OpensWithTheAppliedNamesChecked()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "low"));
        var (popup, _) = Open(source, columns[1]);
        Assert.Equal(new[] { "low" }, popup.CheckedPredefinedFilters);
    }

    [Fact]
    public void Tapping_TogglesARow_AndOkApplies()
    {
        var source = Create(out var columns);
        var (popup, manager) = Open(source, columns[1]);
        float x = popup.Bounds.X + 60;

        Tap(manager, x, RowY(popup, 0));
        Tap(manager, x, RowY(popup, 1));
        Assert.Equal(new[] { "high", "low" }, popup.CheckedPredefinedFilters);
        Assert.Equal(5, source.RowCount); // pending until OK

        Tap(manager, x, RowY(popup, 1));
        Assert.Equal(new[] { "high" }, popup.CheckedPredefinedFilters);

        Key(popup, KumikoKey.Enter);
        Assert.Equal(new[] { "high" }, columns[1].ActiveFilter!.PredefinedFilterNames);
        Assert.Null(columns[1].ActiveFilter!.SelectedValues);
        Assert.Equal(new[] { "A", "D" }, VisibleNames(source));
    }

    [Fact]
    public void Cancel_DiscardsThePendingToggles()
    {
        var source = Create(out var columns);
        var (popup, manager) = Open(source, columns[1]);
        Tap(manager, popup.Bounds.X + 60, RowY(popup, 0));
        bool cancelled = false;
        popup.FilterCancelled += (_, _) => cancelled = true;

        Key(popup, KumikoKey.Escape);

        Assert.True(cancelled);
        Assert.Null(columns[1].ActiveFilter);
        Assert.Equal(5, source.RowCount);
    }

    [Fact]
    public void Clear_UnchecksEverything_AndRemovesTheFilter()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "low", "high"));
        var (popup, _) = Open(source, columns[1]);
        Assert.Equal(2, popup.CheckedPredefinedFilters.Count);

        // Tab from the search box: OK, Cancel, Clear
        for (int i = 0; i < 3; i++) Key(popup, KumikoKey.Tab);
        Assert.Equal(DrawnFilterPopup.FocusStop.Clear, popup.CurrentStop);
        Key(popup, KumikoKey.Space);

        Assert.Empty(popup.CheckedPredefinedFilters);
        Assert.Null(columns[1].ActiveFilter);
        Assert.Equal(5, source.RowCount);
    }

    [Fact]
    public void Ok_KeepsTheValueListAndConditions_WithTheToggles()
    {
        var source = Create(out var columns);
        var existing = new FilterDescription(columns[1])
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 140_000.0 },
        };
        source.SetColumnFilter(columns[1], existing);
        var (popup, _) = Open(source, columns[1]);

        popup.SetPredefinedFilterChecked("high", true);
        Key(popup, KumikoKey.Enter);

        var applied = columns[1].ActiveFilter!;
        Assert.NotNull(applied.Condition1);
        Assert.Equal(new[] { "high" }, applied.PredefinedFilterNames);
        Assert.Equal(new[] { "D" }, VisibleNames(source));
    }

    [Fact]
    public void Keyboard_TabReachesTheToggles_UpDownMove_SpaceToggles()
    {
        var source = Create(out var columns);
        var (popup, _) = Open(source, columns[1]);
        Assert.Equal(DrawnFilterPopup.FocusStop.Search, popup.CurrentStop);

        for (int i = 0; i < 4; i++) Key(popup, KumikoKey.Tab); // OK, Cancel, Clear, then wraps to the mode switch
        Assert.Equal(DrawnFilterPopup.FocusStop.ModeSwitch, popup.CurrentStop);
        Key(popup, KumikoKey.Tab);
        Assert.Equal(DrawnFilterPopup.FocusStop.Quick, popup.CurrentStop);

        Key(popup, KumikoKey.Space);
        Assert.Equal(new[] { "high" }, popup.CheckedPredefinedFilters);
        Key(popup, KumikoKey.Down);
        Key(popup, KumikoKey.Down);
        Key(popup, KumikoKey.Down); // stays on the last
        Key(popup, KumikoKey.Character, ' ');
        Assert.Equal(new[] { "high", "evenK" }, popup.CheckedPredefinedFilters);
        Key(popup, KumikoKey.Up);
        Key(popup, KumikoKey.Space);
        Assert.Equal(new[] { "high", "low", "evenK" }, popup.CheckedPredefinedFilters);

        Key(popup, KumikoKey.Tab); // on to the search box
        Assert.Equal(DrawnFilterPopup.FocusStop.Search, popup.CurrentStop);
    }

    [Fact]
    public void Toggles_AreAlsoShownOnTheConditionsPage_AndTypingOnValuesGoesToTheSearch()
    {
        var source = Create(out var columns);
        var (popup, _) = Open(source, columns[1]);
        popup.Mode = KumikoFilterPopupMode.Conditions;
        Assert.Contains("Over 100K", Draw(popup));

        popup.Mode = KumikoFilterPopupMode.Values;
        popup.SetStop(DrawnFilterPopup.FocusStop.Quick, announce: false);
        Key(popup, KumikoKey.Character, 'x');
        Assert.Equal(DrawnFilterPopup.FocusStop.Search, popup.CurrentStop);
        Assert.Equal("x", popup.SearchText);
    }

    [Fact]
    public void ApplyingNothingChecked_WithAllValuesSelected_ClearsTheFilter()
    {
        var source = Create(out var columns);
        source.SetColumnFilter(columns[1], Names(columns[1], "low"));
        var (popup, _) = Open(source, columns[1]);
        popup.SetPredefinedFilterChecked("low", false);
        Key(popup, KumikoKey.Enter);
        Assert.Null(columns[1].ActiveFilter);
    }

    [Fact]
    public void Toggling_AnnouncesTheLabel()
    {
        var source = Create(out var columns);
        var (popup, manager) = Open(source, columns[1]);
        var said = new List<string>();
        popup.AnnouncementRequested += said.Add;
        Tap(manager, popup.Bounds.X + 60, RowY(popup, 2));
        Assert.Contains("Round thousands", said);
    }
}
