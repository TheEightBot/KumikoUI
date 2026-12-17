using System.Text.Json;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>Layouts written by other versions: older ones keep what they did not know, newer ones lose only what is unknown here.</summary>
public class KumikoLayoutStateVersionTests
{
    private sealed record Row(string Name, int Age, string City);

    private static KumikoSource NewSource()
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { PropertyName = "Name" },
            new KumikoColumn { PropertyName = "Age", ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { PropertyName = "City" },
        });
        source.SetItems(new[] { new Row("Ada", 30, "Oslo"), new Row("Bob", 20, "Rome") });
        return source;
    }

    // ── Layouts of other versions ──

    [Fact]
    public void Version1_KeepsASortBySummarySetInCode_Version2WithoutOneClearsIt()
    {
        var source = NewSource();
        source.SetGroupDescriptions(new[] { new GroupDescription("City") { SortBySummary = new SummaryColumnDescription("Age", SummaryType.Sum) } });

        KumikoLayoutState.FromJson("""{"version":1,"groups":[{"propertyName":"City","sortDirection":"Descending"}]}""").ApplyTo(source);
        Assert.Equal(SummaryType.Sum, source.GroupDescriptions[0].SortBySummary?.SummaryType);
        Assert.Equal(KumikoSortDirection.Descending, source.GroupDescriptions[0].GroupSortDirection);

        KumikoLayoutState.FromJson("""{"version":2,"groups":[{"propertyName":"City"}]}""").ApplyTo(source);
        Assert.Null(source.GroupDescriptions[0].SortBySummary);
    }

    [Fact]
    public void FromJson_AnUnknownEnumValue_DropsOnlyThePartThatHoldsIt()
    {
        const string json = """
            {
              "version": 3, // a later version
              "columns": [
                { "key": "Age", "sortDirection": "Ascending", "sortOrder": 1, "width": 90, "freezeMode": "Floating",
                  "filter": { "condition1": { "numericOperator": "IsPrime", "value": "3", "valueKind": "Number" },
                              "condition2": { "numericOperator": "GreaterThan", "value": "22", "valueKind": "Number" } } },
                { "Key": "Name", "isVisible": false, "filter": { "condition1": { "value": "x", "valueKind": "Interval" } } },
                { "key": "City", "filter": { "selectedValues": ["Oslo"], "combination": "Xor",
                    "condition1": { "value": "O", "valueKind": "Text" }, "condition2": { "value": "s", "valueKind": "Text" } } },
              ],
              "groups": [ { "propertyName": "City", "sortDirection": "Random" }, { "propertyName": "Age", "sortSummaryType": "Entropy", "sortSummaryPropertyName": "Age" } ],
              "expandedGroups": [ { "path": [ { "propertyName": "Age", "value": "20", "valueKind": "Interval" } ], "isExpanded": true },
                                  { "path": [ { "propertyName": "Age", "value": "21", "valueKind": "Number" } ], "isExpanded": true } ],
              "tableSummaryRows": [ { "name": "a", "position": "Top", "columns": [ { "propertyName": "Age", "summaryType": "Entropy" }, { "propertyName": "Age", "summaryType": "Max" } ] },
                                    { "name": "b", "position": "Middle", "columns": [] } ],
              "filterExpression": { "combination": "Or", "children": [
                { "columnKey": "Age", "condition": { "numericOperator": "IsPrime", "valueKind": "Number", "value": "1" } },
                { "combination": "Xor", "children": [ { "columnKey": "Age", "condition": { "value": "1" } } ] },
                { "columnKey": "Age", "condition": { "numericOperator": "LessThan", "valueKind": "Number", "value": "25" } } ] }
            }
            """;

        var layout = KumikoLayoutState.FromJson(json);

        Assert.Equal(3, layout.Columns!.Count);
        var age = layout.Columns[0];
        Assert.Equal((90f, KumikoSortDirection.Ascending, ColumnFreezeMode.None), (age.Width!.Value, age.SortDirection, age.FreezeMode));
        Assert.Equal(NumericFilterOperator.GreaterThan, age.Filter!.Condition1!.NumericOperator); // the condition that is left
        Assert.Null(age.Filter.Condition2);
        Assert.False(layout.Columns[1].IsVisible);
        Assert.Null(layout.Columns[1].Filter);
        Assert.Equal(new[] { "Oslo" }, layout.Columns[2].Filter!.SelectedValues);
        Assert.Null(layout.Columns[2].Filter!.Condition1);
        var group = Assert.Single(layout.Groups!);
        Assert.Equal(("Age", null), (group.PropertyName, group.SortSummaryType));
        Assert.Equal("21", Assert.Single(layout.ExpandedGroups!).Path[0].Value);
        var summary = Assert.Single(layout.TableSummaryRows!);
        Assert.Equal(SummaryType.Max, Assert.Single(summary.Columns).SummaryType);
        Assert.Equal(NumericFilterOperator.LessThan, Assert.Single(layout.FilterExpression!.Children!).Condition!.NumericOperator);
    }

    [Theory]
    [InlineData("""{"columns":[{"key":"Age","width":"wide"}]}""")]
    [InlineData("""{"columns":[{"key":"Age","freezeMode":{}}]}""")]
    [InlineData("""{"columns":5,"groups":[{"sortDirection":"Random"}]}""")]
    public void FromJson_MalformedLayouts_AreStillRefused(string json) =>
        Assert.Throws<JsonException>(() => KumikoLayoutState.FromJson(json));
}
