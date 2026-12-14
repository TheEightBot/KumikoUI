using BenchmarkDotNet.Attributes;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Benchmarks;

/// <summary>
/// A virtual source of two million rows (#360): setting it reads the count and publishes the view without touching a row,
/// and reading the cells of a screen costs the same whether the rows are loaded or placeholders.
/// </summary>
[MemoryDiagnoser]
public class VirtualizationBenchmarks
{
    private const int Rows = 2_000_000;

    private sealed class Table(IReadOnlyList<object> page) : IKumikoVirtualSource
    {
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) => Task.FromResult(Rows);

        // The first page loads; the others never answer
        public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            start == 0 ? Task.FromResult(page) : new TaskCompletionSource<IReadOnlyList<object>>().Task;
    }

    private Table _table = null!;
    private KumikoColumn[] _columns = null!;
    private KumikoSource _source = null!;

    [GlobalSetup]
    public void Setup()
    {
        _table = new Table(BenchData.CreateRows(100).Cast<object>().ToArray());
        _columns = BenchData.CreateColumns();
        _source = Open();
        _source.InvalidateRange(0, 100);
    }

    private KumikoSource Open()
    {
        var source = new KumikoSource();
        source.SetColumns(_columns);
        source.VirtualSource = _table;
        return source;
    }

    [Benchmark]
    public int OpenTwoMillionRows() => Open().RowCount;

    [Benchmark]
    public int ReadAScreenOfRows() => ReadScreen(0);

    [Benchmark]
    public int ReadAScreenOfPlaceholders() => ReadScreen(Rows / 2);

    private int ReadScreen(int first)
    {
        int loaded = 0;
        for (int row = first; row < first + 40; row++)
        {
            if (!_source.IsRowLoaded(row)) continue;
            loaded++;
            foreach (var column in _columns) _source.GetCellValue(row, column);
        }
        return loaded;
    }
}
