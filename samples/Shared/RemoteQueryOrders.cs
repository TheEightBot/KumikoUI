using System.Globalization;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>
/// A pretend server for the Remote Data pages (#359), shared by the MAUI and Uno samples: it holds a few thousand orders
/// and runs the grid's query itself (sort, column filters, grouping by any column, totals and summaries), answers after
/// a delay and fails a request on demand. A real source would translate the <see cref="KumikoRemoteRequest"/> into SQL,
/// OData or a REST query instead.
/// </summary>
public sealed class RemoteQueryOrderService : IKumikoRemoteSource
{
    private static readonly string[] Customers = { "Contoso", "Fabrikam", "Northwind", "Tailspin", "Wingtip", "Litware", "Adatum", "Proseware" };
    private static readonly string[] Regions = { "North", "South", "East", "West", "Central" };

    private readonly List<RemoteOrder> _orders;

    /// <summary>Creates the server with <paramref name="count"/> orders.</summary>
    public RemoteQueryOrderService(int count = 5000)
    {
        _orders = new List<RemoteOrder>(count);
        for (int i = 0; i < count; i++)
        {
            _orders.Add(new RemoteOrder
            {
                Id = 10_000 + i,
                Customer = Customers[i * 3 % Customers.Length],
                Region = Regions[i * 7 % Regions.Length],
                Total = Math.Round(25m + i * 37 % 1900 + i % 7 * 0.25m, 2),
                Placed = new DateTime(2026, 1, 1).AddHours(-i * 5d),
            });
        }
    }

    /// <summary>The whole table, for pages that show it as local items next to the server's answers (#345).</summary>
    public IReadOnlyList<RemoteOrder> Orders => _orders;

    /// <summary>The simulated network latency.</summary>
    public TimeSpan Latency { get; set; } = TimeSpan.FromMilliseconds(700);

    /// <summary>When true, the next request fails (then the flag clears, so a retry succeeds).</summary>
    public bool FailNextRequest { get; set; }

    /// <summary>The number of requests answered so far.</summary>
    public int RequestCount { get; private set; }

    /// <inheritdoc />
    public KumikoRemoteCapabilities Capabilities =>
        KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.Group |
        KumikoRemoteCapabilities.Summaries | KumikoRemoteCapabilities.TotalCount;

    /// <inheritdoc />
    public async Task<KumikoRemoteResult> QueryAsync(KumikoRemoteRequest request, CancellationToken cancellationToken)
    {
        await Task.Delay(Latency, cancellationToken);
        RequestCount++;
        if (FailNextRequest)
        {
            FailNextRequest = false;
            throw new InvalidOperationException("The server did not answer.");
        }

        // Filter, then narrow to the requested group.
        IEnumerable<RemoteOrder> rows = _orders.Where(o => request.Query.Filters.All(f => Passes(f, o)));
        var groups = request.Query.Groups;
        for (int level = 0; level < request.GroupLevel; level++)
        {
            string property = groups[level].PropertyName;
            object? key = request.GroupPath![level];
            rows = rows.Where(o => Equals(Value(o, property), key));
        }
        var matched = rows.ToList();

        if (request.ReturnsGroups)
        {
            var level = groups[request.GroupLevel];
            var grouped = matched.GroupBy(o => Value(o, level.PropertyName));
            grouped = level.GroupSortDirection == KumikoSortDirection.Descending
                ? grouped.OrderByDescending(g => g.Key)
                : grouped.OrderBy(g => g.Key);
            return new KumikoRemoteResult
            {
                Groups = grouped.Select(g => new KumikoRemoteGroup(g.Key, g.Count()) { Summaries = Summaries(g.ToList(), request.Summaries) }).ToList(),
                TotalCount = matched.Count,
                Summaries = Summaries(matched, request.Summaries),
            };
        }

        return new KumikoRemoteResult
        {
            Items = Sort(matched, request.Query).Skip(request.Skip).Take(request.Take).ToList(),
            TotalCount = matched.Count,
            Summaries = Summaries(matched, request.Summaries),
        };
    }

    private static IEnumerable<RemoteOrder> Sort(List<RemoteOrder> rows, KumikoQuery query)
    {
        if (query.Sorts.Count == 0) return rows;
        IOrderedEnumerable<RemoteOrder>? ordered = null;
        foreach (var sort in query.Sorts)
        {
            Func<RemoteOrder, object?> key = o => Value(o, query.GetPropertyName(sort.ColumnKey));
            bool descending = sort.Direction == KumikoSortDirection.Descending;
            ordered = ordered == null
                ? descending ? rows.OrderByDescending(key) : rows.OrderBy(key)
                : descending ? ordered.ThenByDescending(key) : ordered.ThenBy(key);
        }
        return ordered!;
    }

    private static bool Passes(FilterDescription filter, RemoteOrder order)
    {
        object? value = Value(order, filter.Column.PropertyName);
        string text = value is IFormattable formattable
            ? formattable.ToString(filter.Column.Format, CultureInfo.CurrentCulture)
            : value?.ToString() ?? "";
        return filter.Evaluate(value, text);
    }

    private static IReadOnlyDictionary<string, object?> Summaries(List<RemoteOrder> rows, IReadOnlyList<SummaryColumnDescription> wanted)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var description in wanted)
        {
            var values = rows.Select(o => Value(o, description.PropertyName)).ToList();
            decimal Number(object? v) => v is IConvertible c ? c.ToDecimal(CultureInfo.InvariantCulture) : 0m;
            result[KumikoRemoteResult.SummaryKey(description)] = description.SummaryType switch
            {
                SummaryType.Count => rows.Count,
                SummaryType.Sum => values.Sum(Number),
                SummaryType.Average => rows.Count == 0 ? null : values.Average(Number),
                SummaryType.Min => values.Min(),
                SummaryType.Max => values.Max(),
                _ => null,
            };
        }
        return result;
    }

    private static object? Value(RemoteOrder order, string property) => property switch
    {
        nameof(RemoteOrder.Id) => order.Id,
        nameof(RemoteOrder.Customer) => order.Customer,
        nameof(RemoteOrder.Region) => order.Region,
        nameof(RemoteOrder.Total) => order.Total,
        nameof(RemoteOrder.Placed) => order.Placed,
        _ => null,
    };
}
