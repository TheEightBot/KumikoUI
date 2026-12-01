using System.Text.Json;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// <see cref="KumikoLayoutState"/>: capturing a source's layout, the JSON round trip, and applying it to a source
/// with the same, more or fewer columns.
/// </summary>
public class KumikoLayoutStateTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public DateTime Joined { get; set; }
        public bool Active { get; set; }
    }

    private static readonly List<Row> Rows = Enumerable.Range(0, 20).Select(i => new Row
    {
        Name = $"N{i:D2}",
        Age = 20 + i % 7,
        City = (i % 3) switch { 0 => "Oslo", 1 => "Rome", _ => "Lima" },
        Joined = new DateTime(2024, 1, 1).AddDays(i * 10.0),
        Active = i % 2 == 0,
    }).ToList();

    /// <summary>A fresh source with the given columns (by property name) in that order.</summary>
    private static KumikoSource NewSource(params string[] names)
    {
        var source = new KumikoSource();
        source.SetColumns(names.Select(n => new KumikoColumn
        {
            Header = n,
            PropertyName = n,
            ColumnType = n switch
            {
                "Age" => KumikoColumnType.Numeric,
                "Joined" => KumikoColumnType.Date,
                "Active" => KumikoColumnType.Boolean,
                _ => KumikoColumnType.Text,
            },
        }));
        source.SetItems(Rows);
        return source;
    }

    private static KumikoColumn Col(KumikoSource source, string name) =>
        source.Columns.Single(c => c.PropertyName == name);

    private static string[] Order(KumikoSource source) => source.Columns.Select(c => c.PropertyName).ToArray();

    private static string[] Names(KumikoSource source) =>
        Enumerable.Range(0, source.RowCount).Where(r => !source.IsNonDataRow(r))
            .Select(r => ((Row)source.GetItem(r)).Name).ToArray();

    /// <summary>A source with every kind of layout change applied.</summary>
    private static KumikoSource Customized()
    {
        var source = NewSource("Name", "Age", "City", "Joined", "Active");
        source.ReorderColumn(2, 0);                                   // City, Name, Age, Joined, Active
        source.SetDisplayIndex(Col(source, "Active"), 1);             // City, Active, Name, Age, Joined
        Col(source, "Name").Width = 180;
        Col(source, "Joined").SizeMode = ColumnSizeMode.Star;
        Col(source, "Joined").StarWeight = 2;
        Col(source, "Active").IsVisible = false;
        Col(source, "City").FreezeMode = ColumnFreezeMode.Left;
        source.SetSort(Col(source, "City"), KumikoSortDirection.Ascending, 1);
        source.SetSort(Col(source, "Age"), KumikoSortDirection.Descending, 2);
        source.SetColumnFilter(Col(source, "City"), new FilterDescription(Col(source, "City"))
        {
            SelectedValues = new HashSet<string> { "Rome", "Oslo" },
        });
        source.SetColumnFilter(Col(source, "Age"), new FilterDescription(Col(source, "Age"))
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThanOrEqual, Value = 22 },
            Condition2 = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = 25.5m },
            Combination = FilterCombination.And,
        });
        source.SetColumnFilter(Col(source, "Joined"), new FilterDescription(Col(source, "Joined"))
        {
            Condition1 = new FilterCondition { DateOperator = DateFilterOperator.Before, Value = new DateTime(2024, 5, 1) },
        });
        source.SetColumnFilter(Col(source, "Name"), new FilterDescription(Col(source, "Name"))
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.NotContains, Value = "7" },
        });
        source.AddGroupDescription(new GroupDescription("City", "Town") { GroupSortDirection = KumikoSortDirection.Descending });
        return source;
    }

    [Fact]
    public void Capture_RecordsOrderSizingVisibilityFreezeSortFilterAndGrouping()
    {
        var state = KumikoLayoutState.Capture(Customized());

        Assert.Equal(KumikoLayoutState.LatestVersion, state.Version);
        Assert.Equal(new[] { "City", "Active", "Name", "Age", "Joined" }, state.Columns!.Select(c => c.Key));
        var name = state.Columns!.Single(c => c.Key == "Name");
        Assert.Equal(180, name.Width);
        Assert.Equal(KumikoSortDirection.None, name.SortDirection);
        var age = state.Columns!.Single(c => c.Key == "Age");
        Assert.Null(age.Width); // never set
        Assert.Equal((KumikoSortDirection.Descending, 2), (age.SortDirection, age.SortOrder));
        Assert.Equal(KumikoFilterValueKind.Number, age.Filter!.Condition1!.ValueKind);
        Assert.Equal("22", age.Filter.Condition1.Value);
        Assert.Equal("25.5", age.Filter.Condition2!.Value);
        var joined = state.Columns!.Single(c => c.Key == "Joined");
        Assert.Equal((ColumnSizeMode.Star, 2f), (joined.SizeMode, joined.StarWeight));
        Assert.Null(joined.Width);
        Assert.False(state.Columns!.Single(c => c.Key == "Active").IsVisible);
        var city = state.Columns!.Single(c => c.Key == "City");
        Assert.Equal(ColumnFreezeMode.Left, city.FreezeMode);
        Assert.Equal(new[] { "Oslo", "Rome" }, city.Filter!.SelectedValues); // sorted
        var group = Assert.Single(state.Groups!);
        Assert.Equal(("City", "Town", KumikoSortDirection.Descending), (group.PropertyName, group.Header, group.SortDirection));
    }

    [Fact]
    public void Layout_RoundTripsThroughJson_OntoAFreshSource()
    {
        var original = Customized();
        string json = KumikoLayoutState.Capture(original).ToJson();

        var restored = NewSource("Name", "Age", "City", "Joined", "Active");
        KumikoLayoutState.FromJson(json).ApplyTo(restored);

        Assert.Equal(Order(original), Order(restored));
        Assert.Equal(original.DisplayColumns.Select(c => c.PropertyName), restored.DisplayColumns.Select(c => c.PropertyName));
        foreach (var expected in original.Columns)
        {
            var actual = Col(restored, expected.PropertyName);
            Assert.Equal(expected.IsVisible, actual.IsVisible);
            Assert.Equal(expected.FreezeMode, actual.FreezeMode);
            Assert.Equal(expected.SizeMode, actual.SizeMode);
            Assert.Equal(expected.StarWeight, actual.StarWeight);
            Assert.Equal(expected.HasExplicitWidth, actual.HasExplicitWidth);
            if (expected.HasExplicitWidth) Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.SortDirection, actual.SortDirection);
            Assert.Equal(expected.SortOrder, actual.SortOrder);
            Assert.Equal(expected.ActiveFilter is null, actual.ActiveFilter is null);
        }
        Assert.True(restored.IsMultiSortActive);
        var group = Assert.Single(restored.GroupDescriptions);
        Assert.Equal(("City", "Town", KumikoSortDirection.Descending), (group.PropertyName, group.Header, group.GroupSortDirection));

        // The restored sort, filters and grouping select and order the same rows.
        Assert.NotEmpty(Names(original));
        Assert.Equal(Names(original), Names(restored));
        // And the JSON of the restored layout is the same.
        Assert.Equal(json, KumikoLayoutState.Capture(restored).ToJson());
    }

    [Fact]
    public void ToJson_IsCamelCase_WithEnumNames_AndWithoutNulls()
    {
        string json = KumikoLayoutState.Capture(Customized()).ToJson();

        using var doc = JsonDocument.Parse(json);
        var columns = doc.RootElement.GetProperty("columns");
        var city = columns.EnumerateArray().First(c => c.GetProperty("key").GetString() == "City");
        Assert.Equal("Left", city.GetProperty("freezeMode").GetString());
        Assert.Equal("Ascending", city.GetProperty("sortDirection").GetString());
        Assert.False(city.TryGetProperty("width", out _)); // null: left out
        Assert.Equal("Before", columns.EnumerateArray().First(c => c.GetProperty("key").GetString() == "Joined")
            .GetProperty("filter").GetProperty("condition1").GetProperty("dateOperator").GetString());
        Assert.Equal(KumikoLayoutState.LatestVersion, doc.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public void ApplyTo_IgnoresUnknownColumns_AndKeepsColumnsTheLayoutDoesNotKnowInPlace()
    {
        // Saved with Age, Gone (a column since removed, sorted first), City, Name.
        var saved = NewSource("Name", "Age", "City");
        saved.ReorderColumn(0, 2); // Age, City, Name
        Col(saved, "Name").Width = 150;
        saved.SetSort(Col(saved, "Age"), KumikoSortDirection.Descending, 1);
        var state = KumikoLayoutState.Capture(saved);
        state.Columns!.Single(c => c.Key == "Age").SortOrder = 2;
        state.Columns!.Insert(1, new KumikoColumnLayoutState
        {
            Key = "Gone", Width = 70, SortDirection = KumikoSortDirection.Ascending, SortOrder = 1,
        });
        string json = state.ToJson();

        // Restored onto Name, Joined (a column added since), Age, City.
        var target = NewSource("Name", "Joined", "Age", "City");
        Col(target, "Joined").Width = 90;
        target.SetSort(Col(target, "Joined"), KumikoSortDirection.Ascending, 1);
        KumikoLayoutState.FromJson(json).ApplyTo(target);

        // Name, Age and City take the saved order in the slots they held (0, 2, 3); Joined stays at 1.
        Assert.Equal(new[] { "Age", "Joined", "City", "Name" }, Order(target));
        Assert.Equal(150, Col(target, "Name").Width);
        Assert.Equal(90, Col(target, "Joined").Width);
        // The sort is replaced: the new column drops out, and with Gone missing Age becomes the primary sort.
        Assert.Equal(KumikoSortDirection.None, Col(target, "Joined").SortDirection);
        Assert.Equal((KumikoSortDirection.Descending, 1), (Col(target, "Age").SortDirection, Col(target, "Age").SortOrder));
        Assert.False(target.IsMultiSortActive);
    }

    [Fact]
    public void ApplyTo_MatchesByKey_BeforePropertyName()
    {
        var saved = NewSource("Name", "Age");
        saved.Columns[0].Key = "first";
        saved.Columns[1].Key = "second";
        saved.Columns[1].IsVisible = false;
        var state = KumikoLayoutState.Capture(saved);
        Assert.Equal(new[] { "first", "second" }, state.Columns!.Select(c => c.Key));

        // Same keys, swapped properties: the key decides.
        var target = NewSource("Age", "Name");
        target.Columns[0].Key = "second";
        target.Columns[1].Key = "first";
        state.ApplyTo(target);

        Assert.Equal(new[] { "Name", "Age" }, Order(target));
        Assert.False(Col(target, "Age").IsVisible);
    }

    [Fact]
    public void Capture_LeavesOutColumnsWithoutAName()
    {
        var source = NewSource("Name");
        source.SetColumns(source.Columns.Append(new KumikoColumn { Header = "Actions" }).ToList());

        Assert.Equal(new[] { "Name" }, KumikoLayoutState.Capture(source).Columns!.Select(c => c.Key));
    }

    [Fact]
    public void ApplyTo_RestoresSavedWidthOnAStarColumn_AsFixed()
    {
        var target = NewSource("Name");
        target.Columns[0].SizeMode = ColumnSizeMode.Star;

        new KumikoLayoutState
        {
            Columns = new() { new KumikoColumnLayoutState { Key = "Name", SizeMode = ColumnSizeMode.Fixed, Width = 210 } },
        }.ApplyTo(target);

        Assert.Equal(ColumnSizeMode.Fixed, target.Columns[0].SizeMode);
        Assert.Equal(210, target.Columns[0].Width);
    }

    [Fact]
    public void ApplyTo_ReusesAnExistingGroupDescription_WithItsSelectors()
    {
        var target = NewSource("Name", "City");
        Func<object?, object?> selector = v => v?.ToString()?[..1];
        var existing = new GroupDescription("City") { KeySelector = selector };
        target.AddGroupDescription(new GroupDescription("Name"));
        target.AddGroupDescription(existing);

        new KumikoLayoutState
        {
            Columns = null,
            Groups = new() { new KumikoGroupLayoutState { PropertyName = "City", SortDirection = KumikoSortDirection.Descending } },
        }.ApplyTo(target);

        var group = Assert.Single(target.GroupDescriptions);
        Assert.Same(existing, group);
        Assert.Same(selector, group.KeySelector);
        Assert.Equal(KumikoSortDirection.Descending, group.GroupSortDirection);
    }

    [Fact]
    public void ApplyTo_NullListsLeaveThatPartAlone()
    {
        var target = NewSource("Name", "Age");
        target.SetSort(target.Columns[1], KumikoSortDirection.Ascending);
        target.AddGroupDescription(new GroupDescription("Age"));

        new KumikoLayoutState { Columns = null, Groups = null }.ApplyTo(target);

        Assert.Equal(KumikoSortDirection.Ascending, target.Columns[1].SortDirection);
        Assert.Single(target.GroupDescriptions);

        new KumikoLayoutState().ApplyTo(target); // empty lists: no sort, no grouping
        Assert.Equal(KumikoSortDirection.None, target.Columns[1].SortDirection);
        Assert.Empty(target.GroupDescriptions);
    }

    [Fact]
    public void ApplyTo_RaisesOneViewChanged()
    {
        string json = KumikoLayoutState.Capture(Customized()).ToJson();
        var target = NewSource("Name", "Age", "City", "Joined", "Active");
        var changes = new List<KumikoViewChangedEventArgs>();
        target.ViewChanged += (_, e) => changes.Add(e);

        KumikoLayoutState.FromJson(json).ApplyTo(target);

        Assert.Equal(KumikoViewChangeKind.Rebuild, Assert.Single(changes).Kind);
    }

    [Fact]
    public void FromJson_ToleratesUnknownAndMissingProperties()
    {
        var state = KumikoLayoutState.FromJson("""
            {
              "version": 7,
              "futureSetting": { "x": 1 },
              "columns": [
                { "key": "Age", "sortDirection": "Descending", "sortOrder": 1, "somethingNew": true },
                { "key": "Name" },
                null,
                { "isVisible": false }
              ],
            }
            """);

        Assert.Equal(7, state.Version);
        Assert.NotNull(state.Groups);
        Assert.Empty(state.Groups);
        var name = state.Columns![1];
        Assert.True(name.IsVisible);
        Assert.Null(name.Width);

        var target = NewSource("Name", "Age");
        state.ApplyTo(target); // the null entry and the one without a key are skipped

        Assert.Equal(new[] { "Age", "Name" }, Order(target));
        Assert.Equal(KumikoSortDirection.Descending, Col(target, "Age").SortDirection);
    }

    [Fact]
    public void FromJson_RejectsInvalidJson()
    {
        Assert.Throws<ArgumentNullException>(() => KumikoLayoutState.FromJson(null!));
        Assert.ThrowsAny<JsonException>(() => KumikoLayoutState.FromJson("null"));
        Assert.ThrowsAny<JsonException>(() => KumikoLayoutState.FromJson("{ \"columns\": 5 }"));
        Assert.ThrowsAny<JsonException>(() => KumikoLayoutState.FromJson("not json"));
    }

    [Theory]
    [InlineData(null, KumikoFilterValueKind.None)]
    [InlineData("Rome", KumikoFilterValueKind.Text)]
    [InlineData(true, KumikoFilterValueKind.Boolean)]
    [InlineData(42L, KumikoFilterValueKind.Number)]
    [InlineData(-0.125, KumikoFilterValueKind.Number)]
    public void FilterConditionValues_RoundTripWithTheirKind(object? value, KumikoFilterValueKind kind)
    {
        var source = NewSource("Name");
        var column = source.Columns[0];
        source.SetColumnFilter(column, new FilterDescription(column)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = value },
        });

        var state = KumikoLayoutState.FromJson(KumikoLayoutState.Capture(source).ToJson());
        Assert.Equal(kind, state.Columns![0].Filter!.Condition1!.ValueKind);

        var target = NewSource("Name");
        state.ApplyTo(target);
        var restored = target.Columns[0].ActiveFilter!.Condition1!.Value;
        if (value is long or double)
            Assert.Equal(Convert.ToDouble(value), restored);
        else
            Assert.Equal(value, restored);
    }

    [Fact]
    public void DateFilterValues_RoundTripAsDateTime()
    {
        var source = NewSource("Joined");
        var column = source.Columns[0];
        source.SetColumnFilter(column, new FilterDescription(column)
        {
            Condition1 = new FilterCondition { Value = new DateOnly(2024, 3, 9) },
            Condition2 = new FilterCondition { Value = new DateTimeOffset(2024, 3, 9, 13, 30, 0, TimeSpan.FromHours(5)) },
        });

        var target = NewSource("Joined");
        KumikoLayoutState.FromJson(KumikoLayoutState.Capture(source).ToJson()).ApplyTo(target);

        var filter = target.Columns[0].ActiveFilter!;
        Assert.Equal(new DateTime(2024, 3, 9), filter.Condition1!.Value);
        Assert.Equal(new DateTime(2024, 3, 9, 13, 30, 0), filter.Condition2!.Value);
    }
}

/// <summary>
/// The parts of a <see cref="KumikoLayoutState"/> added in version 2 (#354): group expansion, selection, scroll position
/// and summary rows, their opt-in through <see cref="KumikoLayoutCaptureOptions"/>, and version 1 compatibility.
/// </summary>
public class KumikoLayoutStatePartsTests
{
    private enum Tier { Low, High }

    private sealed class Item
    {
        public string Id { get; set; } = "";
        public string City { get; set; } = "";
        public bool Active { get; set; }
        public int Age { get; set; }
        public Tier Tier { get; set; }
    }

    private static List<Item> NewItems(int count = 24, string[]? cities = null)
    {
        cities ??= new[] { "Oslo", "Rome", "Lima" };
        return Enumerable.Range(0, count).Select(i => new Item
        {
            Id = $"I{i:D2}",
            City = cities[i % cities.Length],
            Active = i % 2 == 0,
            Age = 20 + i % 4,
            Tier = i % 5 == 0 ? Tier.High : Tier.Low,
        }).ToList();
    }

    private static KumikoSource NewSource(List<Item>? items = null, int backgroundThreshold = int.MaxValue)
    {
        var source = new KumikoSource { BackgroundRebuildThreshold = backgroundThreshold };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = nameof(Item.Id) },
            new KumikoColumn { Header = "City", PropertyName = nameof(Item.City) },
            new KumikoColumn { Header = "Active", PropertyName = nameof(Item.Active), ColumnType = KumikoColumnType.Boolean },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Item.Age), ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Tier", PropertyName = nameof(Item.Tier) },
        });
        source.SetItems(items ?? NewItems());
        return source;
    }

    private static KumikoLayoutCaptureOptions All() => new()
    {
        Parts = KumikoLayoutParts.All,
        ItemKeySelector = item => ((Item)item).Id,
    };

    /// <summary>Every group header of the view: level, key text and whether it is expanded.</summary>
    private static List<(int Level, string Key, bool Expanded)> Headers(KumikoSource source)
    {
        var headers = new List<(int, string, bool)>();
        for (int row = 0; row < source.RowCount; row++)
            if (source.GetGroupHeaderInfo(row) is { } info)
                headers.Add((info.Level, info.Key?.ToString() ?? "", info.IsExpanded));
        return headers;
    }

    private static void Toggle(KumikoSource source, int level, string key)
    {
        for (int row = 0; row < source.RowCount; row++)
        {
            if (source.GetGroupHeaderInfo(row) is { } info && info.Level == level && (info.Key?.ToString() ?? "") == key)
            {
                source.ToggleGroupExpansion(row);
                return;
            }
        }
        throw new InvalidOperationException($"No group {key} at level {level}");
    }

    private static KumikoLayoutState RoundTrip(KumikoLayoutState state) => KumikoLayoutState.FromJson(state.ToJson());

    // ── Compatibility ──

    [Fact]
    public void Version1Json_StillLoads_AndLeavesTheNewPartsAlone()
    {
        var state = KumikoLayoutState.FromJson("""
            { "version": 1, "columns": [ { "key": "Age", "sortDirection": "Descending", "sortOrder": 1 } ],
              "groups": [ { "propertyName": "City" } ] }
            """);

        Assert.Equal(1, state.Version);
        Assert.Null(state.ExpandedGroups);
        Assert.Null(state.DefaultGroupExpanded);
        Assert.Null(state.Selection);
        Assert.Null(state.Scroll);
        Assert.Null(state.TableSummaryRows);
        Assert.Null(state.GroupSummaryRows);
    }

    [Fact]
    public void Version1Json_AppliesColumnsAndGrouping()
    {
        var state = KumikoLayoutState.FromJson(
            """{ "version": 1, "columns": [ { "key": "Age", "sortDirection": "Descending", "sortOrder": 1 } ], "groups": [ { "propertyName": "City" } ] }""");
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        Toggle(source, 0, "Lima");

        state.ApplyTo(source);

        Assert.Equal(KumikoSortDirection.Descending, source.Columns.Single(c => c.PropertyName == "Age").SortDirection);
        Assert.Equal(3, Headers(source).Count);
    }

    [Fact]
    public void DefaultCapture_IsTheOldShape_PlusVersion2()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        Toggle(source, 0, "Rome");

        var state = KumikoLayoutState.Capture(source);
        string json = state.ToJson();

        Assert.Equal(2, state.Version);
        Assert.Null(state.ExpandedGroups);
        Assert.Null(state.DefaultGroupExpanded);
        Assert.Null(state.Selection);
        Assert.Null(state.Scroll);
        Assert.Null(state.TableSummaryRows);
        Assert.Null(state.GroupSummaryRows);
        Assert.DoesNotContain("expandedGroups", json);
        Assert.DoesNotContain("selection", json);
        Assert.DoesNotContain("scroll", json);
        Assert.DoesNotContain("SummaryRows", json);
        Assert.Contains("\"groups\"", json);
        Assert.Contains("\"columns\"", json);
    }

    [Fact]
    public void ApplyingWithDefaultParts_IgnoresPartsTheLayoutHolds()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        Toggle(source, 0, "Rome");
        var state = KumikoLayoutState.Capture(source, All());

        var target = NewSource();
        state.ApplyTo(target); // the old overload: columns and grouping only

        Assert.All(Headers(target), h => Assert.True(h.Expanded));
        state.ApplyTo(target, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.Default | KumikoLayoutParts.GroupExpansion });
        Assert.False(Headers(target).Single(h => h.Key == "Rome").Expanded);
    }

    // ── Group expansion ──

    [Fact]
    public void GroupExpansion_RoundTripsNestedGroups_ThroughJson()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        source.AddGroupDescription(new GroupDescription("Active"));
        Toggle(source, 0, "Rome");                  // Rome collapsed
        Toggle(source, 1, "True");                  // the first nested True group (Lima's) collapsed
        var expected = Headers(source);

        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));
        Assert.NotNull(state.ExpandedGroups);
        Assert.Equal(2, state.ExpandedGroups!.Count);
        Assert.All(state.ExpandedGroups, g => Assert.False(g.IsExpanded));
        Assert.Contains(state.ExpandedGroups, g => g.Path.Count == 2 && g.Path[1].ValueKind == KumikoFilterValueKind.Boolean);

        var target = NewSource();
        state.ApplyTo(target, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All });

        Assert.Equal(expected, Headers(target));
    }

    [Fact]
    public void GroupExpansion_KeysOfAnyType_ComeBackAsThemselves()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("Age"));   // int keys
        source.AddGroupDescription(new GroupDescription("Tier"));  // enum keys
        Toggle(source, 0, "21");
        var expected = Headers(source);
        Assert.Contains(expected, h => h is { Level: 0, Key: "21", Expanded: false });

        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));
        var target = NewSource();
        state.ApplyTo(target, All());

        Assert.Equal(expected, Headers(target));
    }

    [Fact]
    public void GroupExpansion_RestoresACollapsedDefaultWithExpandedExceptions()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        source.CollapseAllGroups();
        Toggle(source, 0, "Oslo");                   // Oslo expanded again

        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));
        Assert.False(state.DefaultGroupExpanded);

        var target = NewSource();
        state.ApplyTo(target, All());

        Assert.False(target.DefaultGroupExpanded);
        var headers = Headers(target).Where(h => h.Level == 0).ToList();
        Assert.Equal(new[] { ("Lima", false), ("Oslo", true), ("Rome", false) }, headers.Select(h => (h.Key, h.Expanded)));
    }

    [Fact]
    public void GroupExpansion_IgnoresGroupsThatNoLongerExist_AndRebuildsOnce()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        Toggle(source, 0, "Rome");
        Toggle(source, 0, "Lima");
        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));

        var target = NewSource(NewItems(cities: new[] { "Oslo", "Lima", "Kyiv" })); // no Rome
        int changes = 0;
        target.ViewChanged += (_, _) => changes++;
        state.ApplyTo(target, All());

        Assert.Equal(1, changes);
        Assert.Equal(new[] { ("Kyiv", true), ("Lima", false), ("Oslo", true) },
            Headers(target).Select(h => (h.Key, h.Expanded)));
    }

    [Fact]
    public void GroupExpansion_AnEmptyListExpandsEverything_ANullListLeavesItAlone()
    {
        var target = NewSource();
        target.AddGroupDescription(new GroupDescription("City"));
        Toggle(target, 0, "Rome");

        new KumikoLayoutState { Columns = null, Groups = null, ExpandedGroups = null }
            .ApplyTo(target, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.GroupExpansion });
        Assert.False(Headers(target).Single(h => h.Key == "Rome").Expanded);

        new KumikoLayoutState { Columns = null, Groups = null, ExpandedGroups = new() }
            .ApplyTo(target, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.GroupExpansion });
        Assert.All(Headers(target), h => Assert.True(h.Expanded));
    }

    [Fact]
    public void GroupExpansion_IsAppliedAfterTheGroupingOfTheSameLayout()
    {
        var source = NewSource();
        source.AddGroupDescription(new GroupDescription("City"));
        Toggle(source, 0, "Lima");
        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));

        var target = NewSource(); // not grouped: the layout brings the grouping and the expansion together
        state.ApplyTo(target, All());

        Assert.False(Headers(target).Single(h => h.Key == "Lima").Expanded);
    }

    // ── Selection ──

    [Fact]
    public void Selection_RoundTripsSelectedItemsAndCurrentCell_ByKey()
    {
        var source = NewSource();
        var selection = new KumikoSelectionModel(source);
        selection.SetSelectedItems(new object[] { source.GetItem(3), source.GetItem(5), source.GetItem(9) });
        selection.SetCurrentCell(5, 3);

        var state = RoundTrip(KumikoLayoutState.Capture(source, selection, null, null, All()));
        Assert.Equal(new[] { "I03", "I05", "I09" }, state.Selection!.SelectedKeys);
        Assert.Equal("I05", state.Selection.CurrentKey);
        Assert.Equal("Age", state.Selection.CurrentColumnKey);

        var items = NewItems(); // new objects: the selection comes back by key, not by reference
        var target = NewSource(items);
        var targetSelection = new KumikoSelectionModel(target);
        state.ApplyTo(target, targetSelection, All());

        Assert.Equal(new[] { "I03", "I05", "I09" }, targetSelection.SelectedItems.Cast<Item>().Select(i => i.Id).OrderBy(i => i));
        Assert.Same(items[5], targetSelection.CurrentItem);
        Assert.Equal(3, targetSelection.CurrentCell.Column);
        Assert.Equal(5, targetSelection.CurrentCell.Row);
    }

    [Fact]
    public void Selection_DropsKeysThatAreGone_AndFollowsTheNewOrder()
    {
        var state = new KumikoLayoutState
        {
            Columns = null,
            Groups = null,
            Selection = new KumikoSelectionLayoutState { SelectedKeys = { "I02", "I99", "I04" }, CurrentKey = "I77", CurrentColumnKey = "Nope" },
        };
        var target = NewSource();
        var selection = new KumikoSelectionModel(target);
        selection.SetCurrentCell(1, 1);

        state.ApplyTo(target, selection, All());

        Assert.Equal(new[] { "I02", "I04" }, selection.SelectedItems.Cast<Item>().Select(i => i.Id).OrderBy(i => i));
        Assert.Equal(1, selection.CurrentCell.Row); // the saved current item is gone: the cell stays
    }

    [Fact]
    public void Selection_ACurrentColumnThatIsGone_FallsBackToAVisibleColumn()
    {
        var state = new KumikoLayoutState
        {
            Columns = null,
            Groups = null,
            Selection = new KumikoSelectionLayoutState { CurrentKey = "I04", CurrentColumnKey = "Nope" },
        };
        var target = NewSource();
        var selection = new KumikoSelectionModel(target);

        state.ApplyTo(target, selection, All());

        Assert.Equal(4, selection.CurrentCell.Row);
        Assert.Equal(0, selection.CurrentCell.Column);
    }

    [Fact]
    public void Selection_WithoutAnItemKeySelector_IsSkipped()
    {
        var source = NewSource();
        var selection = new KumikoSelectionModel(source);
        selection.SetSelectedItems(new[] { source.GetItem(2) });

        var state = KumikoLayoutState.Capture(source, selection, null, null,
            new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All });
        Assert.Null(state.Selection);

        var withSelection = new KumikoLayoutState { Selection = new KumikoSelectionLayoutState { SelectedKeys = { "I01" } } };
        withSelection.ApplyTo(source, selection, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All });
        Assert.Equal("I02", ((Item)selection.SelectedItems.Single()).Id); // untouched
    }

    [Fact]
    public void Selection_FiltersHideTheirItems_SoTheyLeaveTheSelection()
    {
        var state = new KumikoLayoutState
        {
            Columns = null,
            Groups = null,
            Selection = new KumikoSelectionLayoutState { SelectedKeys = { "I00", "I01" } }, // Oslo, Rome
        };
        var target = NewSource();
        var city = target.Columns.Single(c => c.PropertyName == "City");
        target.SetColumnFilter(city, new FilterDescription(city) { SelectedValues = new HashSet<string> { "Oslo" } });
        var selection = new KumikoSelectionModel(target);

        state.ApplyTo(target, selection, All());

        Assert.Equal(new[] { "I00" }, selection.SelectedItems.Cast<Item>().Select(i => i.Id));
    }

    // ── Scroll ──

    private static (ScrollState Scroll, KumikoStyle Style) NewScroll(KumikoSource source)
    {
        var style = new KumikoStyle();
        var scroll = new ScrollState { ViewportWidth = 300, ViewportHeight = 200 };
        KumikoScroller.RefreshContentExtents(scroll, source, style);
        return (scroll, style);
    }

    [Fact]
    public void Scroll_RoundTripsOffsetsAndTheFirstVisibleItem()
    {
        var source = NewSource();
        var (scroll, style) = NewScroll(source);
        scroll.ScrollTo(0, 7 * style.RowHeight);

        var state = RoundTrip(KumikoLayoutState.Capture(source, null, scroll, style, All()));
        Assert.Equal(7 * style.RowHeight, state.Scroll!.OffsetY);
        Assert.Equal("I07", state.Scroll.FirstVisibleKey);

        var target = NewSource();
        var (targetScroll, targetStyle) = NewScroll(target);
        state.Scroll.ApplyTo(targetScroll, target, targetStyle, All());

        Assert.Equal(7 * style.RowHeight, targetScroll.OffsetY);
    }

    [Fact]
    public void Scroll_KeepsTheSameItemOnTop_WhenTheOrderChanged()
    {
        var source = NewSource();
        var (scroll, style) = NewScroll(source);
        scroll.ScrollTo(0, 7 * style.RowHeight);
        var state = KumikoLayoutState.Capture(source, null, scroll, style, All());

        var items = NewItems();
        var target = NewSource(items);
        target.SetSort(target.Columns.Single(c => c.PropertyName == "Id"), KumikoSortDirection.Descending, 1);
        var (targetScroll, targetStyle) = NewScroll(target);
        state.Scroll!.ApplyTo(targetScroll, target, targetStyle, All());

        int row = target.IndexOfItem(items[7]);
        Assert.Equal(Math.Min(targetScroll.MaxOffsetY, row * targetStyle.RowHeight), targetScroll.OffsetY);
    }

    [Fact]
    public void Scroll_WithoutASelector_KeepsOnlyTheOffsets()
    {
        var source = NewSource();
        var (scroll, style) = NewScroll(source);
        scroll.ScrollTo(12, 5 * style.RowHeight);

        var state = KumikoLayoutState.Capture(source, null, scroll, style,
            new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.Scroll });

        Assert.Null(state.Scroll!.FirstVisibleKey);
        Assert.Equal(5 * style.RowHeight, state.Scroll.OffsetY);
        Assert.Equal(12, state.Scroll.OffsetX);
    }

    [Fact]
    public void Scroll_AnAnchorThatIsGone_FallsBackToTheOffset_AndClampsToTheContent()
    {
        var target = NewSource();
        var (scroll, style) = NewScroll(target);
        var saved = new KumikoScrollLayoutState { OffsetX = 0, OffsetY = 3 * style.RowHeight, FirstVisibleKey = "I99" };
        saved.ApplyTo(scroll, target, style, All());
        Assert.Equal(3 * style.RowHeight, scroll.OffsetY);

        new KumikoScrollLayoutState { OffsetX = 0, OffsetY = 1_000_000 }.ApplyTo(scroll, target, style, All());
        Assert.Equal(scroll.MaxOffsetY, scroll.OffsetY);
    }

    // ── Summaries ──

    [Fact]
    public void Summaries_RoundTripTableAndGroupRows()
    {
        var source = NewSource();
        source.AddTableSummaryRow(new TableSummaryRow("Totals", SummaryPosition.Top)
        {
            Title = "All",
            Columns = { new SummaryColumnDescription("Age", SummaryType.Sum, "N0") { Label = "Sum: " }, new SummaryColumnDescription("Id", SummaryType.Count) },
        });
        source.AddGroupSummaryRow(new GroupSummaryRow("Per group")
        {
            Title = "Group",
            Levels = GroupSummaryLevels.All,
            Columns = { new SummaryColumnDescription("Age", SummaryType.Average) },
        });
        source.AddGroupDescription(new GroupDescription("City"));

        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));

        var target = NewSource();
        state.ApplyTo(target, All());

        var table = Assert.Single(target.TableSummaryRows);
        Assert.Equal(("Totals", SummaryPosition.Top, "All"), (table.Name, table.Position, table.Title));
        Assert.Equal(new[] { ("Age", SummaryType.Sum, "N0", "Sum: "), ("Id", SummaryType.Count, null, null) },
            table.Columns.Select(c => (c.PropertyName, c.SummaryType, c.Format, c.Label)));
        var group = Assert.Single(target.GroupSummaryRows);
        Assert.Equal(("Per group", GroupSummaryLevels.All), (group.Name, group.Levels));
        Assert.Equal(SummaryType.Average, group.Columns.Single().SummaryType);
        Assert.Equal(1, target.TopSummaryCount);
        Assert.True(target.ComputedTopSummaries.Count > 0);
    }

    [Fact]
    public void Summaries_ACustomAggregateIsKeptOnlyWhenTheGridHasItsRow()
    {
        Func<IReadOnlyList<object?>, object?> product = values => values.Count;
        var source = NewSource();
        source.AddTableSummaryRow(new TableSummaryRow("Totals")
        {
            Columns =
            {
                new SummaryColumnDescription("Age", SummaryType.Custom) { CustomAggregate = product, Label = "N: " },
                new SummaryColumnDescription("Age", SummaryType.Max),
            },
        });
        var state = RoundTrip(KumikoLayoutState.Capture(source, All()));
        Assert.Equal(2, state.TableSummaryRows!.Single().Columns.Count);

        var withRow = NewSource();
        withRow.AddTableSummaryRow(new TableSummaryRow("Totals")
        {
            Columns = { new SummaryColumnDescription("Age", SummaryType.Custom) { CustomAggregate = product } },
        });
        state.ApplyTo(withRow, All());
        var columns = withRow.TableSummaryRows.Single().Columns;
        Assert.Equal(2, columns.Count);
        Assert.Same(product, columns[0].CustomAggregate);
        Assert.Equal("N: ", columns[0].Label);

        var without = NewSource();
        state.ApplyTo(without, All());
        Assert.Equal(new[] { SummaryType.Max }, without.TableSummaryRows.Single().Columns.Select(c => c.SummaryType));
    }

    [Fact]
    public void Summaries_AnEmptyListClearsTheRows_ANullListKeepsThem()
    {
        var target = NewSource();
        target.AddTableSummaryRow(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        var options = new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.Summaries };

        new KumikoLayoutState { Columns = null, Groups = null }.ApplyTo(target, options);
        Assert.Single(target.TableSummaryRows);

        new KumikoLayoutState { Columns = null, Groups = null, TableSummaryRows = new() }.ApplyTo(target, options);
        Assert.Empty(target.TableSummaryRows);
    }

    // ── Background rebuilds ──

    [Fact]
    public async Task BackgroundRebuild_SelectionIsRestoredWhenTheViewIsPublished_ExpansionBuildsStraightIn()
    {
        using var ui = new TestUiThread();
        var items = NewItems(60);
        var (source, selection) = ui.Invoke(() =>
        {
            var s = NewSource(items, backgroundThreshold: 0);
            return (s, new KumikoSelectionModel(s));
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));

        var state = new KumikoLayoutState
        {
            Columns = null,
            Groups = new() { new KumikoGroupLayoutState { PropertyName = "City" } },
            ExpandedGroups = new()
            {
                new KumikoGroupExpansionLayoutState
                {
                    Path = new() { new KumikoGroupKeyLayoutState { PropertyName = "City", Value = "Rome", ValueKind = KumikoFilterValueKind.Text } },
                    IsExpanded = false,
                },
            },
            Selection = new KumikoSelectionLayoutState { SelectedKeys = { "I00", "I03" }, CurrentKey = "I03", CurrentColumnKey = "Age" },
        };

        var (pending, selectedAtOnce) = ui.Invoke(() =>
        {
            state.ApplyTo(source, selection, All());
            return (source.IsViewUpdatePending, selection.SelectedItems.Count);
        });
        Assert.True(pending);
        Assert.Equal(0, selectedAtOnce); // the selection waits for the view

        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        for (int i = 0; i < 500 && ui.Invoke(() => selection.SelectedItems.Count) == 0; i++)
            await Task.Delay(10); // the restore runs when the pending state ends, right behind the publish

        var (headers, selected, current) = ui.Invoke(() =>
            (Headers(source), selection.SelectedItems.Cast<Item>().Select(i => i.Id).OrderBy(i => i).ToList(), selection.CurrentItem));
        Assert.Equal(new[] { ("Lima", true), ("Oslo", true), ("Rome", false) }, headers.Select(h => (h.Key, h.Expanded)));
        Assert.Equal(new[] { "I00", "I03" }, selected);
        Assert.Same(items[3], current);
    }
}
