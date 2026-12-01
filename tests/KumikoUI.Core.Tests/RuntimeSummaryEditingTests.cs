using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>Choosing a column's summary aggregates at runtime (#407): the source API and the menu entries.</summary>
public class RuntimeSummaryEditingTests
{
    private sealed class Line
    {
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime When { get; set; }
    }

    private static (KumikoSource Source, KumikoColumn Amount, KumikoColumn Name, KumikoColumn When) Build()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        var amount = new KumikoColumn { Header = "Amount", PropertyName = "Amount", ColumnType = KumikoColumnType.Numeric, Format = "N1" };
        var name = new KumikoColumn { Header = "Name", PropertyName = "Name" };
        var when = new KumikoColumn { Header = "When", PropertyName = "When", ColumnType = KumikoColumnType.Date };
        source.SetColumns(new[] { name, amount, when });
        source.SetItems(new List<Line>
        {
            new() { Name = "a", Amount = 10m, When = new DateTime(2026, 1, 1) },
            new() { Name = "b", Amount = 20m, When = new DateTime(2026, 2, 1) },
            new() { Name = "a", Amount = 30m, When = new DateTime(2026, 3, 1) },
        });
        return (source, amount, name, when);
    }

    private static int CountRebuilds(KumikoSource source, Action act)
    {
        int rebuilds = 0;
        source.ViewChanged += (_, e) => { if (e.Kind == KumikoViewChangeKind.Rebuild) rebuilds++; };
        act();
        return rebuilds;
    }

    [Theory]
    [InlineData(SummaryType.Sum, 60.0)]
    [InlineData(SummaryType.Average, 20.0)]
    [InlineData(SummaryType.Count, 3.0)]
    [InlineData(SummaryType.Min, 10.0)]
    [InlineData(SummaryType.Max, 30.0)]
    [InlineData(SummaryType.StdDev, 10.0)]
    [InlineData(SummaryType.VarPop, 200.0 / 3.0)]
    [InlineData(SummaryType.DistinctCount, 3.0)]
    public void AddingAType_ShowsItInTheBottomRow_AndRemovingItHidesIt(SummaryType type, double expected)
    {
        var (source, amount, _, _) = Build();

        Assert.True(source.SetColumnSummary(amount, type, true));

        var row = Assert.Single(source.ComputedBottomSummaries);
        Assert.Equal(expected, Convert.ToDouble(row.GetRawValue("Amount", type)), 6);
        Assert.True(source.HasColumnSummary(amount, type));

        Assert.True(source.SetColumnSummary(amount, type, false));
        Assert.False(source.HasColumnSummary(amount, type));
        Assert.Empty(source.ComputedBottomSummaries);
    }

    [Fact]
    public void FirstAdd_CreatesTheDefaultBottomRow_AndLaterAddsReuseIt()
    {
        var (source, amount, name, _) = Build();

        source.SetColumnSummary(amount, SummaryType.Sum, true);
        source.SetColumnSummary(name, SummaryType.Count, true);

        var row = Assert.Single(source.TableSummaryRows);
        Assert.Equal(KumikoSource.DefaultEditableSummaryRowName, row.Name);
        Assert.Equal(SummaryPosition.Bottom, row.Position);
        Assert.Equal(2, row.Columns.Count);
    }

    [Fact]
    public void WithoutAName_TheFirstBottomRowIsUsed_AndTopRowsAreSkipped()
    {
        var (source, amount, _, _) = Build();
        source.AddTableSummaryRow(new TableSummaryRow("Top", SummaryPosition.Top));
        source.AddTableSummaryRow(new TableSummaryRow("Totals"));

        source.SetColumnSummary(amount, SummaryType.Max, true);

        Assert.Empty(source.TableSummaryRows[0].Columns);
        Assert.Single(source.TableSummaryRows[1].Columns);
        Assert.Equal(2, source.TableSummaryRows.Count);
    }

    [Fact]
    public void EditableSummaryRowName_PicksTheRow_OrCreatesItWhenMissing()
    {
        var (source, amount, _, _) = Build();
        source.AddTableSummaryRow(new TableSummaryRow("Totals"));
        source.AddTableSummaryRow(new TableSummaryRow("Mine"));
        source.EditableSummaryRowName = "Mine";

        source.SetColumnSummary(amount, SummaryType.Sum, true);
        Assert.Empty(source.TableSummaryRows[0].Columns);
        Assert.Single(source.TableSummaryRows[1].Columns);

        source.EditableSummaryRowName = "Other";
        Assert.False(source.HasColumnSummary(amount, SummaryType.Sum));
        source.SetColumnSummary(amount, SummaryType.Min, true);
        Assert.Equal("Other", source.TableSummaryRows[^1].Name);
        Assert.Equal(3, source.TableSummaryRows.Count);
    }

    [Fact]
    public void AddedSummary_HasNoLabel_AndTakesTheColumnFormatOnlyForValuesInItsUnit()
    {
        var (source, amount, _, _) = Build();
        source.SetColumnSummary(amount, SummaryType.Sum, true);
        source.SetColumnSummary(amount, SummaryType.Count, true);

        var columns = source.TableSummaryRows[0].Columns;
        Assert.Null(columns[0].Label);
        Assert.Equal("N1", columns[0].Format);
        Assert.Null(columns[1].Format);
        Assert.Contains("Sum: 60.0", source.ComputedBottomSummaries[0].Values["Amount"]);
    }

    [Fact]
    public void OneChange_RequestsOneRebuild_AndANoOpNone()
    {
        var (source, amount, _, _) = Build();

        Assert.Equal(1, CountRebuilds(source, () => source.SetColumnSummary(amount, SummaryType.Sum, true)));
        Assert.Equal(0, CountRebuilds(source, () => Assert.False(source.SetColumnSummary(amount, SummaryType.Sum, true))));
        Assert.Equal(0, CountRebuilds(source, () => Assert.False(source.SetColumnSummary(amount, SummaryType.Max, false))));
        Assert.Equal(1, CountRebuilds(source, () =>
            source.ReplaceColumnSummaries(amount, new[] { SummaryType.Average, SummaryType.Max, SummaryType.Min })));
        Assert.Equal(1, CountRebuilds(source, () => Assert.True(source.ClearColumnSummaries(amount))));
    }

    [Fact]
    public void SummaryChanged_ReportsEachChange_AfterTheView_IsRebuilt()
    {
        var (source, amount, _, _) = Build();
        var events = new List<KumikoSummaryChangedEventArgs>();
        int bottomRowsSeen = -1;
        source.SummaryChanged += (_, e) =>
        {
            events.Add(e);
            bottomRowsSeen = source.ComputedBottomSummaries.Count;
        };

        source.SetColumnSummary(amount, SummaryType.Sum, true);
        var added = Assert.Single(events);
        Assert.Same(amount, added.Column);
        Assert.Equal(SummaryType.Sum, added.Type);
        Assert.True(added.Enabled);
        Assert.True(added.RowCreated);
        Assert.Equal(KumikoSource.DefaultEditableSummaryRowName, added.RowName);
        Assert.Equal(1, bottomRowsSeen);

        events.Clear();
        source.SetColumnSummary(amount, SummaryType.Sum, true); // already there: no event
        Assert.Empty(events);

        source.SetColumnSummary(amount, SummaryType.Sum, false);
        var removed = Assert.Single(events);
        Assert.False(removed.Enabled);
        Assert.True(removed.RowRemoved);
        Assert.Empty(source.TableSummaryRows);
    }

    [Fact]
    public void ARowTheAppDefined_IsKeptWhenItsLastAggregateIsRemoved()
    {
        var (source, amount, _, _) = Build();
        var row = new TableSummaryRow("Totals") { Title = "Totals" };
        source.AddTableSummaryRow(row);
        source.SetColumnSummary(amount, SummaryType.Sum, true);

        source.SetColumnSummary(amount, SummaryType.Sum, false);

        Assert.Same(row, Assert.Single(source.TableSummaryRows));
        Assert.Empty(row.Columns);
    }

    [Fact]
    public void ReplaceAndClear_OnlyTouchTheColumnsBuiltInAggregates()
    {
        var (source, amount, name, _) = Build();
        var row = new TableSummaryRow("Totals");
        row.Columns.Add(new SummaryColumnDescription("Amount", SummaryType.Custom) { CustomAggregate = _ => 1 });
        row.Columns.Add(new SummaryColumnDescription("Amount", SummaryType.Sum));
        source.AddTableSummaryRow(row);
        source.SetColumnSummary(name, SummaryType.Count, true);

        source.ReplaceColumnSummaries(amount, new[] { SummaryType.Average });
        Assert.Equal(new[] { SummaryType.Average }, source.GetColumnSummaries(amount));
        Assert.Contains(row.Columns, c => c.SummaryType == SummaryType.Custom);

        source.ClearColumnSummaries(amount);
        Assert.Empty(source.GetColumnSummaries(amount));
        Assert.Contains(row.Columns, c => c.SummaryType == SummaryType.Custom);
        Assert.True(source.HasColumnSummary(name, SummaryType.Count));
    }

    [Fact]
    public void ReplaceKeepsExistingOrder_AndAppendsNewOnes()
    {
        var (source, amount, _, _) = Build();
        source.SetColumnSummary(amount, SummaryType.Max, true);
        source.SetColumnSummary(amount, SummaryType.Min, true);

        source.ReplaceColumnSummaries(amount, new[] { SummaryType.Sum, SummaryType.Min, SummaryType.Max });

        Assert.Equal(new[] { SummaryType.Max, SummaryType.Min, SummaryType.Sum }, source.GetColumnSummaries(amount));
    }

    [Fact]
    public void AllowedTypes_FollowTheColumnType_AndAnOverride()
    {
        var (source, amount, name, when) = Build();
        Assert.Equal(KumikoSummaryTypes.All, amount.EffectiveAllowedSummaries);
        Assert.Equal(KumikoSummaryTypes.Count | KumikoSummaryTypes.Min | KumikoSummaryTypes.Max | KumikoSummaryTypes.DistinctCount,
            when.EffectiveAllowedSummaries);
        Assert.Equal(KumikoSummaryTypes.Count | KumikoSummaryTypes.DistinctCount, name.EffectiveAllowedSummaries);

        Assert.False(source.SetColumnSummary(name, SummaryType.Sum, true));
        Assert.False(source.SetColumnSummary(when, SummaryType.Average, true));
        Assert.True(source.SetColumnSummary(when, SummaryType.Max, true));

        amount.AllowedSummaries = KumikoSummaryTypes.Sum | KumikoSummaryTypes.Average;
        Assert.False(source.SetColumnSummary(amount, SummaryType.Max, true));
        Assert.True(source.SetColumnSummary(amount, SummaryType.Average, true));

        amount.AllowedSummaries = KumikoSummaryTypes.None;
        Assert.False(source.SetColumnSummary(amount, SummaryType.Sum, true));
        Assert.True(source.SetColumnSummary(amount, SummaryType.Average, false)); // removing is always allowed
        Assert.False(source.SetColumnSummary(amount, SummaryType.Custom, true));
    }

    [Fact]
    public void AColumnWithoutAPropertyName_CannotBeSummarized()
    {
        var (source, _, _, _) = Build();
        var computed = new KumikoColumn { Header = "Calc", ColumnType = KumikoColumnType.Numeric, ValueAccessor = _ => 1 };

        Assert.Equal(KumikoSummaryTypes.None, computed.EffectiveAllowedSummaries);
        Assert.False(source.SetColumnSummary(computed, SummaryType.Sum, true));
        Assert.False(source.HasColumnSummary(computed, SummaryType.Sum));
        Assert.Empty(source.TableSummaryRows);
        Assert.Empty(KumikoSummaryMenu.CreateItems(source, computed));
    }

    [Fact]
    public void ApplyingALayout_DoesNotClearRuntimeSummaries()
    {
        var (source, amount, _, _) = Build();
        var saved = KumikoLayoutState.Capture(source);
        source.SetColumnSummary(amount, SummaryType.Sum, true);

        saved.ApplyTo(source);

        Assert.True(source.HasColumnSummary(amount, SummaryType.Sum));
        Assert.Single(source.ComputedBottomSummaries);
    }

    [Fact]
    public void Arguments_AreChecked()
    {
        var (source, amount, _, _) = Build();
        Assert.Throws<ArgumentNullException>(() => source.SetColumnSummary(null!, SummaryType.Sum, true));
        Assert.Throws<ArgumentNullException>(() => source.HasColumnSummary(null!, SummaryType.Sum));
        Assert.Throws<ArgumentNullException>(() => source.ReplaceColumnSummaries(amount, null!));
        Assert.Throws<ArgumentNullException>(() => KumikoSummaryMenu.CreateItems(null!, amount));
        Assert.Throws<ArgumentNullException>(() => KumikoSummaryMenu.CreateItems(source, null!));
    }

    [Fact]
    public void MenuItems_ListTheAllowedTypes_WithCheckStateAndCaption()
    {
        var (source, amount, _, when) = Build();
        source.SetColumnSummary(amount, SummaryType.Average, true);

        var items = KumikoSummaryMenu.CreateItems(source, amount);

        Assert.True(items[0].IsSeparator);
        Assert.Equal(KumikoSummaryMenu.CaptionKey, items[1].Key);
        Assert.Equal("Summaries", items[1].Text);
        Assert.False(items[1].IsEnabled);
        var sum = items.Single(i => i.Key == KumikoSummaryMenu.KeyFor(SummaryType.Sum));
        var avg = items.Single(i => i.Key == "Summary.Average");
        Assert.Equal("Sum", sum.Text);
        Assert.False(sum.IsChecked);
        Assert.True(avg.IsChecked);
        Assert.Equal(2 + 10 + 1, items.Count);
        Assert.True(items[^1].IsEnabled);
        Assert.Equal(KumikoSummaryMenu.NoneKey, items[^1].Key);

        var dateItems = KumikoSummaryMenu.CreateItems(source, when);
        Assert.Equal(2 + 4 + 1, dateItems.Count);
        Assert.False(dateItems[^1].IsEnabled); // nothing to clear
    }

    [Fact]
    public void MenuItems_Toggle_AndClear()
    {
        var (source, amount, _, _) = Build();
        var items = KumikoSummaryMenu.CreateItems(source, amount);

        items.Single(i => i.Key == "Summary.Max").Action!();
        items.Single(i => i.Key == "Summary.Min").Action!();
        Assert.Equal(new[] { SummaryType.Max, SummaryType.Min }, source.GetColumnSummaries(amount));

        items.Single(i => i.Key == "Summary.Max").Action!(); // toggles off
        Assert.Equal(new[] { SummaryType.Min }, source.GetColumnSummaries(amount));

        KumikoSummaryMenu.CreateItems(source, amount).Single(i => i.Key == KumikoSummaryMenu.NoneKey).Action!();
        Assert.Empty(source.GetColumnSummaries(amount));
        Assert.Empty(source.TableSummaryRows);
    }

    [Fact]
    public void MenuLabels_FollowTheLocalizedStrings()
    {
        var (source, amount, _, _) = Build();
        source.Strings = new KumikoStrings { SummarySum = "Summe: ", SummaryMenu = "Zusammenfassungen", SummaryNone = "Keine" };

        var items = KumikoSummaryMenu.CreateItems(source, amount);

        Assert.Equal("Zusammenfassungen", items[1].Text);
        Assert.Equal("Summe", items.Single(i => i.Key == "Summary.Sum").Text);
        Assert.Equal("Keine", items[^1].Text);
    }
}
