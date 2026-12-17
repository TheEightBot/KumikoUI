using System.Text.Json;
using System.Text.Json.Serialization;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Data.Tests;

/// <summary>
/// Code an app written against 1.0.0 may hold over stable types. This project sees KumikoUI.Core as an app does (no
/// internals) and suppresses no KUMIKOEXP id, so an experimental member that reaches such code fails the build here.
/// Never add a suppression: API on a stable type that generated or exhaustive code names cannot be experimental.
/// </summary>
public class AppCompatibilityTests
{
    private static KumikoLayoutState Layout() => new()
    {
        Columns = [new KumikoColumnLayoutState { Key = "Name", Width = 120 }],
        DefaultGroupExpanded = false,
        ExpandedGroups = [new() { IsExpanded = true, Path = [new() { Value = "42", ValueKind = KumikoFilterValueKind.Text }] }],
    };

    [Fact]
    public void AnAppsOwnJsonContext_OverTheLayout_KeepsEveryPart()
    {
        string json = JsonSerializer.Serialize(Layout(), AppJsonContext.Default.KumikoLayoutState);
        var read = JsonSerializer.Deserialize(json, AppJsonContext.Default.KumikoLayoutState)!;
        Assert.Equal(Layout().ToJson(), read.ToJson());
        Assert.Equal(Layout().ToJson(), KumikoLayoutState.FromJson(Layout().ToJson()).ToJson());

        var settings = new AppSettings { Layouts = { ["orders"] = Layout() } };
        json = JsonSerializer.Serialize(settings, AppJsonContext.Default.AppSettings);
        Assert.Equal(Layout().ToJson(), JsonSerializer.Deserialize(json, AppJsonContext.Default.AppSettings)!.Layouts["orders"].ToJson());
    }

    [Fact]
    public void HitRegions_CanBeNamedInAnExhaustiveSwitch_AndSerialized()
    {
        foreach (var region in Enum.GetValues<HitRegion>())
        {
            Assert.Equal(region.ToString(), Name(region));
            Assert.Equal(region, Enum.Parse<HitRegion>(Name(region)));
            var hit = new KumikoHitTestResult { Region = region };
            string json = JsonSerializer.Serialize(hit.Region, AppJsonContext.Default.HitRegion);
            Assert.Equal(region, JsonSerializer.Deserialize(json, AppJsonContext.Default.HitRegion));
        }
    }

    private static string Name(HitRegion region) => region switch
    {
        HitRegion.None => "None",
        HitRegion.Cell => "Cell",
        HitRegion.HeaderCell => "HeaderCell",
        HitRegion.HeaderResizeGrip => "HeaderResizeGrip",
        HitRegion.HeaderFilterIcon => "HeaderFilterIcon",
        HitRegion.RowDragHandle => "RowDragHandle",
        HitRegion.EmptyArea => "EmptyArea",
        HitRegion.GroupHeaderRow => "GroupHeaderRow",
        HitRegion.GroupChevron => "GroupChevron",
        HitRegion.GroupPanelChip => "GroupPanelChip",
        HitRegion.GroupPanelChipRemove => "GroupPanelChipRemove",
        HitRegion.GroupSummaryRow => "GroupSummaryRow",
        HitRegion.TableSummaryRow => "TableSummaryRow",
        HitRegion.VerticalScrollBarThumb => "VerticalScrollBarThumb",
        HitRegion.VerticalScrollBarTrack => "VerticalScrollBarTrack",
        HitRegion.HorizontalScrollBarThumb => "HorizontalScrollBarThumb",
        HitRegion.HorizontalScrollBarTrack => "HorizontalScrollBarTrack",
        HitRegion.HeaderMenuButton => "HeaderMenuButton",
        HitRegion.LoadMoreRow => "LoadMoreRow",
        HitRegion.SwipeItem => "SwipeItem",
        HitRegion.FilterRowCell => "FilterRowCell",
        HitRegion.FilterRowOperator => "FilterRowOperator",
        HitRegion.FilterRowClear => "FilterRowClear",
        HitRegion.BandHeader => "BandHeader",
        HitRegion.BandResizeGrip => "BandResizeGrip",
        HitRegion.FilterPanel => "FilterPanel",
        HitRegion.FilterPanelClearAll => "FilterPanelClearAll",
        HitRegion.NewItemRow => "NewItemRow",
        HitRegion.TreeExpander => "TreeExpander",
        HitRegion.SelectAllCorner => "SelectAllCorner",
        HitRegion.RowDetailsToggle => "RowDetailsToggle",
        HitRegion.RowDetails => "RowDetails",
        HitRegion.RowResizeGrip => "RowResizeGrip",
        HitRegion.Pager => "Pager",
        HitRegion.FrozenDivider => "FrozenDivider",
        _ => throw new ArgumentOutOfRangeException(nameof(region), region, "a new HitRegion: name it here"),
    };
}

/// <summary>What an app keeps its own settings in.</summary>
public sealed class AppSettings
{
    /// <summary>The saved layout of each grid.</summary>
    public Dictionary<string, KumikoLayoutState> Layouts { get; set; } = new();
}

[JsonSerializable(typeof(KumikoLayoutState))]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(HitRegion))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
