using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>One row of the Filter Popup page.</summary>
public sealed class FilterPopupRow
{
    /// <summary>The customer's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>A two-letter state code, relabeled with the state's name in the filter popup.</summary>
    public string State { get; set; } = "";

    /// <summary>A status; the popup lists Active first and hides Internal.</summary>
    public string Status { get; set; } = "";

    /// <summary>An order amount.</summary>
    public int Amount { get; set; }
}

/// <summary>
/// What the Filter Popup page shows, shared by the MAUI and Uno samples: rows, the <c>FilterValuesLoading</c> handler that
/// relabels the State column's codes and reorders and hides Status values.
/// </summary>
public static class FilterPopupDemo
{
    private static readonly string[] Names = { "Ada", "Grace", "Linus", "Margaret", "Alan", "Barbara", "Edsger", "Donald" };
    private static readonly string[] States = { "NY", "CA", "TX", "WA" };
    private static readonly string[] Statuses = { "Archived", "Active", "Pending", "Internal", "Active" };

    private static readonly Dictionary<string, string> StateNames = new()
    {
        ["NY"] = "New York", ["CA"] = "California", ["TX"] = "Texas", ["WA"] = "Washington",
    };

    /// <summary>Builds the page's rows.</summary>
    public static List<FilterPopupRow> CreateRows() =>
        Enumerable.Range(1, 60).Select(i => new FilterPopupRow
        {
            Name = $"{Names[i % Names.Length]} {i}",
            State = States[i % States.Length],
            Status = Statuses[i % Statuses.Length],
            Amount = i * 17 % 900,
        }).ToList();

    /// <summary>
    /// The <c>FilterValuesLoading</c> handler: State shows "New York" for "NY" (the filter still holds the code), Status
    /// lists Active first then the rest as they are, without Internal.
    /// </summary>
    /// <param name="sender">The data source.</param>
    /// <param name="e">The value list being built.</param>
    public static void OnFilterValuesLoading(object? sender, KumikoFilterValuesLoadingEventArgs e)
    {
        switch (e.Column.PropertyName)
        {
            case nameof(FilterPopupRow.State):
                foreach (var value in e.Values)
                    if (StateNames.TryGetValue(value.Value, out var name))
                        value.DisplayText = name;
                break; // the popup sorts by the new text

            case nameof(FilterPopupRow.Status):
                for (int i = e.Values.Count - 1; i >= 0; i--)
                    if (e.Values[i].Value == "Internal")
                        e.Values.RemoveAt(i);
                var active = e.Values.FirstOrDefault(v => v.Value == "Active");
                if (active != null)
                {
                    e.Values.Remove(active);
                    e.Values.Insert(0, active);
                }
                e.KeepOrder = true; // Active first, then the order the popup would have used
                break;
        }
    }
}
