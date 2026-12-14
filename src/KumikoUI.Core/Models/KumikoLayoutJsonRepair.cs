using System.Text.Json;
using System.Text.Json.Nodes;

namespace KumikoUI.Core.Models;

/// <summary>
/// Reads a layout that holds enum values this version does not know (one saved by a later version), by leaving out the
/// smallest part that holds each: a condition, an aggregate, a summary row, a group, or a column setting. Used only when
/// the layout cannot be read as it is.
/// </summary>
internal static class KumikoLayoutJsonRepair
{
    /// <summary>The layout without its unknown parts, or null when the text is not a JSON object.</summary>
    public static JsonObject? Repair(string json)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(json, new JsonNodeOptions { PropertyNameCaseInsensitive = true },
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject;
            if (root == null) return null;

            foreach (var column in Objects(root["columns"]))
            {
                DropUnknown<ColumnFreezeMode>(column, "freezeMode");
                DropUnknown<ColumnSizeMode>(column, "sizeMode");
                DropUnknown<KumikoSortDirection>(column, "sortDirection");
                if (column["filter"] is JsonObject filter && !RepairFilter(filter)) column.Remove("filter");
            }

            Filter(root["groups"], group =>
            {
                if (!IsKnown<KumikoSortDirection>(group["sortDirection"])) return false;
                DropUnknown<SummaryType>(group, "sortSummaryType"); // the groups sort by their key
                return true;
            });
            Filter(root["expandedGroups"], group =>
                Objects(group["path"]).All(key => IsKnown<KumikoFilterValueKind>(key["valueKind"])));
            foreach (string rows in new[] { "tableSummaryRows", "groupSummaryRows" })
            {
                Filter(root[rows], row =>
                {
                    Filter(row["columns"], aggregate => IsKnown<SummaryType>(aggregate["summaryType"]));
                    return IsKnown<SummaryPosition>(row["position"]) && IsKnown<GroupSummaryLevels>(row["levels"]);
                });
            }

            if (root["filterExpression"] is JsonObject expression && !RepairExpression(expression))
                root["filterExpression"] = new JsonObject(); // no expression
            return root;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null; // the same property twice, or a list where an object belongs
        }
    }

    /// <summary>Leave out the unknown conditions of a column filter; false when nothing of it is left.</summary>
    private static bool RepairFilter(JsonObject filter)
    {
        bool joined = IsKnown<FilterCombination>(filter["combination"]);
        if (!joined) filter.Remove("combination");

        bool first = IsKnownCondition(filter["condition1"]), second = IsKnownCondition(filter["condition2"]);
        if (!joined && filter["condition1"] != null && filter["condition2"] != null) first = second = false;
        if (!second) filter.Remove("condition2");
        if (!first)
        {
            filter.Remove("condition1");
            if (filter["condition2"] is { } left)
            {
                filter.Remove("condition2");
                filter["condition1"] = left;
            }
        }
        return filter["condition1"] != null || filter["condition2"] != null || filter["selectedValues"] != null ||
               filter["predefinedFilters"] != null;
    }

    /// <summary>Leave out the unknown nodes below <paramref name="node"/>; false when the node itself is unknown.</summary>
    private static bool RepairExpression(JsonObject node)
    {
        if (!IsKnown<FilterCombination>(node["combination"]) || !IsKnownCondition(node["condition"])) return false;
        Filter(node["children"], RepairExpression);
        return true;
    }

    private static bool IsKnownCondition(JsonNode? node) =>
        node is not JsonObject condition ||
        IsKnown<TextFilterOperator>(condition["textOperator"]) && IsKnown<NumericFilterOperator>(condition["numericOperator"]) &&
        IsKnown<DateFilterOperator>(condition["dateOperator"]) && IsKnown<KumikoFilterValueKind>(condition["valueKind"]);

    private static void DropUnknown<TEnum>(JsonObject node, string name) where TEnum : struct, Enum
    {
        if (!IsKnown<TEnum>(node[name])) node.Remove(name);
    }

    /// <summary>False for text that names no value of the enum; anything else is left to the deserializer.</summary>
    private static bool IsKnown<TEnum>(JsonNode? value) where TEnum : struct, Enum =>
        value is not JsonValue scalar || !scalar.TryGetValue(out string? text) || Enum.TryParse<TEnum>(text, ignoreCase: true, out _);

    private static IEnumerable<JsonObject> Objects(JsonNode? list) =>
        list is JsonArray array ? array.OfType<JsonObject>() : Enumerable.Empty<JsonObject>();

    /// <summary>Remove the objects of a list that <paramref name="keep"/> refuses.</summary>
    private static void Filter(JsonNode? list, Func<JsonObject, bool> keep)
    {
        if (list is not JsonArray array) return;
        for (int i = array.Count - 1; i >= 0; i--)
            if (array[i] is JsonObject item && !keep(item)) array.RemoveAt(i);
    }
}
