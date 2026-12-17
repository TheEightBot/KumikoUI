using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.IncrementalLoading;
using KumikoUI.Core.Tests.Remote;
using KumikoUI.SkiaSharp;

namespace KumikoUI.Core.Tests.Localization;

/// <summary>
/// Every label the grid draws fits its space in English and the eight shipped languages, on a desktop and on a phone in
/// portrait: each surface is drawn by the real renderer and every text is measured with real fonts
/// (<see cref="TextFitContext"/>).
/// </summary>
[Collection("SkiaFontSeam")]
public sealed class TranslatedLabelFitTests : IDisposable
{
    private const float Desktop = 800, Phone = 375, Height = 700;

    public sealed class Row
    {
        public string Name { get; set; } = "";
        public double Amount { get; set; }
        public DateTime Day { get; set; }
        public TimeSpan Time { get; set; }
        public bool Done { get; set; }
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public TranslatedLabelFitTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        TextFitContext.RegisterFonts();
    }

    public void Dispose() => SkiaFontRegistrar.Clear();

    public static TheoryData<string, float> Languages()
    {
        var data = new TheoryData<string, float>();
        foreach (float width in new[] { Desktop, Phone })
        {
            data.Add("en", width);
            foreach (string name in KumikoStrings.AvailableCultures) data.Add(name, width);
        }
        return data;
    }

    /// <summary>A grid with two columns that fit a phone; the first is the one a test is about.</summary>
    internal sealed class Grid : IDisposable
    {
        public KumikoSource Source { get; } = new();
        public KumikoStyle Style { get; private set; }
        public ScrollState Scroll { get; }
        public KumikoSelectionModel Selection { get; }
        public EditSession Edit { get; } = new();
        public KumikoInputController Input { get; } = new();
        public KumikoRenderer Renderer { get; } = new();
        public TextFitContext Context { get; }
        public KumikoColumn Column { get; }
        public KumikoColumn Other { get; } = new() { Header = "Id", PropertyName = nameof(Row.Name), Width = 60, AllowFiltering = false };

        public Grid(string language, float width, KumikoColumnType type = KumikoColumnType.Text, float textScale = 1f, int rows = 4,
            Action<Grid>? configure = null)
        {
            Source.Culture = language == "en" ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo(language);
            Source.Strings = language == "en" ? KumikoStrings.Default : KumikoStrings.ForCulture(Source.Culture);
            Column = new KumikoColumn
            {
                Header = "Amount", Width = 180, ColumnType = type, PropertyName = type switch
                {
                    KumikoColumnType.Numeric => nameof(Row.Amount),
                    KumikoColumnType.Date or KumikoColumnType.DateTime => nameof(Row.Day),
                    KumikoColumnType.Time => nameof(Row.Time),
                    KumikoColumnType.Boolean => nameof(Row.Done),
                    _ => nameof(Row.Name),
                },
            };
            Source.SetColumns(new[] { Column, Other });
            Source.SetItems(Enumerable.Range(1, rows).Select(i => new Row
            {
                Name = i % 2 == 0 ? "A" : "B", Amount = i, Day = new DateTime(2024, 1, i % 28 + 1), Time = TimeSpan.FromHours(i % 24),
            }).ToList());
            Style = new KumikoStyle { EnableAnimations = false }.CreateScaled(textScale);
            Scroll = new ScrollState { ViewportWidth = width, ViewportHeight = Height };
            Selection = new KumikoSelectionModel(Source);
            Input.EditSession = Edit;
            // No typing delay: there is no UI thread here for it to come back to
            Input.SearchDebounceMs = 0;
            Input.FilterRowDelay = TimeSpan.Zero;
            Edit.Style = Style;
            Renderer.InputController = Input;
            Context = new TextFitContext(width);
            configure?.Invoke(this);
            Frame();
        }

        public void Frame()
        {
            Context.Clear();
            Renderer.RenderFrame(Context, Source, Scroll, Selection, Style, -1, 0, -1, 0, Edit, Input.PopupManager);
        }

        public DrawnFilterPopup OpenFilter()
        {
            var item = Input.BuildColumnMenuItems(Column, 0, Scroll, Selection, Style, Source)
                .Single(i => i.Key == KumikoColumnMenuItems.Filter);
            item.Action!();
            Frame();
            return (DrawnFilterPopup)Input.PopupManager.TopPopup!;
        }

        public void Dispose() => Context.Dispose();
    }

    /// <summary>The labels one surface cut off, collected over its states.</summary>
    private sealed class Findings
    {
        private readonly List<string> _cut = new();

        /// <summary>Adds what the last frame cut off; the frame must have drawn <paramref name="expected"/>.</summary>
        public void Add(string state, TextFitContext context, params string[] expected)
        {
            foreach (string text in expected) Assert.Contains(text, context.Texts);
            foreach (string cut in context.Cut) _cut.Add($"{state}: {cut}");
        }

        public void AssertNone(Xunit.Abstractions.ITestOutputHelper output)
        {
            foreach (string cut in _cut.Distinct()) output.WriteLine(cut);
            Assert.Empty(_cut.Distinct());
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void FilterPopup(string language, float width)
    {
        var found = new Findings();
        foreach (var type in new[] { KumikoColumnType.Text, KumikoColumnType.Numeric, KumikoColumnType.Date, KumikoColumnType.Time, KumikoColumnType.Boolean })
        {
            using var grid = new Grid(language, width, type);
            var popup = grid.OpenFilter();
            var s = grid.Source.Strings;
            found.Add($"{type} values", grid.Context, s.SortLabel(type, grid.Column.FirstSortDirection), s.FilterSelectAll,
                s.FilterDeselectAll, s.FilterSearchPlaceholder, s.FilterOk, s.FilterCancel, s.FilterClear);
            if (!popup.HasConditionPage) continue;

            popup.Mode = KumikoFilterPopupMode.Conditions;
            for (int i = 0; i < popup.OperatorBox(0).Items.Count; i++)
            {
                popup.OperatorBox(0).SelectedIndex = i;
                grid.Frame();
                found.Add($"{type} conditions", grid.Context, popup.OperatorBox(0).Items[i].DisplayText, s.FilterValuesTab, s.FilterConditionsTab, s.FilterAnd, s.FilterOr);
            }
            popup.SetStop(DrawnFilterPopup.FocusStop.Operator1, announce: false);
            popup.OperatorBox(0).OpenDropdown();
            grid.Frame();
            found.Add($"{type} operators", grid.Context);
            popup.OperatorBox(0).CloseDropdown();

            if (popup.ConditionKind != FilterConditionKind.Number) continue;
            popup.OperatorBox(0).SelectedIndex = 0;
            popup.ValueTextBox(0).Text = "x";
            popup.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Enter });
            grid.Frame();
            found.Add("error", grid.Context, s.EnterNumber);
        }
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void FilterPopupNotes(string language, float width)
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var found = new Findings();
        for (int state = 0; state < 3; state++)
        {
            int at = state;
            var answer = new TaskCompletionSource<KumikoDistinctValuesResult>();
            using var grid = new Grid(language, width, configure: g =>
            {
                g.Source.Remote.Scheduler = static (callback, s) => callback(s);
                g.Source.Paging.PageSize = 10;
                var items = Task.FromResult(new KumikoRemoteResult { Items = new List<object> { new Row { Name = "A" } } });
                g.Source.RemoteSource = at == 0
                    ? new KumikoRemoteSource(KumikoRemoteCapabilities.Filter, (_, _) => items)
                    : new KumikoRemoteSource(KumikoRemoteCapabilities.Filter, (_, _) => items, (_, _, _) => answer.Task);
            });
            grid.OpenFilter();
            var strings = grid.Source.Strings;
            if (at == 2)
            {
                answer.SetResult(new KumikoDistinctValuesResult(new KumikoDistinctValue[] { new("A") }) { IsTruncated = true });
                grid.Frame();
            }
            var semantics = (IDrawnSemantics)grid.Input.PopupManager.TopPopup!;
            var parts = new List<int>();
            semantics.GetSemanticItems(parts);
            Assert.Contains(parts, p => semantics.TryGetSemanticItem(p, out var item) &&
                item is { Role: KumikoSemanticRole.Text } && item.Name == ((DrawnFilterPopup)semantics).ValuesNote);
            found.Add("note", grid.Context, at switch { 0 => strings.FilterPageValuesOnly, 1 => strings.ComboBoxSearching, _ => strings.FilterValuesTruncated });
        }
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void ColumnChooser(string language, float width)
    {
        var found = new Findings();
        using var grid = new Grid(language, width);
        grid.Input.ShowColumnChooser(grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Frame();
        var s = grid.Source.Strings;
        found.Add("open", grid.Context, s.ColumnChooserTitle, s.ColumnChooserSearchPlaceholder, s.ColumnChooserShowAll, s.ColumnChooserReset);
        ((DrawnColumnChooser)grid.Input.PopupManager.TopPopup!).SearchText = "zzz";
        grid.Frame();
        found.Add("no matches", grid.Context, s.ColumnChooserNoMatches);
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void SearchPanel(string language, float width)
    {
        var found = new Findings();
        using var grid = new Grid(language, width, rows: 2400);
        grid.Input.ShowSearchPanel(grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Frame();
        var s = grid.Source.Strings;
        found.Add("open", grid.Context, s.SearchPlaceholder);
        foreach (string text in new[] { "zzz", "A" })
        {
            grid.Source.SearchText = text;
            grid.Frame();
            string count = text == "A" ? string.Format(CultureInfo.CurrentCulture, s.SearchMatchTotal, grid.Source.SearchMatchCount) : s.SearchNoMatches;
            found.Add(text, grid.Context, count);
        }
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Menus(string language, float width)
    {
        var found = new Findings();
        foreach (var type in new[] { KumikoColumnType.Text, KumikoColumnType.Numeric, KumikoColumnType.Date, KumikoColumnType.Time, KumikoColumnType.Boolean })
        {
            using var grid = new Grid(language, width, type, configure: g =>
            {
                g.Input.AllowColumnFreezing = true;
                g.Input.AllowDeleting = true;
                g.Input.IsRowMenuEnabled = true;
                g.Style.ShowFilterRow = true;
                g.Input.ColumnMenuOpening += (_, e) =>
                {
                    foreach (var item in KumikoSummaryMenu.CreateItems(g.Source, e.Column)) e.Items.Add(item);
                };
            });
            var s = grid.Source.Strings;
            Assert.True(grid.Input.ShowColumnMenu(grid.Column, grid.Scroll, grid.Selection, grid.Style, grid.Source));
            grid.Frame();
            found.Add($"{type} column menu", grid.Context, s.ColumnMenuAutoFit, s.ColumnMenuHide, s.ColumnMenuGroupBy, s.ColumnMenuFreezeLeft);
            grid.Input.PopupManager.CloseAll();

            if (type is KumikoColumnType.Text or KumikoColumnType.Numeric or KumikoColumnType.Date)
            {
                // The operator button is at the left of the filter cell
                float y = grid.Style.HeaderHeight + grid.Style.FilterRowHeight / 2;
                Tap(grid, 8, y);
                grid.Frame();
                found.Add($"{type} operator menu", grid.Context);
                Assert.IsType<DrawnMenu>(grid.Input.PopupManager.TopPopup);
                grid.Input.PopupManager.CloseAll();
            }

            // The summary entries on their own: the column menu scrolls them out of view
            var menu = new DrawnMenu();
            menu.ApplyTheme(grid.Style);
            foreach (var item in KumikoSummaryMenu.CreateItems(grid.Source, grid.Column)) menu.Items.Add(item);
            AddRowMenu(menu, grid, group: false);
            AddRowMenu(menu, grid, group: true);
            grid.Input.PopupManager.Show(menu, new KumikoRect(0, 0, 10, 0));
            grid.Frame();
            found.Add("summary and row menu", grid.Context, s.SummaryNone, s.RowMenuCopyWithHeaders, s.RowMenuCollapseAllGroups);
        }
        found.AssertNone(_output);
    }

    private static void AddRowMenu(DrawnMenu menu, Grid grid, bool group)
    {
        grid.Selection.SelectAll();
        foreach (var item in grid.Input.BuildRowMenuItems(0, group ? null : grid.Source.GetItem(0), group ? null : grid.Column,
                     group ? -1 : 0, group, grid.Scroll, grid.Selection, grid.Style, grid.Source))
            menu.Items.Add(item);
    }

    private static void Tap(Grid grid, float x, float y)
    {
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
            grid.Input.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = action, Button = PointerButton.Primary },
                grid.Scroll, grid.Selection, grid.Style, grid.Source);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void FilterRowAndFilterPanel(string language, float width)
    {
        var found = new Findings();
        using var grid = new Grid(language, width, KumikoColumnType.Numeric, configure: g =>
        {
            g.Column.Width = 220; // the text of a cell gets its column's width
            g.Style.ShowFilterRow = true;
            g.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.Always;
        });
        var s = grid.Source.Strings;
        found.Add("unfiltered", grid.Context, s.FilterRowPlaceholder, s.FilterPanelNoFilters);

        grid.Source.SetColumnFilter(grid.Column, new FilterDescription(grid.Column) { SelectedValues = new HashSet<string> { "1", "2" } });
        grid.Frame();
        found.Add("values", grid.Context, string.Format(grid.Source.Culture, s.FilterRowValueCount, 2), s.FilterPanelClearAll);

        grid.Source.SetColumnFilter(grid.Column, new FilterDescription(grid.Column)
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 1.0 },
            Condition2 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 9.0 },
        });
        grid.Frame();
        found.Add("two conditions", grid.Context, s.FilterRowCustomFilter);

        grid.Source.SetColumnFilter(grid.Column, null);
        grid.Input.BeginFilterRowEdit(grid.Column, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Input.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Character, Character = 'x' }, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Input.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Enter }, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        grid.Frame();
        found.Add("error", grid.Context, s.EnterNumber);
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void GroupPanel(string language, float width)
    {
        var found = new Findings();
        using var grid = new Grid(language, width, configure: g => g.Style.ShowGroupPanel = true);
        found.Add("hint", grid.Context, grid.Source.Strings.GroupPanelHint);
        grid.Source.AddGroupDescription(new GroupDescription(grid.Column.PropertyName!));
        grid.Frame();
        found.Add("label", grid.Context, grid.Source.Strings.GroupPanelLabel);
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Pager(string language, float width)
    {
        var found = new Findings();
        using (var grid = new Grid(language, width, rows: 1234, configure: g => g.Source.Paging.PageSize = 50))
            found.Add("pages", grid.Context);

        var remote = new FakeRemoteSource(KumikoRemoteCapabilities.TotalCount);
        using var failed = new Grid(language, width, configure: g =>
        {
            g.Source.Remote.Scheduler = static (callback, state) => callback(state);
            g.Source.Paging.PageSize = 10;
            g.Source.RemoteSource = remote;
        });
        remote.Last.Return(new List<object> { new Row { Name = "A" } }, total: 100);
        failed.Source.Paging.GoToNext();
        remote.Last.Fail(new InvalidOperationException());
        failed.Frame();
        var s = failed.Source.Strings;
        found.Add("failed", failed.Context, s.PagerRetry, s.PagerLoadFailed);
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void RowsThatAreMessages(string language, float width)
    {
        var found = new Findings();
        foreach (bool filtered in new[] { false, true })
        {
            using var empty = new Grid(language, width, rows: filtered ? 4 : 0, configure: g =>
            {
                if (filtered) g.Source.SetFilter(_ => false);
            });
            found.Add("empty view", empty.Context, filtered ? empty.Source.Strings.EmptyViewNoMatches : empty.Source.Strings.EmptyViewNoItems);
        }

        using (var grid = new Grid(language, width, configure: g => g.Source.NewRowPosition = KumikoNewRowPosition.Top))
            found.Add("new row", grid.Context, grid.Source.Strings.NewRowPlaceholder);

        foreach (var state in new[] { LoadMoreRowKind.LoadMore, LoadMoreRowKind.Loading, LoadMoreRowKind.Failed })
        {
            var items = new System.Collections.ObjectModel.ObservableCollection<LoadItem>();
            var more = new FakeIncrementalSource(items);
            more.Append(2);
            using var grid = new Grid(language, width, configure: g =>
            {
                g.Source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 100 } });
                g.Source.SetItems(items);
                g.Source.IncrementalLoading.Mode = KumikoLoadMoreMode.Manual;
                g.Source.IncrementalLoading.Scheduler = static (callback, s) => callback(s);
                g.Source.IncrementalSource = more;
                if (state != LoadMoreRowKind.LoadMore) _ = g.Source.IncrementalLoading.LoadMoreAsync();
                if (state == LoadMoreRowKind.Failed) more.Fail(new InvalidOperationException());
            });
            var s = grid.Source.Strings;
            found.Add($"{state}", grid.Context, state switch
            {
                LoadMoreRowKind.LoadMore => s.LoadMoreButton,
                LoadMoreRowKind.Loading => s.LoadMoreLoading,
                _ => s.LoadMoreFailed,
            });
        }
        found.AssertNone(_output);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void ValidationMessages(string language, float width)
    {
        var found = new Findings();
        // The editor at the left, and in the last column at the right edge
        foreach (bool atRight in new[] { false, true })
        {
            using var grid = new Grid(language, width);
            var s = grid.Source.Strings;
            foreach (string message in new[] { s.ValueRequired, s.EnterNumber, s.EnterWholeNumber, s.NumberOutOfRange, s.EnterBoolean,
                         s.EnterCharacter, s.EnterDate, s.EnterTime, s.EnterDuration, s.EnterIdentifier, s.EnterValidValue,
                         s.EnterCompleteValue, s.ValueCouldNotBeSaved })
            {
                grid.Edit.Viewport = new KumikoRect(0, 0, width, Height);
                var cell = new KumikoRect(atRight ? width - 80 : 0, 100, 80, 36);
                Assert.True(grid.Edit.BeginEdit(0, 0, grid.Column, grid.Source, cell, 'x'));
                grid.Edit.CellValidator = (_, _, _) => CellValidationResult.Error(message);
                Assert.False(grid.Edit.CommitEdit(grid.Source));
                grid.Context.Clear();
                grid.Edit.DrawEditor(grid.Context);
                found.Add(atRight ? "right" : "left", grid.Context, message);
                grid.Edit.CancelEdit();
            }
        }
        found.AssertNone(_output);
    }
}
