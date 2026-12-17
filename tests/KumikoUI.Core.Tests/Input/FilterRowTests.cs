using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// The filter row (#343): off by default, a band under the headers that the drawing, the hit test and the row layout
/// agree on, cells that filter their column as the user types, and its keys and announcements.
/// </summary>
/// <remarks>The grid's header is 40 px and the filter row 36, so its middle is at y 58 and the rows start at 76.</remarks>
public class FilterRowTests
{
    private const float RowY = 58f;

    private static InputGrid NewGrid(int rows = 30, float width = 600f, Action<InputGrid>? configure = null) =>
        new(rows, viewportWidth: width, configure: g =>
        {
            g.Source.Culture = CultureInfo.InvariantCulture;
            g.Style.ShowFilterRow = true;
            g.Input.FilterRowDelay = TimeSpan.Zero;
            configure?.Invoke(g);
        });

    private static void TypeText(InputGrid grid, string text)
    {
        foreach (char c in text) grid.Type(c);
    }

    private static List<string> Announced(InputGrid grid)
    {
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        return said;
    }

    // ── Geometry ─────────────────────────────────────────────────

    [Fact]
    public void TheRow_IsOffByDefault_AndThenNothingMoves()
    {
        var grid = new InputGrid();

        Assert.False(new KumikoStyle().ShowFilterRow);
        Assert.Equal(grid.Style.HeaderHeight, KumikoGridGeometry.Compute(grid.Style, grid.Source).DataAreaTop);
        Assert.Equal(HitRegion.Cell, grid.Hit(10, RowY).Region);
        Assert.DoesNotContain(grid.RenderRecorded().Texts, t => t.Text == "Filter...");
    }

    [Fact]
    public void DrawingHitTestAndCellBounds_AgreeOnTheRowsTop()
    {
        var grid = NewGrid();

        Assert.Equal(76, KumikoGridGeometry.Compute(grid.Style, grid.Source).DataAreaTop);
        Assert.Equal(HitRegion.HeaderCell, grid.Hit(60, 20).Region);
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(60, 41).Region);
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(60, 75).Region);
        Assert.Equal((HitRegion.Cell, 0), (grid.Hit(60, 77).Region, grid.Hit(60, 77).RowIndex));
        var drawn = grid.RenderRecorded().SingleText("N00");
        Assert.InRange(drawn.Rect.Y, 76, 112);
        Assert.Equal(5, grid.RenderRecorded().TextsEqual("Filter...").Count());
    }

    [Fact]
    public void TheGroupPanelAndTopSummaries_StackWithTheRow()
    {
        var grid = NewGrid(configure: g =>
        {
            g.Source.AddGroupDescription(new GroupDescription("City"));
            g.Source.AddTableSummaryRow(new TableSummaryRow
            {
                Position = SummaryPosition.Top,
                Columns = { new SummaryColumnDescription { PropertyName = "Score", SummaryType = SummaryType.Sum } },
            });
        });
        var bands = KumikoGridGeometry.Compute(grid.Style, grid.Source);

        float y = grid.Style.GroupPanelHeight + RowY;
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(60, y).Region);
        Assert.Equal(76 + grid.Style.SummaryRowHeight, bands.DataAreaTop);
        grid.Tap(60, y);
        Assert.InRange(grid.Input.FilterRowEditor!.Bounds.Y, grid.Style.GroupPanelHeight + 40, grid.Style.GroupPanelHeight + 76);
    }

    [Fact]
    public void FrozenPanes_KeepTheirFilterCells_WhileTheRestScrolls()
    {
        var grid = NewGrid(width: 400f, configure: g =>
        {
            g.Name.IsFrozen = true;
            g.Score.IsFrozenRight = true;
        });
        grid.Scroll.OffsetX = 60;
        grid.Render();

        Assert.Same(grid.Name, grid.Hit(60, RowY).Column);
        Assert.Same(grid.Age, grid.Hit(125, RowY).Column);
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(125, RowY).Region); // its operator is under the frozen pane
        Assert.Same(grid.Score, grid.Hit(360, RowY).Column);

        // Whatever the scrolling cells draw is clipped to their pane
        foreach (var op in grid.RenderRecorded().TextsEqual("Filter...").Where(o => o.Rect.X > -60 && o.Visible != null))
            Assert.True(op.Visible!.Value.Width <= 180);
    }

    [Fact]
    public void AnEditorPartlyUnderAFrozenPane_StaysInItsOwnPane_AndHidesWhenScrolledAway()
    {
        var grid = NewGrid(width: 300f, configure: g => g.Name.IsFrozen = true);
        grid.Tap(240, RowY);
        var editor = grid.Input.FilterRowEditor!;

        grid.Scroll.OffsetX = 130; // City (x 200..300) is now at 70..170
        grid.Render();
        Assert.True(editor.IsVisible);
        Assert.Equal(120, editor.Bounds.X);

        grid.Scroll.OffsetX = 200;
        grid.Render();
        Assert.False(editor.IsVisible);

        grid.Scroll.OffsetX = 0;
        grid.Render();
        Assert.True(editor.IsVisible);
        Assert.Same(editor, grid.Input.FilterRowEditor);
    }

    [Fact]
    public void ReorderAndResize_MoveTheFilterCellWithItsColumn()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        var editor = grid.Input.FilterRowEditor!;

        grid.Source.ReorderColumn(0, 1);
        grid.Render();
        Assert.Same(grid.Name, grid.Hit(150, RowY).Column);
        Assert.InRange(editor.Bounds.X, 80, 110);

        float right = editor.Bounds.Right;
        grid.Name.Width = 200;
        grid.Render();
        Assert.Equal(right + 80, editor.Bounds.Right, 1);
    }

    // ── Typing ───────────────────────────────────────────────────

    [Fact]
    public void TypingText_FiltersByTheColumnsDefaultOperator()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        Assert.Same(grid.Input.FilterRowEditor, grid.Input.ActiveTextInput);

        TypeText(grid, "N2");

        var condition = grid.Name.ActiveFilter!.Condition1!;
        Assert.Equal((TextFilterOperator.Contains, (object)"N2"), (condition.TextOperator, condition.Value));
        Assert.Equal(10, grid.Source.RowCount);

        grid.Key(KumikoKey.Enter);
        Assert.Null(grid.Input.FilterRowEditor);
        Assert.Contains(grid.RenderRecorded().Texts, t => t.Text == "N2");
    }

    [Fact]
    public void TheColumnsOwnDefaultOperator_IsUsed()
    {
        var grid = NewGrid(configure: g => g.Name.DefaultTextFilterOperator = TextFilterOperator.EndsWith);
        grid.Tap(60, RowY);
        TypeText(grid, "5");

        Assert.Equal(TextFilterOperator.EndsWith, grid.Name.ActiveFilter!.Condition1!.TextOperator);
        Assert.Equal(3, grid.Source.RowCount);
    }

    [Fact]
    public void ANumberWithAnOperatorPrefix_SetsTheOperator_AndHalfTypedTextChangesNothing()
    {
        var grid = NewGrid();
        grid.Tap(450, RowY);

        TypeText(grid, ">=");
        Assert.Null(grid.Score.ActiveFilter);
        TypeText(grid, " 250");

        var condition = grid.Score.ActiveFilter!.Condition1!;
        Assert.Equal((NumericFilterOperator.GreaterThanOrEqual, (object)250d), (condition.NumericOperator, condition.Value));
        Assert.Equal(5, grid.Source.RowCount);
    }

    [Fact]
    public void ANumber_IsReadInTheGridsCulture()
    {
        var grid = NewGrid(configure: g => g.Source.Culture = new CultureInfo("de-DE"));
        grid.Tap(450, RowY);
        TypeText(grid, "20,0");

        Assert.Equal(20d, grid.Score.ActiveFilter!.Condition1!.Value);
        Assert.Equal(1, grid.Source.RowCount);
    }

    [Fact]
    public void EnterOnTextThatIsNotANumber_KeepsTheEditorOpen_AndSaysWhy()
    {
        var grid = NewGrid();
        grid.Tap(450, RowY);
        TypeText(grid, "2x");
        var said = Announced(grid);

        grid.Key(KumikoKey.Enter);

        Assert.NotNull(grid.Input.FilterRowEditor);
        Assert.Equal(grid.Source.Strings.EnterNumber, grid.Input.FilterRowError);
        Assert.Contains(grid.Source.Strings.EnterNumber, said);
        Assert.Contains(grid.RenderRecorded().Texts, t => t.Text == grid.Source.Strings.EnterNumber);
        Assert.Equal(2d, grid.Score.ActiveFilter!.Condition1!.Value); // the last value that was one

        grid.Key(KumikoKey.Backspace);
        Assert.Null(grid.Input.FilterRowError);
    }

    [Fact]
    public void Escape_PutsBackTheFilterFromBeforeTheEdit()
    {
        var grid = NewGrid();
        var before = new FilterDescription(grid.Name) { Condition1 = new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "N1" } };
        grid.Source.SetColumnFilter(grid.Name, before);
        grid.Tap(60, RowY);
        Assert.Equal("N1", ((DrawnTextBox)grid.Input.FilterRowEditor!).Text);

        grid.Key(KumikoKey.End);
        TypeText(grid, "5");
        Assert.Equal(1, grid.Source.RowCount);
        Assert.Equal(TextFilterOperator.StartsWith, grid.Name.ActiveFilter!.Condition1!.TextOperator);
        grid.Key(KumikoKey.Escape);

        Assert.Same(before, grid.Name.ActiveFilter);
        Assert.Equal(10, grid.Source.RowCount);
        Assert.Null(grid.Input.FilterRowEditor);
        Assert.Same(grid.Name, grid.Input.FilterRowColumn);
    }

    [Fact]
    public void EmptyingTheText_RemovesTheFilter()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        TypeText(grid, "5");
        Assert.NotNull(grid.Name.ActiveFilter);

        grid.Key(KumikoKey.Backspace);

        Assert.Null(grid.Name.ActiveFilter);
        Assert.Equal(30, grid.Source.RowCount);
    }

    [Fact]
    public void ACanceledFilterChange_LeavesTheRowsAsTheyWere()
    {
        var grid = NewGrid();
        grid.Source.FilterChanging += (_, e) => e.Cancel = true;
        var said = Announced(grid);
        grid.Tap(60, RowY);
        TypeText(grid, "5");
        grid.Key(KumikoKey.Enter);

        Assert.Null(grid.Name.ActiveFilter);
        Assert.Equal(30, grid.Source.RowCount);
        Assert.DoesNotContain(said, s => s.Contains("filtered by"));
        Assert.Equal(5, grid.RenderRecorded().TextsEqual("Filter...").Count());
    }

    [Fact]
    public void TextBeingComposed_FiltersToo_AndCancelingItTakesItBack()
    {
        // Soft keyboards compose every word, so waiting for the commit would not filter as the user types
        var grid = NewGrid();
        grid.Tap(60, RowY);
        var input = grid.Input.ActiveTextInput!;

        input.SetComposition("N2", 2);
        Assert.Equal("N2", grid.Name.ActiveFilter!.Condition1!.Value);
        input.CancelComposition();
        Assert.Null(grid.Name.ActiveFilter);

        input.SetComposition("N1", 2);
        grid.Key(KumikoKey.Tab); // commits and applies
        Assert.Equal("N1", grid.Name.ActiveFilter!.Condition1!.Value);
    }

    [Fact]
    public void ASpaceKey_TypesASpace_AndNeverReachesTheRows()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        TypeText(grid, "a");
        grid.Key(KumikoKey.Space); // how Apple platforms send it
        TypeText(grid, "b");
        Assert.Equal("a b", grid.Name.ActiveFilter!.Condition1!.Value);

        grid.Key(KumikoKey.Escape);
        grid.Select(0, 0);
        int selected = grid.Selection.SelectedRows.Count;
        grid.Key(KumikoKey.Space);
        Assert.Same(grid.Name, grid.Input.FilterRowColumn);
        Assert.Equal(selected, grid.Selection.SelectedRows.Count);
    }

    // ── The delay ────────────────────────────────────────────────

    [Fact]
    public void TypingQuickly_OnALargeView_RebuildsItOnce()
    {
        using var ui = new TestUiThread();
        var grid = ui.Invoke(() =>
        {
            var g = NewGrid(rows: 20_000);
            g.Input.FilterRowDelay = TimeSpan.FromMilliseconds(60);
            g.Source.BackgroundRebuildThreshold = 1000;
            g.Tap(60, RowY);
            return g;
        });
        int builds = ui.Invoke(() => grid.Source.BackgroundBuildsStarted);

        ui.Invoke(() => TypeText(grid, "N1234"));
        Assert.Null(ui.Invoke(() => grid.Name.ActiveFilter)); // still waiting

        Assert.True(SpinWait.SpinUntil(() => ui.Invoke(() => grid.Name.ActiveFilter != null && !grid.Source.IsViewUpdatePending), 10_000));
        Assert.Equal(builds + 1, ui.Invoke(() => grid.Source.BackgroundBuildsStarted));
        Assert.Equal("N1234", ui.Invoke(() => grid.Name.ActiveFilter!.Condition1!.Value));
    }

    [Fact]
    public void Enter_FiltersAtOnce_AndTheDelayedFilterDoesNotRunAgain()
    {
        using var ui = new TestUiThread();
        int changes = 0;
        ui.Invoke(() =>
        {
            var grid = NewGrid();
            grid.Input.FilterRowDelay = TimeSpan.FromMilliseconds(30);
            grid.Source.FilterChanged += (_, _) => changes++;
            grid.Tap(60, RowY);
            TypeText(grid, "N2");
            Assert.Null(grid.Name.ActiveFilter);
            grid.Key(KumikoKey.Enter);
            Assert.Equal(10, grid.Source.RowCount);
        });
        Thread.Sleep(120);
        ui.Invoke(() => Assert.Equal(1, changes));
    }

    [Fact]
    public void Escape_DropsTheFilterStillWaiting()
    {
        using var ui = new TestUiThread();
        var grid = ui.Invoke(() =>
        {
            var g = NewGrid();
            g.Input.FilterRowDelay = TimeSpan.FromMilliseconds(30);
            g.Tap(60, RowY);
            TypeText(g, "N2");
            g.Key(KumikoKey.Escape);
            return g;
        });
        Thread.Sleep(120);
        Assert.Null(ui.Invoke(() => grid.Name.ActiveFilter));
    }

    // ── Other column types ───────────────────────────────────────

    [Fact]
    public void ABooleanCell_GoesThroughCheckedUncheckedAndNoFilter()
    {
        var columns = new List<KumikoColumn>();
        var grid = NewGrid(configure: g =>
        {
            var flag = new KumikoColumn { Header = "Even", ColumnType = KumikoColumnType.Boolean, Width = 80, ValueAccessor = o => ((InputGrid.Item)o).Score % 20 == 0 };
            columns.Add(flag);
            g.Source.SetColumns(new[] { flag, g.Name });
        });
        var column = columns[0];
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(5, RowY).Region); // no operator

        grid.Tap(40, RowY);
        Assert.True(FilterRowCells.BooleanFilter(column, grid.Source));
        Assert.Equal(15, grid.Source.RowCount);
        Assert.Null(grid.Input.FilterRowEditor);

        grid.Key(KumikoKey.Space);
        Assert.False(FilterRowCells.BooleanFilter(column, grid.Source));
        grid.Key(KumikoKey.Enter);
        Assert.Null(column.ActiveFilter);
    }

    [Fact]
    public void AChoiceCell_PicksOneOfTheColumnsValues()
    {
        var grid = NewGrid(configure: g =>
        {
            g.City.ColumnType = KumikoColumnType.ComboBox;
            g.City.EditorItems = new[] { "Oslo", "Rome" };
        });
        grid.Tap(240, RowY);
        var combo = Assert.IsType<DrawnComboBox>(grid.Input.FilterRowEditor);
        Assert.True(combo.IsDropdownOpen);

        grid.Key(KumikoKey.Down);
        grid.Key(KumikoKey.Enter);

        Assert.Equal(new[] { "Oslo" }, grid.City.ActiveFilter!.SelectedValues);
        Assert.Equal(15, grid.Source.RowCount);
        Assert.Null(grid.Input.FilterRowEditor);
    }

    private sealed class Event
    {
        public DateTime Day { get; set; }
        public DateTime When { get; set; }
        public TimeOnly At { get; set; }
    }

    private static (InputGrid Grid, KumikoColumn Day, KumikoColumn When, KumikoColumn At) Events()
    {
        var day = new KumikoColumn { Header = "Day", PropertyName = "Day", Width = 150, ColumnType = KumikoColumnType.Date };
        var when = new KumikoColumn { Header = "When", PropertyName = "When", Width = 150, ColumnType = KumikoColumnType.DateTime };
        var at = new KumikoColumn { Header = "At", PropertyName = "At", Width = 150, ColumnType = KumikoColumnType.Time };
        var grid = NewGrid(configure: g =>
        {
            g.Source.Culture = new CultureInfo("en-US");
            g.Source.SetColumns(new[] { day, when, at });
            g.Source.SetItems(Enumerable.Range(0, 10).Select(i => new Event
            {
                Day = new DateTime(2026, 3, 1).AddDays(i), When = new DateTime(2026, 3, 1, 8, 0, 0).AddHours(i), At = new TimeOnly(8 + i, 0),
            }).ToList());
        });
        return (grid, day, when, at);
    }

    [Fact]
    public void ADateCell_OpensACalendar_AndFiltersByTypedDatesOnEnter()
    {
        var (grid, day, _, _) = Events();
        grid.Tap(80, RowY);
        Assert.True(Assert.IsType<DrawnDatePicker>(grid.Input.FilterRowEditor).IsCalendarOpen);
        grid.Key(KumikoKey.Escape); // the calendar
        Assert.NotNull(grid.Input.FilterRowEditor);

        TypeText(grid, "3/4/2026");
        Assert.Null(day.ActiveFilter);
        grid.Key(KumikoKey.Enter);

        Assert.Equal(new DateTime(2026, 3, 4), day.ActiveFilter!.Condition1!.Value);
        Assert.Equal(1, grid.Source.RowCount);
        Assert.Contains(grid.RenderRecorded().Texts, t => t.Text == "3/4/2026");
    }

    [Fact]
    public void DateTimeAndTimeCells_TakeTypedValues_OnEnterOnly()
    {
        var (grid, _, when, at) = Events();
        when.DefaultDateFilterOperator = DateFilterOperator.After;
        grid.Tap(240, RowY);
        TypeText(grid, "3/1/2026 2:00 PM");
        Assert.Null(when.ActiveFilter);
        grid.Key(KumikoKey.Enter);
        Assert.Equal(new DateTime(2026, 3, 1, 14, 0, 0), when.ActiveFilter!.Condition1!.Value);
        Assert.Equal(3, grid.Source.RowCount);

        grid.Source.ClearAllFilters();
        grid.Tap(400, RowY);
        TypeText(grid, "nope");
        grid.Key(KumikoKey.Enter);
        Assert.NotNull(grid.Input.FilterRowError);
        grid.Key(KumikoKey.Escape);
        grid.Key(KumikoKey.Enter);
        TypeText(grid, "9:00 AM");
        grid.Key(KumikoKey.Enter);
        Assert.Equal(1, grid.Source.RowCount);
        Assert.NotNull(at.ActiveFilter);
    }

    [Fact]
    public void ColumnsThatCannotBeFiltered_HaveABlankCell()
    {
        var grid = NewGrid(configure: g =>
        {
            g.Name.AllowFiltering = false;
            g.Age.ShowInFilterRow = false;
            g.City.AllowConditionFilter = false;
            g.Dept.ColumnType = KumikoColumnType.Template;
        });

        Assert.Single(grid.RenderRecorded().TextsEqual("Filter..."));
        foreach (float x in new[] { 60f, 150f, 240f, 340f })
        {
            grid.Tap(x, RowY);
            Assert.Null(grid.Input.FilterRowColumn);
            Assert.Null(grid.Input.FilterRowEditor);
        }

        grid.Input.AllowFiltering = false;
        grid.Renderer.AllowFiltering = false;
        grid.Tap(450, RowY);
        Assert.Null(grid.Input.FilterRowColumn);
        Assert.Empty(grid.RenderRecorded().TextsEqual("Filter..."));
    }

    // ── Filters from elsewhere ───────────────────────────────────

    [Fact]
    public void AFilterTheRowCannotEdit_IsSummarized_AndKeptUntilTheUserTypes()
    {
        var grid = NewGrid();
        var list = new FilterDescription(grid.Name) { SelectedValues = new HashSet<string> { "N01", "N02" } };
        var range = new FilterDescription(grid.Age)
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 20d },
            Condition2 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 24d },
        };
        grid.Source.SetColumnFilter(grid.Name, list);
        grid.Source.SetColumnFilter(grid.Age, range);
        grid.Source.SetColumnFilter(grid.City, new FilterDescription(grid.City) { SelectedValues = new HashSet<string> { "Rome" } });

        var texts = grid.RenderRecorded().Texts.Select(t => t.Text).ToList();
        Assert.Contains("2 values", texts);
        Assert.Contains("Custom filter", texts);

        grid.Tap(60, RowY);
        Assert.Equal("", ((DrawnTextBox)grid.Input.FilterRowEditor!).Text);
        grid.Key(KumikoKey.Enter);
        Assert.Same(list, grid.Name.ActiveFilter);

        grid.Key(KumikoKey.Enter);
        TypeText(grid, "N01");
        Assert.NotNull(grid.Name.ActiveFilter!.Condition1);
        Assert.Null(grid.Name.ActiveFilter.SelectedValues);
        Assert.Same(range, grid.Age.ActiveFilter);
    }

    [Fact]
    public void TheClearButton_AppearsWithTheFilter_AndRemovesOnlyThatOne()
    {
        var grid = NewGrid();
        Assert.Equal(HitRegion.FilterRowCell, grid.Hit(115, RowY).Region);
        grid.Source.SetColumnFilter(grid.Name, new FilterDescription(grid.Name) { Condition1 = new FilterCondition { Value = "N1" } });
        grid.Source.SetColumnFilter(grid.City, new FilterDescription(grid.City) { SelectedValues = new HashSet<string> { "Rome" } });
        Assert.Equal(HitRegion.FilterRowClear, grid.Hit(115, RowY).Region);
        grid.Hover(115, RowY);
        Assert.Equal(KumikoCursor.Hand, grid.Cursors[^1]);

        grid.Tap(115, RowY);

        Assert.Null(grid.Name.ActiveFilter);
        Assert.NotNull(grid.City.ActiveFilter);
    }

    // ── Operators ────────────────────────────────────────────────

    [Fact]
    public void ChangingTheOperator_FiltersAgainWithTheSameValue()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        TypeText(grid, "N1");
        grid.Key(KumikoKey.Enter);

        grid.Tap(8, RowY);
        var menu = Assert.IsType<DrawnMenu>(grid.Input.ActivePopup);
        Assert.True(menu.Items.Single(i => i.Text == grid.Source.Strings.FilterTextContains).IsChecked);
        menu.Items.Single(i => i.Text == grid.Source.Strings.FilterTextNotContains).Action!();

        Assert.Equal(TextFilterOperator.NotContains, grid.Name.ActiveFilter!.Condition1!.TextOperator);
        Assert.Equal("N1", grid.Name.ActiveFilter.Condition1.Value);
        Assert.Equal(20, grid.Source.RowCount);
    }

    [Fact]
    public void AnOperatorWithoutAValue_FiltersAtOnce_AndOneWithAsksForIt()
    {
        var grid = NewGrid();
        grid.Key(KumikoKey.F, InputModifiers.Control | InputModifiers.Shift);
        grid.Key(KumikoKey.Down, InputModifiers.Alt);
        var menu = Assert.IsType<DrawnMenu>(grid.Input.ActivePopup);
        Assert.Equal(0, menu.HighlightedIndex);
        menu.Items.Single(i => i.Text == grid.Source.Strings.FilterTextEmpty).Action!();
        grid.Input.PopupManager.CloseAll();

        Assert.Equal(0, grid.Source.RowCount);
        Assert.Contains(grid.RenderRecorded().Texts, t => t.Text == grid.Source.Strings.FilterTextEmpty);

        grid.Key(KumikoKey.Down, InputModifiers.Alt);
        menu = Assert.IsType<DrawnMenu>(grid.Input.ActivePopup);
        menu.Items.Single(i => i.Text == grid.Source.Strings.FilterTextStartsWith).Action!();
        Assert.Null(grid.Name.ActiveFilter);
        Assert.NotNull(grid.Input.FilterRowEditor);
        grid.Input.PopupManager.CloseAll();
        TypeText(grid, "N0");
        Assert.Equal(TextFilterOperator.StartsWith, grid.Name.ActiveFilter!.Condition1!.TextOperator);
    }

    [Fact]
    public void TheColumnsAllowedOperators_LimitTheMenuAndTheTypedPrefix()
    {
        var grid = NewGrid(configure: g => g.Score.AllowedNumericFilterOperators = new[] { NumericFilterOperator.GreaterThan });
        grid.Tap(408, RowY);
        Assert.Single(((DrawnMenu)grid.Input.ActivePopup!).Items);
        grid.Input.PopupManager.CloseAll();

        grid.Tap(450, RowY);
        TypeText(grid, "<5");
        Assert.Null(grid.Score.ActiveFilter);
        grid.Key(KumikoKey.Enter);
        Assert.NotNull(grid.Input.FilterRowError);
    }

    // ── Keyboard ─────────────────────────────────────────────────

    [Fact]
    public void UpFromTheFirstRow_EntersTheRow_AndDownGoesBack()
    {
        var grid = NewGrid();
        grid.Select(1, 2);
        grid.Key(KumikoKey.Up);
        Assert.Null(grid.Input.FilterRowColumn);

        Assert.True(grid.Key(KumikoKey.Up).Handled);
        Assert.Same(grid.City, grid.Input.FilterRowColumn);
        grid.Key(KumikoKey.Right);
        grid.Key(KumikoKey.Down);

        Assert.Null(grid.Input.FilterRowColumn);
        Assert.Equal(new CellPosition(0, 3), grid.Selection.CurrentCell);
    }

    [Fact]
    public void WithEveryRowFilteredOut_TheRowCanStillBeReached()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        TypeText(grid, "zzz");
        grid.Key(KumikoKey.Down);
        Assert.Equal(0, grid.Source.RowCount);
        Assert.Null(grid.Input.FilterRowColumn);

        grid.Key(KumikoKey.Up);
        Assert.NotNull(grid.Input.FilterRowColumn);
        grid.Key(KumikoKey.Home);
        grid.Key(KumikoKey.Delete);
        Assert.Equal(30, grid.Source.RowCount);
    }

    [Fact]
    public void TheKeys_MoveAcrossTheCells_SkipBlankOnes_AndScrollThemIntoView()
    {
        var grid = NewGrid(width: 300f, configure: g => g.Age.ShowInFilterRow = false);
        Assert.True(grid.Key(KumikoKey.F, InputModifiers.Control | InputModifiers.Shift).Handled);
        Assert.Same(grid.Name, grid.Input.FilterRowColumn);

        grid.Key(KumikoKey.Right);
        Assert.Same(grid.City, grid.Input.FilterRowColumn);
        grid.Key(KumikoKey.End);
        Assert.Same(grid.Score, grid.Input.FilterRowColumn);
        Assert.Equal(200, grid.Scroll.OffsetX);
        grid.Key(KumikoKey.Right);
        Assert.Same(grid.Score, grid.Input.FilterRowColumn);
        grid.Key(KumikoKey.Home);
        Assert.Equal(0, grid.Scroll.OffsetX);
        grid.Key(KumikoKey.Escape);
        Assert.Null(grid.Input.FilterRowColumn);
    }

    [Fact]
    public void Tab_AppliesAndMovesOn_AndLeavesTheGridPastTheLastCell()
    {
        var grid = NewGrid();
        grid.Key(KumikoKey.F, InputModifiers.Meta | InputModifiers.Shift);
        TypeText(grid, "N1"); // typing opens the editor
        Assert.True(grid.Key(KumikoKey.Tab).Handled);
        Assert.Equal("N1", grid.Name.ActiveFilter!.Condition1!.Value);
        Assert.Same(grid.Age, grid.Input.FilterRowColumn);
        Assert.NotNull(grid.Input.FilterRowEditor);

        grid.Key(KumikoKey.Escape);
        grid.Key(KumikoKey.End);
        Assert.False(grid.Input.WouldHandleTab(grid.Selection, grid.Source, false));
        Assert.True(grid.Input.WouldHandleTab(grid.Selection, grid.Source, true));
        Assert.False(grid.Key(KumikoKey.Tab).Handled);
        Assert.Null(grid.Input.FilterRowColumn);
    }

    [Fact]
    public void TurnedOff_TheKeysDoWhatTheyDidBefore()
    {
        var grid = NewGrid(configure: g => g.Style.ShowFilterRow = false);
        grid.Select(0, 0);

        Assert.False(grid.Key(KumikoKey.F, InputModifiers.Control | InputModifiers.Shift).Handled);
        grid.Key(KumikoKey.Up);
        Assert.Null(grid.Input.FilterRowColumn);
        Assert.Equal(new CellPosition(0, 0), grid.Selection.CurrentCell);
    }

    [Fact]
    public void TurningTheRowOff_WhileEditing_GivesTheKeyboardBack()
    {
        var grid = NewGrid();
        grid.Tap(60, RowY);
        grid.Style.ShowFilterRow = false;
        grid.Render();
        grid.Select(0, 0);

        grid.Key(KumikoKey.Down);

        Assert.Null(grid.Input.FilterRowEditor);
        Assert.Null(grid.Input.ActiveTextInput);
        Assert.Equal(1, grid.Selection.CurrentCell.Row);
    }

    // ── With the rest of the grid ────────────────────────────────

    [Fact]
    public void APressOnTheRows_AppliesTheFilter_ButSelectsOnlyWhenTheRowsStayed()
    {
        using var ui = new TestUiThread();
        ui.Invoke(() =>
        {
            var grid = NewGrid();
            grid.Input.FilterRowDelay = TimeSpan.FromMilliseconds(60_000);
            grid.Tap(60, RowY);
            TypeText(grid, "N2");
            grid.Tap(60, 76 + 36 * 2 + 10);

            Assert.Equal(10, grid.Source.RowCount);
            Assert.Null(grid.Input.FilterRowColumn);
            Assert.NotEqual(2, grid.Selection.CurrentCell.Row);

            grid.Tap(60, 76 + 36 * 2 + 10);
            Assert.Equal(2, grid.Selection.CurrentCell.Row);
        });
    }

    [Fact]
    public void ACellEdit_AndTheFilterRow_NeverEditTogether()
    {
        var grid = NewGrid();
        grid.Tap(60, 90, clicks: 2);
        grid.Key(KumikoKey.F2);
        Assert.True(grid.Edit.IsEditing);

        grid.Tap(60, RowY);
        Assert.False(grid.Edit.IsEditing);
        Assert.NotNull(grid.Input.FilterRowEditor);
    }

    [Fact]
    public void FindAndTheFilterRow_PassTheKeyboardBetweenThem()
    {
        var grid = NewGrid(configure: g => g.Input.AllowSearchPanel = true);
        grid.Tap(60, RowY);
        grid.Key(KumikoKey.F, InputModifiers.Control);
        Assert.Null(grid.Input.FilterRowEditor);
        Assert.True(grid.Input.SearchPanel!.IsFocused);

        grid.Tap(60, RowY);
        Assert.False(grid.Input.SearchPanel!.IsFocused);
        Assert.Same(grid.Input.FilterRowEditor, grid.Input.ActiveTextInput);
    }

    [Fact]
    public void DisablingTheGrid_ClosesTheEditorWithoutFiltering()
    {
        var grid = NewGrid();
        grid.Tap(240, RowY);
        grid.Input.IsEnabled = false;

        Assert.Null(grid.Input.FilterRowEditor);
        Assert.Null(grid.Input.FilterRowColumn);
        Assert.Null(grid.City.ActiveFilter);
    }

    [Fact]
    public void HostsHearWhenAnEditorOpensAndCloses()
    {
        var grid = NewGrid();
        var states = new List<bool>();
        int focus = 0;
        grid.Input.FilterRowStateChanged += (_, _) => states.Add(grid.Input.FilterRowEditor != null);
        grid.Input.KeyboardFocusRequested += (_, _) => focus++;

        grid.Tap(60, RowY);
        grid.Key(KumikoKey.Enter);

        Assert.Equal(new[] { true, false }, states);
        Assert.True(focus > 0);
    }

    [Fact]
    public void AutoFit_DoesNotMeasureTheFilterRow()
    {
        var with = NewGrid();
        var without = NewGrid(configure: g => g.Style.ShowFilterRow = false);
        with.Source.SetColumnFilter(with.Age, new FilterDescription(with.Age) { Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 1234567890123d } });

        Assert.Equal(
            new KumikoLayoutEngine().CalculateAutoFitWidth(without.Age, without.Source, new RecordingDrawingContext(), without.Style, 0, 5),
            new KumikoLayoutEngine().CalculateAutoFitWidth(with.Age, with.Source, new RecordingDrawingContext(), with.Style, 0, 5));
    }

    // ── Screen reader ────────────────────────────────────────────

    [Fact]
    public void CellsFiltersAndMenus_AreAnnounced()
    {
        var grid = NewGrid();
        var said = Announced(grid);
        grid.Key(KumikoKey.F, InputModifiers.Control | InputModifiers.Shift);
        Assert.Equal("Name filter: empty", said[^1]);

        grid.Type('5');
        Assert.Equal($"Name filtered by {grid.Source.Strings.FilterTextContains} 5, 3 rows", said[^1]);
        grid.Key(KumikoKey.Enter);
        grid.Key(KumikoKey.Delete);
        Assert.Equal("Filter removed from Name, 30 rows", said[^1]);
    }
}
