using BenchmarkDotNet.Attributes;
using KumikoUI.Core.Models;

namespace KumikoUI.Benchmarks;

/// <summary>
/// Client paging over 100 000 sorted rows (#345): moving to another page re-slices the view (no filter, no sort), and a
/// sort rebuilds it and cuts the first page.
/// </summary>
[MemoryDiagnoser]
public class PagingBenchmarks
{
    private KumikoSource _source = null!;
    private KumikoColumn[] _columns = null!;

    [GlobalSetup]
    public void Setup()
    {
        _columns = BenchData.CreateColumns();
        _source = new KumikoSource();
        _source.SetColumns(_columns);
        _source.SetItems(BenchData.CreateRows(100_000));
        _source.SetSort(_columns[1], KumikoSortDirection.Ascending, 1);
        _source.Paging.PageSize = 50;
    }

    [Benchmark]
    public int ChangePage()
    {
        if (!_source.Paging.GoToNext()) _source.Paging.GoToFirst();
        return _source.RowCount;
    }

    [Benchmark]
    public int SortAndShowTheFirstPage()
    {
        _source.ToggleSort(_columns[1]);
        return _source.RowCount;
    }
}
