using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// An app customizing the filter popup's value list (#353): <c>FilterValuesLoading</c> adds, removes, reorders and relabels the
/// value list (selection and search follow the value and the display text).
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
        public int Closed { get; private set; }

        public Grid(params string[] cities)
        {
            Source.SetColumns(new[] { City, Amount });
            Source.SetItems(cities.Select((c, i) => new Row { City = c, Amount = i }).ToList());
            Selection = new KumikoSelectionModel(Source);
            Input.FilterPopupClosed += (_, _) => Closed++;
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
}
