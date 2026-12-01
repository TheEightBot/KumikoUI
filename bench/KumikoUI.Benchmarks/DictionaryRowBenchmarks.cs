using BenchmarkDotNet.Attributes;
using KumikoUI.Core.Models;

namespace KumikoUI.Benchmarks;

/// <summary>
/// Dictionary rows (#361, spec #107 section 8.9) against generated POCO accessors: a cell read with the key present
/// (target: within 4x of the generated read, no allocations), a read of a missing key, which scans 20 keys ignoring
/// case (target: under 400 ns per read, no allocations), and a sort of 100K rows by a numeric key (target: within 3x of
/// the POCO sort).
/// </summary>
[MemoryDiagnoser]
public class DictionaryRowBenchmarks
{
    private const int Rows = 10_000;
    private const int SortRows = 100_000;

    private KumikoSource _generated = null!;
    private KumikoSource _dictionary = null!;
    private KumikoColumn _generatedAge = null!;
    private KumikoColumn _dictionaryAge = null!;
    private KumikoColumn _dictionaryMissing = null!;
    private KumikoSource _generatedSort = null!;
    private KumikoSource _dictionarySort = null!;
    private KumikoColumn _generatedSortAge = null!;
    private KumikoColumn _dictionarySortAge = null!;

    private static Dictionary<string, object?> Row(int i)
    {
        var row = new Dictionary<string, object?> { ["Name"] = $"R{i}", ["Age"] = Rows - i };
        for (int k = row.Count; k < 20; k++)
            row[$"Field{k}"] = k;
        return row;
    }

    [GlobalSetup]
    public void Setup()
    {
        _generatedAge = new KumikoColumn { PropertyName = "Age" };
        _generated = new KumikoSource();
        _generated.SetColumns(new[] { _generatedAge });
        _generated.SetItems(Enumerable.Range(0, Rows).Select(i => new GeneratedRow { Name = $"R{i}", Age = Rows - i }).ToList());

        _dictionaryAge = new KumikoColumn { PropertyName = "Age" };
        _dictionaryMissing = new KumikoColumn { PropertyName = "Missing" };
        _dictionary = new KumikoSource();
        _dictionary.SetColumns(new[] { _dictionaryAge, _dictionaryMissing });
        _dictionary.SetItems(Enumerable.Range(0, Rows).Select(Row).ToList());

        _generatedSortAge = new KumikoColumn { PropertyName = "Age" };
        _generatedSort = new KumikoSource();
        _generatedSort.SetColumns(new[] { _generatedSortAge });
        _generatedSort.SetItems(Enumerable.Range(0, SortRows).Select(i => new GeneratedRow { Age = (i * 7919) % SortRows }).ToList());

        _dictionarySortAge = new KumikoColumn { PropertyName = "Age" };
        _dictionarySort = new KumikoSource();
        _dictionarySort.SetColumns(new[] { _dictionarySortAge });
        _dictionarySort.SetItems(Enumerable.Range(0, SortRows)
            .Select(i => new Dictionary<string, object?> { ["Age"] = (i * 7919) % SortRows })
            .ToList());
    }

    [Benchmark(Baseline = true)]
    public long Read_Generated() => Sum(_generated, _generatedAge);

    [Benchmark]
    public long Read_DictionaryKeyPresent() => Sum(_dictionary, _dictionaryAge);

    [Benchmark]
    public int Read_DictionaryKeyMissing()
    {
        int nulls = 0;
        for (int row = 0; row < Rows; row++)
        {
            if (_dictionary.GetCellValue(row, _dictionaryMissing) is null) nulls++;
        }
        return nulls;
    }

    [Benchmark]
    public void Sort_Generated100K()
    {
        _generatedSort.ToggleSort(_generatedSortAge);
        _generatedSort.ToggleSort(_generatedSortAge);
    }

    [Benchmark]
    public void Sort_Dictionary100K()
    {
        _dictionarySort.ToggleSort(_dictionarySortAge);
        _dictionarySort.ToggleSort(_dictionarySortAge);
    }

    private static long Sum(KumikoSource source, KumikoColumn column)
    {
        long sum = 0;
        for (int row = 0; row < Rows; row++)
            sum += (int)source.GetCellValue(row, column)!;
        return sum;
    }
}
