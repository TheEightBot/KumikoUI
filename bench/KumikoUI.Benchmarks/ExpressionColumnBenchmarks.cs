using BenchmarkDotNet.Attributes;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Benchmarks;

[KumikoGridItem]
public class OrderRow
{
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

/// <summary>
/// Sorts 100 000 rows by an expression column (#378), <c>Quantity * UnitPrice</c> evaluated by walking its parsed
/// tree through the generated accessors, against the same computation as a <see cref="KumikoColumn.ValueAccessor"/>
/// lambda and a sort by a plain bound property.
/// </summary>
[MemoryDiagnoser]
public class ExpressionColumnBenchmarks
{
    private const int Rows = 100_000;

    private KumikoSource _source = null!;
    private KumikoColumn _expression = null!;
    private KumikoColumn _accessor = null!;
    private KumikoColumn _bound = null!;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(378);
        var rows = Enumerable.Range(0, Rows)
            .Select(_ => new OrderRow { Quantity = random.Next(1, 100), UnitPrice = random.Next(1, 10_000) / 100m })
            .ToList();
        _expression = new KumikoColumn { Key = "Total", Expression = "Quantity * UnitPrice" };
        _accessor = new KumikoColumn { Key = "TotalLambda", ValueAccessor = static o => ((OrderRow)o).Quantity * ((OrderRow)o).UnitPrice };
        _bound = new KumikoColumn { PropertyName = nameof(OrderRow.UnitPrice) };
        _source = new KumikoSource();
        _source.SetColumns(new[] { _expression, _accessor, _bound });
        _source.SetItems(rows);
    }

    [Benchmark(Baseline = true)]
    public void Sort_BoundProperty() => Sort(_bound);

    [Benchmark]
    public void Sort_ValueAccessor() => Sort(_accessor);

    [Benchmark]
    public void Sort_Expression() => Sort(_expression);

    private void Sort(KumikoColumn column)
    {
        _source.SetSort(column, KumikoSortDirection.Ascending);
        _source.SetSort(column, KumikoSortDirection.None);
    }
}
