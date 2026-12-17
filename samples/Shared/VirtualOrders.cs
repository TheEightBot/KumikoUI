using System.Globalization;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>
/// A pretend API over two million orders for the Data Virtualization pages (#360), shared by the MAUI and Uno samples.
/// Orders are computed from their number, so the table itself takes no memory; a sort or a filter computes the order of the
/// rows once. Answers come after a delay, and a request fails on demand. A real source would run the
/// <see cref="KumikoQuery"/> in a database.
/// </summary>
public sealed class VirtualOrderService : IKumikoVirtualSource
{
    private static readonly string[] Customers = { "Contoso", "Fabrikam", "Northwind", "Tailspin", "Wingtip", "Litware", "Adatum", "Proseware" };
    private static readonly string[] Regions = { "North", "South", "East", "West", "Central" };

    private readonly int _count;
    private readonly object _gate = new();
    private KumikoQuery? _query;
    private Task<int[]?> _order = Task.FromResult<int[]?>(null);

    /// <summary>Creates the API with <paramref name="count"/> orders.</summary>
    public VirtualOrderService(int count = 2_000_000) => _count = count;

    /// <summary>The simulated network latency.</summary>
    public TimeSpan Latency { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>When true, the next range fails (then the flag clears, so loading it again succeeds).</summary>
    public bool FailNextRange { get; set; }

    /// <summary>The number of ranges asked for so far.</summary>
    public int RangeRequests { get; private set; }

    /// <inheritdoc />
    public async Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken)
    {
        await Task.Delay(Latency, cancellationToken);
        return (await OrderOf(query).WaitAsync(cancellationToken))?.Length ?? _count;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken)
    {
        RangeRequests++;
        await Task.Delay(Latency, cancellationToken); // canceled when the user scrolls on before the answer
        if (FailNextRange)
        {
            FailNextRange = false;
            throw new InvalidOperationException("The server did not answer.");
        }

        int[]? order = await OrderOf(query).WaitAsync(cancellationToken);
        int end = Math.Min(start + count, order?.Length ?? _count);
        var rows = new List<object>(count);
        for (int row = start; row < end; row++) rows.Add(Order(order?[row] ?? row));
        return rows;
    }

    /// <summary>The order numbers of the rows of a query, computed once per query; null without a sort or a filter.</summary>
    private Task<int[]?> OrderOf(KumikoQuery query)
    {
        lock (_gate)
        {
            if (ReferenceEquals(query, _query)) return _order;
            _query = query;
            return _order = query.IsEmpty
                ? Task.FromResult<int[]?>(null)
                : Task.Run<int[]?>(() => ComputeOrder(query));
        }
    }

    private int[] ComputeOrder(KumikoQuery query)
    {
        IEnumerable<int> rows = Enumerable.Range(0, _count);
        if (query.Filters.Count > 0) rows = rows.Where(i => Passes(query.Filters, Order(i)));
        IOrderedEnumerable<int>? ordered = null;
        foreach (var sort in query.Sorts)
        {
            Func<int, object?> key = i => Value(Order(i), query.GetPropertyName(sort.ColumnKey));
            bool descending = sort.Direction == KumikoSortDirection.Descending;
            ordered = ordered == null
                ? descending ? rows.OrderByDescending(key) : rows.OrderBy(key)
                : descending ? ordered.ThenByDescending(key) : ordered.ThenBy(key);
        }
        return (ordered ?? rows).ToArray();
    }

    private static bool Passes(IReadOnlyList<FilterDescription> filters, RemoteOrder order)
    {
        foreach (var filter in filters)
        {
            object? value = Value(order, filter.Column.PropertyName);
            string text = value is IFormattable formattable
                ? formattable.ToString(filter.Column.Format, CultureInfo.CurrentCulture)
                : value?.ToString() ?? "";
            if (!filter.Evaluate(value, text)) return false;
        }
        return true;
    }

    private static RemoteOrder Order(int i) => new()
    {
        Id = 1 + i,
        Customer = Customers[(int)(i * 3L % Customers.Length)],
        Region = Regions[(int)(i * 7L % Regions.Length)],
        Total = Math.Round(25m + i * 37L % 1900 + i % 7 * 0.25m, 2),
        Placed = new DateTime(2026, 1, 1).AddMinutes(-i * 3d),
    };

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
