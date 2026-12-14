using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// An app customizing the filter popup's value list (#353): <c>FilterValuesLoading</c> adds, removes, reorders and relabels the
/// value list (selection and search follow the value and the display text), <c>KumikoColumn.FilterPopupFactory</c>
/// replaces the popup of one column, and <c>FilterPopupShown</c> reports both kinds.
/// </summary>
public class FilterPopupCustomizationTests
{
    private sealed class Row
    {
        public string City { get; set; } = "";
        public int Amount { get; set; }
    }

    private sealed class Grid
    {
        public KumikoSource Source { get; } = new() { Culture = System.Globalization.CultureInfo.InvariantCulture };
        public KumikoColumn City { get; } = new() { Header = "City", PropertyName = "City", Width = 150 };
        public KumikoColumn Amount { get; } = new() { Header = "Amount", PropertyName = "Amount", Width = 150 };
        public KumikoSelectionModel Selection { get; }
        public KumikoInputController Input { get; } = new();
        public ScrollState Scroll { get; } = new() { ViewportWidth = 600, ViewportHeight = 400 };
        public KumikoStyle Style { get; } = new();
        public int Opened { get; private set; }
        public int Closed { get; private set; }
        public List<KumikoFilterPopupEventArgs> Shown { get; } = new();

        public Grid(params string[] cities)
        {
            Source.SetColumns(new[] { City, Amount });
            Source.SetItems(cities.Select((c, i) => new Row { City = c, Amount = i }).ToList());
            Selection = new KumikoSelectionModel(Source);
            Input.FilterPopupOpened += (_, _) => Opened++;
            Input.FilterPopupClosed += (_, _) => Closed++;
            Input.FilterPopupShown += (_, e) => Shown.Add(e);
            new KumikoRenderer().Render(new RecordingDrawingContext(), Source, Scroll, Selection, Style);
        }

        public void Tap(float x, float y)
        {
            Input.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = InputAction.Pressed }, Scroll, Selection, Style, Source);
            Input.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = InputAction.Released }, Scroll, Selection, Style, Source);
        }

        public void Key(KumikoKey key) =>
            Input.HandleKey(new KumikoKeyEventArgs { Key = key }, Scroll, Selection, Style, Source);

        /// <summary>Taps the filter icon of a column's header (the middle of the icon).</summary>
        public void OpenFilter(KumikoColumn column) =>
            Tap((column == City ? 0 : 150) + 137f, Style.HeaderHeight / 2);

        public DrawnFilterPopup OpenBuiltIn(KumikoColumn column)
        {
            OpenFilter(column);
            return Assert.IsType<DrawnFilterPopup>(Input.ActivePopup);
        }
    }

    private static readonly string[] Cities = { "NY", "LA", "SF", "NY", "LA", "", "SF" };

    // ── The value list ────────────────────────────────────────────

    [Fact]
    public void WithoutAHandler_TheListIsTheDistinctValuesSorted_WithTheBlanksLabel()
    {
        var g = new Grid(Cities);
        var values = g.Source.GetFilterValues(g.City);

        Assert.Equal(new[] { "", "LA", "NY", "SF" }, values.Select(v => v.Value));
        Assert.Equal(new[] { "(Blanks)", "LA", "NY", "SF" }, values.Select(v => v.DisplayText));

        var popup = g.OpenBuiltIn(g.City);
        Assert.Equal(new[] { "", "LA", "NY", "SF" }, popup.VisibleValues);
        Assert.Equal(new[] { "(Blanks)", "LA", "NY", "SF" }, popup.VisibleDisplayTexts);
    }

    [Fact]
    public void AHandler_SeesTheDistinctValuesAndTheColumn_AndRunsOncePerOpen()
    {
        var g = new Grid(Cities);
        int calls = 0;
        KumikoColumn? seenColumn = null;
        List<string>? seen = null;
        g.Source.FilterValuesLoading += (_, e) =>
        {
            calls++;
            seenColumn = e.Column;
            seen = e.Values.Select(v => v.Value).ToList();
            Assert.False(e.KeepOrder);
        };

        var popup = g.OpenBuiltIn(g.City);
        popup.OnDraw(new RecordingDrawingContext());
        popup.OnDraw(new RecordingDrawingContext());

        Assert.Equal(1, calls);
        Assert.Same(g.City, seenColumn);
        Assert.Equal(new[] { "", "LA", "NY", "SF" }, seen);
    }

    [Fact]
    public void AHandler_CanRelabel_AndTheListSortsByTheNewText()
    {
        var g = new Grid("NY", "LA", "SF");
        g.Source.FilterValuesLoading += (_, e) =>
        {
            foreach (var v in e.Values)
                v.DisplayText = v.Value switch { "NY" => "New York", "LA" => "Los Angeles", _ => "San Francisco" };
        };

        var popup = g.OpenBuiltIn(g.City);

        // By display text (Los Angeles, New York, San Francisco), with the value kept for the filter
        Assert.Equal(new[] { "Los Angeles", "New York", "San Francisco" }, popup.VisibleDisplayTexts);
        Assert.Equal(new[] { "LA", "NY", "SF" }, popup.VisibleValues);
    }

    [Fact]
    public void AHandler_CanRemoveAdd_AndKeepItsOwnOrder()
    {
        var g = new Grid(Cities);
        g.Source.FilterValuesLoading += (_, e) =>
        {
            e.Values.Remove(e.Values.Single(v => v.Value == ""));      // hide the blanks
            e.Values.Add(new KumikoFilterValue("ZZ", "Zurich (none yet)")); // a value no row has
            var ny = e.Values.Single(v => v.Value == "NY");
            e.Values.Remove(ny);
            e.Values.Insert(0, ny);                                      // NY first
            e.KeepOrder = true;
        };

        var popup = g.OpenBuiltIn(g.City);

        Assert.Equal(new[] { "NY", "LA", "SF", "ZZ" }, popup.VisibleValues);
        Assert.Equal(new[] { "NY", "LA", "SF", "Zurich (none yet)" }, popup.VisibleDisplayTexts);
    }

    [Fact]
    public void WithoutKeepOrder_AHandlersListIsSortedByDisplayText_BlankFirst()
    {
        var g = new Grid(Cities);
        g.Source.FilterValuesLoading += (_, e) =>
        {
            e.Values.Add(new KumikoFilterValue("AA", "Aachen"));
            e.Values.Reverse();
        };

        var values = g.Source.GetFilterValues(g.City);

        Assert.Equal(new[] { "", "AA", "LA", "NY", "SF" }, values.Select(v => v.Value));
    }

    [Fact]
    public void ABlankDisplayText_ShowsTheBlanksLabel()
    {
        var g = new Grid("A", "B");
        g.Source.FilterValuesLoading += (_, e) => e.Values.Add(new KumikoFilterValue("none", ""));

        var popup = g.OpenBuiltIn(g.City);

        Assert.Contains("(Blanks)", popup.VisibleDisplayTexts);
        Assert.Contains("none", popup.VisibleValues);
    }

    [Fact]
    public void Search_MatchesTheDisplayText_NotTheValue()
    {
        var g = new Grid("NY", "LA", "SF");
        g.Source.FilterValuesLoading += (_, e) =>
        {
            foreach (var v in e.Values)
                v.DisplayText = v.Value == "NY" ? "New York" : v.Value;
        };
        var popup = g.OpenBuiltIn(g.City);

        popup.SearchText = "york";
        Assert.Equal(new[] { "NY" }, popup.VisibleValues);

        popup.SearchText = "NY";
        Assert.Empty(popup.VisibleValues); // "NY" is only the value now
    }

    [Fact]
    public void SelectionRoundTrip_UsesTheValue_AndAnExistingFilterChecksTheRelabeledEntry()
    {
        var g = new Grid("NY", "LA", "SF", "NY");
        g.Source.FilterValuesLoading += (_, e) =>
        {
            foreach (var v in e.Values)
                v.DisplayText = v.Value == "NY" ? "New York" : v.Value;
        };

        // A filter on the value NY: the relabeled entry "New York" is the checked one
        g.Source.SetColumnFilter(g.City, new FilterDescription(g.City) { SelectedValues = new HashSet<string> { "NY" } });
        var popup = g.OpenBuiltIn(g.City);
        Assert.Equal(new[] { "NY" }, popup.CheckedValues);

        // Check "Los Angeles" from the keyboard (Down to the first entry, Space) and press OK: the filter holds values
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.Space);
        Assert.Equal(new[] { "LA", "NY" }, popup.CheckedValues.Order());
        g.Key(KumikoKey.Enter);

        Assert.Equal(new[] { "LA", "NY" }, g.City.ActiveFilter!.SelectedValues!.Order());
        Assert.Equal(3, g.Source.RowCount);
        Assert.Equal(1, g.Closed);
    }

    [Fact]
    public void AnAddedValue_NoRowHas_FiltersEveryRowOut_WhenItIsTheOnlyOneChecked()
    {
        var g = new Grid("NY", "LA");
        g.Source.FilterValuesLoading += (_, e) => e.Values.Add(new KumikoFilterValue("ZZ"));
        var popup = g.OpenBuiltIn(g.City);
        Assert.Equal(new[] { "LA", "NY", "ZZ" }, popup.VisibleValues);

        // Uncheck LA and NY from the keyboard, leaving only ZZ
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.Space);
        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.Space);
        Assert.Equal(new[] { "ZZ" }, popup.CheckedValues);
        g.Key(KumikoKey.Enter);

        Assert.Equal(0, g.Source.RowCount);
    }

    [Fact]
    public void TheValueList_ReflectsTheOtherColumnsFilters_BeforeTheHandler()
    {
        var g = new Grid("NY", "LA", "SF");
        g.Source.SetColumnFilter(g.Amount, new FilterDescription(g.Amount) { SelectedValues = new HashSet<string> { "0", "1" } });
        List<string>? seen = null;
        g.Source.FilterValuesLoading += (_, e) => seen = e.Values.Select(v => v.Value).ToList();

        g.Source.GetFilterValues(g.City);

        Assert.Equal(new[] { "LA", "NY" }, seen);
    }

    [Fact]
    public void KumikoFilterValue_DefaultsItsDisplayTextToTheValue_AndRejectsNull()
    {
        var v = new KumikoFilterValue("a");
        Assert.Equal("a", v.DisplayText);
        v.DisplayText = null!;
        Assert.Equal("", v.DisplayText);
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterValue(null!));
    }

    // ── The popup event ───────────────────────────────────────────

    [Fact]
    public void FilterPopupShown_NamesTheColumnAndTheBuiltInPopup_AfterFilterPopupOpened()
    {
        var g = new Grid(Cities);
        var order = new List<string>();
        g.Input.FilterPopupOpened += (_, _) => order.Add("opened");
        g.Input.FilterPopupShown += (_, _) => order.Add("shown");

        var popup = g.OpenBuiltIn(g.City);

        var shown = Assert.Single(g.Shown);
        Assert.Same(g.City, shown.Column);
        Assert.Same(popup, shown.Popup);
        Assert.Equal(new[] { "opened", "shown" }, order);
    }

    // ── Custom content ────────────────────────────────────────────

    /// <summary>A stand-in for an app's own popup: a fixed size, Enter applies a filter, Escape closes.</summary>
    private sealed class RangePopup : DrawnComponent
    {
        private readonly KumikoFilterPopupContext _context;
        public int Draws { get; private set; }
        public bool GotFocus { get; private set; }
        public FilterDescription? SeenActiveFilter => _context.ActiveFilter;

        public RangePopup(KumikoFilterPopupContext context)
        {
            _context = context;
            Bounds = new KumikoRect(0, 0, 180, 90);
        }

        public override void OnDraw(IDrawingContext ctx) => Draws++;

        protected override void OnGotFocus() => GotFocus = true;

        public override bool OnKeyDown(KumikoKeyEventArgs e)
        {
            switch (e.Key)
            {
                case KumikoKey.Enter:
                    _context.Apply(new FilterDescription(_context.Column) { SelectedValues = new HashSet<string> { "1", "2" } });
                    return true;
                case KumikoKey.Escape:
                    _context.Close();
                    return true;
            }
            return false;
        }

        public override bool OnPointerDown(KumikoPointerEventArgs e) => true;
    }

    private static RangePopup? _lastRange;

    private static Grid CustomGrid(out List<KumikoFilterPopupContext> contexts)
    {
        var g = new Grid(Cities);
        var seen = new List<KumikoFilterPopupContext>();
        g.Amount.FilterPopupFactory = ctx =>
        {
            seen.Add(ctx);
            return _lastRange = new RangePopup(ctx);
        };
        contexts = seen;
        return g;
    }

    [Fact]
    public void ACustomPopup_ReplacesTheBuiltInOne_WithTheColumnAndTheSource()
    {
        var g = CustomGrid(out var contexts);

        g.OpenFilter(g.Amount);

        var popup = Assert.IsType<RangePopup>(g.Input.ActivePopup);
        Assert.Same(_lastRange, popup);
        var ctx = Assert.Single(contexts);
        Assert.Same(g.Amount, ctx.Column);
        Assert.Same(g.Source, ctx.Source);
        Assert.Null(ctx.ActiveFilter);
        Assert.True(popup.IsFocused);
        Assert.Equal(1, g.Opened);
        var shown = Assert.Single(g.Shown);
        Assert.Same(popup, shown.Popup);
        Assert.Same(g.Amount, shown.Column);

        // Placed below the header and drawn with the other popups
        g.Input.PopupManager.DrawPopups(new RecordingDrawingContext());
        Assert.True(popup.Draws > 0);
        Assert.Equal(g.Style.HeaderHeight, popup.Bounds.Y, 1);
    }

    [Fact]
    public void ACustomPopup_AppliesAFilterThroughTheContext_AndCloses()
    {
        var g = CustomGrid(out _);
        g.OpenFilter(g.Amount);
        var changed = new List<FilterChangedEventArgs>();
        g.Source.FilterChanged += (_, e) => changed.Add(e);

        g.Key(KumikoKey.Enter);

        Assert.Equal(new[] { "1", "2" }, g.Amount.ActiveFilter!.SelectedValues!.Order());
        Assert.Single(changed);
        Assert.Equal(2, g.Source.RowCount);
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(1, g.Closed);
    }

    [Fact]
    public void ACustomPopup_ClosesOnEscape_AnOutsidePress_AndClose_EachRaisingClosedOnce()
    {
        var g = CustomGrid(out _);

        g.OpenFilter(g.Amount);
        g.Key(KumikoKey.Escape);
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(1, g.Closed);
        Assert.Null(g.Amount.ActiveFilter);

        g.OpenFilter(g.Amount);
        g.Tap(450, 360); // a data cell, outside the popup
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(2, g.Closed);
        Assert.False(g.Selection.CurrentCell.IsValid);

        g.OpenFilter(g.Amount);
        var ctx = _lastRange!;
        ctx.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Escape });
        ctx.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Escape }); // closing twice does nothing more
        Assert.Equal(3, g.Closed);
        Assert.False(ctx.IsFocused);
    }

    [Fact]
    public void ACustomPopup_SeesTheFilterTheColumnAlreadyHas()
    {
        var g = CustomGrid(out var contexts);
        var existing = new FilterDescription(g.Amount) { SelectedValues = new HashSet<string> { "3" } };
        g.Source.SetColumnFilter(g.Amount, existing);

        g.OpenFilter(g.Amount);

        Assert.Same(existing, contexts.Single().ActiveFilter);
    }

    [Fact]
    public void AFactoryReturningNull_ShowsTheBuiltInPopup()
    {
        var g = new Grid(Cities);
        g.Amount.FilterPopupFactory = _ => null;

        var popup = g.OpenBuiltIn(g.Amount);

        Assert.Same(popup, Assert.Single(g.Shown).Popup);
    }

    [Fact]
    public void OpeningAnotherColumnsFilter_ClosesTheCustomPopup()
    {
        var g = CustomGrid(out _);
        g.OpenFilter(g.Amount);

        g.OpenFilter(g.City); // the press closes the popup (an outside press does only that), the next one opens the filter
        Assert.Null(g.Input.ActivePopup);
        g.OpenFilter(g.City);

        Assert.IsType<DrawnFilterPopup>(g.Input.ActivePopup);
        Assert.Equal(1, g.Closed);
        Assert.Equal(2, g.Opened);
    }

    [Fact]
    public void ACustomPopupWithATextBox_GivesTheHostItsTextInput()
    {
        var g = new Grid(Cities);
        DrawnTextBox? box = null;
        g.Amount.FilterPopupFactory = _ => box = new DrawnTextBox { Bounds = new KumikoRect(0, 0, 160, 30) };

        g.OpenFilter(g.Amount);

        Assert.Same(box, g.Input.ActiveTextInput);
        g.Tap(450, 360); // outside the popup
        Assert.Null(g.Input.ActiveTextInput);
    }

    [Fact]
    public void ACustomPopup_KeepsTabInsideTheGrid()
    {
        var g = CustomGrid(out _);
        g.OpenFilter(g.Amount);

        Assert.True(g.Input.WouldHandleTab(g.Selection, g.Source, backwards: false));
    }

    [Fact]
    public void ACustomPopup_GetsTheGridsStyle()
    {
        var g = CustomGrid(out var contexts);
        g.OpenFilter(g.Amount);
        Assert.Same(g.Style, Assert.Single(contexts).Style);
    }

    /// <summary>A popup that leaves every key alone.</summary>
    private sealed class DeafPopup : DrawnComponent
    {
        public override void OnDraw(IDrawingContext ctx) { }
        public void Invalidate() => InvalidateVisual();
    }

    [Fact]
    public void KeysTheCustomPopupLeavesAlone_DoNotReachTheGrid_AndEscapeClosesIt()
    {
        var g = new Grid(Cities);
        g.Selection.SetCurrentCell(1, 0);
        g.Amount.FilterPopupFactory = _ => new DeafPopup { Bounds = new KumikoRect(0, 0, 100, 60) };
        g.OpenFilter(g.Amount);

        foreach (var key in new[] { KumikoKey.Down, KumikoKey.Tab, KumikoKey.Enter, KumikoKey.End, KumikoKey.Delete })
            g.Key(key);

        Assert.Equal(new CellPosition(1, 0), g.Selection.CurrentCell);
        Assert.IsType<DeafPopup>(g.Input.ActivePopup);

        g.Key(KumikoKey.Escape);
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(1, g.Closed);

        g.Key(KumikoKey.Down); // the grid has the keyboard again
        Assert.Equal(new CellPosition(2, 0), g.Selection.CurrentCell);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFactoryThatFinishesItself_OpensNoPopup(bool returnsAComponent)
    {
        var g = new Grid(Cities);
        g.Amount.FilterPopupFactory = ctx =>
        {
            ctx.Apply(ctx.ActiveFilter == null
                ? new FilterDescription(ctx.Column) { SelectedValues = new HashSet<string> { "1" } }
                : null);
            return returnsAComponent ? new DeafPopup { Bounds = new KumikoRect(0, 0, 100, 60) } : null;
        };

        g.OpenFilter(g.Amount);
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(1, g.Source.RowCount);

        g.OpenFilter(g.Amount); // a second tap takes the filter off again
        Assert.Equal(Cities.Length, g.Source.RowCount);
        Assert.Equal(0, g.Opened);
        Assert.Equal(0, g.Closed);
        Assert.Empty(g.Shown);
    }

    [Fact]
    public void AComponentReturnedAgain_OpensAgain_WithoutPilingUpHandlers()
    {
        var g = new Grid(Cities);
        var popup = new DeafPopup { Bounds = new KumikoRect(0, 0, 100, 60) };
        g.Amount.FilterPopupFactory = _ => popup;
        for (int i = 0; i < 3; i++)
        {
            g.OpenFilter(g.Amount);
            Assert.Same(popup, g.Input.ActivePopup);
            g.Key(KumikoKey.Escape);
        }

        int redraws = 0;
        g.Input.NeedsRedraw += (_, _) => redraws++;
        popup.Invalidate(); // closed: the grid no longer listens
        Assert.Equal(0, redraws);

        g.OpenFilter(g.Amount);
        redraws = 0;
        popup.Invalidate();
        int first = redraws;
        g.Key(KumikoKey.Escape);
        g.OpenFilter(g.Amount);
        redraws = 0;
        popup.Invalidate();
        Assert.True(first > 0);
        Assert.Equal(first, redraws);
    }

    [Fact]
    public void AContextKeptAfterItsPopupClosed_DoesNotCloseTheNextPopup()
    {
        var g = CustomGrid(out var contexts);
        g.OpenFilter(g.Amount);
        g.Key(KumikoKey.Escape);
        g.OpenFilter(g.Amount);

        contexts[0].Close();

        Assert.NotNull(g.Input.ActivePopup);
        contexts[1].Close();
        Assert.Null(g.Input.ActivePopup);
    }

    [Fact]
    public void AFactoryThatThrows_LeavesNothingOpen()
    {
        var g = new Grid(Cities);
        g.Amount.FilterPopupFactory = _ => throw new InvalidOperationException("app");

        Assert.Throws<InvalidOperationException>(() => g.OpenFilter(g.Amount));

        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(0, g.Opened);
    }

    private sealed class TestClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    [Fact]
    public void ACustomPopupWithATextBox_CopiesAndPastesThroughTheGridsClipboard()
    {
        var g = new Grid(Cities);
        var clipboard = new TestClipboard { Text = "42" };
        g.Input.Clipboard = clipboard;
        var box = new DrawnTextBox { Bounds = new KumikoRect(0, 0, 160, 30) };
        g.Amount.FilterPopupFactory = _ => box;
        g.OpenFilter(g.Amount);

        Command(KumikoKey.V);
        Assert.Equal("42", box.Text);
        clipboard.Text = null;
        Command(KumikoKey.A);
        Command(KumikoKey.C);
        Assert.Equal("42", clipboard.Text);

        g.Key(KumikoKey.Escape);
        Assert.Null(g.Input.ActivePopup);

        void Command(KumikoKey key) => g.Input.HandleKey(
            new KumikoKeyEventArgs { Key = key, Modifiers = InputModifiers.Control }, g.Scroll, g.Selection, g.Style, g.Source);
    }

    [Fact]
    public void ADisabledGrid_ClosesTheCustomPopup()
    {
        var g = CustomGrid(out _);
        g.OpenFilter(g.Amount);
        g.Input.IsEnabled = false;
        Assert.Null(g.Input.ActivePopup);
        Assert.Equal(1, g.Closed);
    }

    [Fact]
    public void TheContextAndTheEventData_RejectNull()
    {
        var g = new Grid("NY");
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupContext(null!, g.Source, g.Style, () => { }));
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupContext(g.City, null!, g.Style, () => { }));
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupContext(g.City, g.Source, null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupContext(g.City, g.Source, g.Style, null!));
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupEventArgs(null!, new DeafPopup()));
        Assert.Throws<ArgumentNullException>(() => new KumikoFilterPopupEventArgs(g.City, null!));
    }
}
