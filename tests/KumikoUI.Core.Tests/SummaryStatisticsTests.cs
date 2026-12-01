using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>
/// The StdDev, StdDevPop, Var, VarPop and DistinctCount aggregates (#389): results against a two-pass reference on
/// integer, decimal, double and mixed data, skipped nulls and non-numbers, zero and one value, numerical stability,
/// table, group and caption summaries, changed values, the source's string comparison, and the shipped enum values.
/// </summary>
public class SummaryStatisticsTests
{
    private sealed class Row : INotifyPropertyChanged
    {
        private object? _value;
        private string _tag = "";
        public string Group { get; set; } = "g";

        public object? Value { get => _value; set => Set(ref _value, value); }
        public string Tag { get => _tag; set => Set(ref _tag, value); }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private static KumikoSource Build(IEnumerable<object?> values, Action<KumikoSource>? configure = null)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Value", PropertyName = "Value" },
            new KumikoColumn { Header = "Tag", PropertyName = "Tag" },
            new KumikoColumn { Header = "Group", PropertyName = "Group" },
        });
        configure?.Invoke(source);
        source.SetItems(values.Select(v => new Row { Value = v }).ToList());
        return source;
    }

    private static readonly SummaryType[] Statistics =
        { SummaryType.StdDev, SummaryType.StdDevPop, SummaryType.Var, SummaryType.VarPop };

    private static ComputedSummaryRow Table(KumikoSource source, string property, params SummaryType[] types)
    {
        var row = new TableSummaryRow("T");
        foreach (var type in types) row.Columns.Add(new SummaryColumnDescription(property, type));
        source.AddTableSummaryRow(row);
        return Assert.Single(source.ComputedBottomSummaries);
    }

    private static (double SampleVar, double PopVar) Reference(IEnumerable<double> xs)
    {
        var list = xs.ToList();
        double mean = list.Average();
        double ss = list.Sum(x => (x - mean) * (x - mean));
        return (ss / (list.Count - 1), ss / list.Count);
    }

    /// <summary>Equal to within a relative 1e-12, the rounding of a different summation order.</summary>
    private static void Near(double expected, object? actual)
    {
        double a = Assert.IsType<double>(actual);
        Assert.True(Math.Abs(a - expected) <= 1e-12 * Math.Max(1d, Math.Abs(expected)), $"expected {expected}, was {a}");
    }

    private static void AssertAll(ComputedSummaryRow row, string property, IReadOnlyList<double> reference)
    {
        var (sv, pv) = Reference(reference);
        Near(sv, row.GetRawValue(property, SummaryType.Var));
        Near(pv, row.GetRawValue(property, SummaryType.VarPop));
        Near(Math.Sqrt(sv), row.GetRawValue(property, SummaryType.StdDev));
        Near(Math.Sqrt(pv), row.GetRawValue(property, SummaryType.StdDevPop));
    }

    // ── The enum ──────────────────────────────────────────────────

    [Fact]
    public void SummaryType_KeepsItsShippedNumbers_AndAppendsTheNewMembers()
    {
        Assert.Equal(0, (int)SummaryType.Sum);
        Assert.Equal(1, (int)SummaryType.Average);
        Assert.Equal(2, (int)SummaryType.Count);
        Assert.Equal(3, (int)SummaryType.Min);
        Assert.Equal(4, (int)SummaryType.Max);
        Assert.Equal(5, (int)SummaryType.Custom);
        Assert.Equal(6, (int)SummaryType.StdDev);
        Assert.Equal(7, (int)SummaryType.StdDevPop);
        Assert.Equal(8, (int)SummaryType.Var);
        Assert.Equal(9, (int)SummaryType.VarPop);
        Assert.Equal(10, (int)SummaryType.DistinctCount);
    }

    // ── Values against a reference ────────────────────────────────

    [Fact]
    public void Integers_MatchTheReference()
    {
        var data = new[] { 2, 4, 4, 4, 5, 5, 7, 9 };
        var row = Table(Build(data.Cast<object?>()), "Value", Statistics);

        AssertAll(row, "Value", data.Select(i => (double)i).ToList());
        Assert.Equal(2d, row.GetRawValue("Value", SummaryType.StdDevPop)); // the textbook example
        Assert.Equal(4d, row.GetRawValue("Value", SummaryType.VarPop));
    }

    [Fact]
    public void Decimals_AreConvertedToDouble()
    {
        var data = new[] { 1.5m, 2.25m, 3.125m, 10m };
        var row = Table(Build(data.Cast<object?>()), "Value", Statistics);

        Assert.IsType<double>(row.GetRawValue("Value", SummaryType.StdDev));
        AssertAll(row, "Value", data.Select(d => (double)d).ToList());
    }

    [Fact]
    public void Doubles_MatchTheReference()
    {
        var data = new[] { 0.1, 0.2, 0.3, 1e3, -45.5, 7.75 };
        var row = Table(Build(data.Cast<object?>()), "Value", Statistics);

        AssertAll(row, "Value", data);
    }

    [Fact]
    public void MixedNumericTypes_AreAggregatedAsNumbers()
    {
        object?[] data = { 1, 2L, 3.5, 4f, (short)5, (byte)6, 7u, 8.25m, (sbyte)-1, (ushort)3, 9UL };
        var expected = new double[] { 1, 2, 3.5, 4, 5, 6, 7, 8.25, -1, 3, 9 };
        var row = Table(Build(data), "Value", Statistics);

        AssertAll(row, "Value", expected);
    }

    [Fact]
    public void NullsAndNonNumbers_AreSkipped()
    {
        object?[] data = { 2, null, "text", 4, DateTime.Today, 4, true, 4, 'c', 5, new object(), 5, 7, 9 };
        var row = Table(Build(data), "Value", Statistics);

        AssertAll(row, "Value", new double[] { 2, 4, 4, 4, 5, 5, 7, 9 });
    }

    // ── Edge cases ────────────────────────────────────────────────

    [Fact]
    public void NoRows_HaveNoStatistics()
    {
        var row = Table(Build(Array.Empty<object?>()), "Value", Statistics);

        foreach (var type in Statistics) Assert.Null(row.GetRawValue("Value", type));
        Assert.All(row.Aggregates, a => Assert.Equal("", a.Text.Substring(a.Label.Length)));
    }

    [Fact]
    public void OnlyNonNumbers_HaveNoStatistics()
    {
        var row = Table(Build(new object?[] { null, "a", "b" }), "Value", Statistics);

        foreach (var type in Statistics) Assert.Null(row.GetRawValue("Value", type));
    }

    [Fact]
    public void OneValue_HasZeroPopulationSpread_AndNoSampleSpread()
    {
        var row = Table(Build(new object?[] { 42 }), "Value", Statistics);

        Assert.Equal(0d, row.GetRawValue("Value", SummaryType.StdDevPop));
        Assert.Equal(0d, row.GetRawValue("Value", SummaryType.VarPop));
        Assert.Null(row.GetRawValue("Value", SummaryType.StdDev));
        Assert.Null(row.GetRawValue("Value", SummaryType.Var));
    }

    [Fact]
    public void TwoEqualValues_HaveZeroSpread()
    {
        var row = Table(Build(new object?[] { 3.3, 3.3 }), "Value", Statistics);

        foreach (var type in Statistics) Assert.Equal(0d, row.GetRawValue("Value", type));
    }

    [Fact]
    public void Variance_IsStable_WhereASumOfSquaresCancels()
    {
        // 1e9 + {4, 7, 13, 16}: the true sample variance is 30; a naive sum-of-squares loses every digit of it.
        object?[] data = { 1e9 + 4, 1e9 + 7, 1e9 + 13, 1e9 + 16 };
        var row = Table(Build(data), "Value", SummaryType.Var, SummaryType.VarPop);

        Assert.Equal(30d, (double)row.GetRawValue("Value", SummaryType.Var)!, 6);
        Assert.Equal(22.5d, (double)row.GetRawValue("Value", SummaryType.VarPop)!, 6);
    }

    [Fact]
    public void HugeValues_StayFinite_AndNeverGoNegative()
    {
        object?[] data = { 1e150, 2e150, 3e150, long.MaxValue, ulong.MaxValue };
        var row = Table(Build(data), "Value", Statistics);

        foreach (var type in Statistics)
        {
            double v = (double)row.GetRawValue("Value", type)!;
            Assert.True(double.IsFinite(v) && v >= 0, $"{type} = {v}");
        }
    }

    [Fact]
    public void ManyIdenticalValues_HaveNoNegativeOrNoisyVariance()
    {
        var row = Table(Build(Enumerable.Repeat((object?)0.1, 10_000)), "Value", Statistics);

        foreach (var type in Statistics) Assert.True((double)row.GetRawValue("Value", type)! < 1e-20);
    }

    // ── DistinctCount ─────────────────────────────────────────────

    [Fact]
    public void DistinctCount_CountsDistinctNonNullValues_OfAnyType()
    {
        object?[] data = { 1, 1, 2, null, null, "a", "a", "b", 2.5, 2.5, true, true };
        var row = Table(Build(data), "Value", SummaryType.DistinctCount);

        Assert.Equal(6, row.GetRawValue("Value", SummaryType.DistinctCount)); // 1, 2, "a", "b", 2.5, true
        Assert.Equal("Distinct: 6", row.Values["Value"]);
    }

    [Fact]
    public void DistinctCount_OfNothing_IsZero()
    {
        Assert.Equal(0, Table(Build(Array.Empty<object?>()), "Value", SummaryType.DistinctCount).GetRawValue("Value", SummaryType.DistinctCount));
        Assert.Equal(0, Table(Build(new object?[] { null, null }), "Value", SummaryType.DistinctCount).GetRawValue("Value", SummaryType.DistinctCount));
    }

    [Fact]
    public void DistinctCount_FollowsTheSourcesStringComparison()
    {
        object?[] data = { "ACME", "acme", "Acme", "Other" };

        var ignoreCase = Table(Build(data), "Value", SummaryType.DistinctCount);
        var ordinal = Table(Build(data, s => s.StringCompareOptions = CompareOptions.Ordinal), "Value", SummaryType.DistinctCount);

        Assert.Equal(2, ignoreCase.GetRawValue("Value", SummaryType.DistinctCount));
        Assert.Equal(4, ordinal.GetRawValue("Value", SummaryType.DistinctCount));
    }

    [Fact]
    public void ChangingTheStringComparison_RecomputesTheDistinctCount()
    {
        var source = Build(new object?[] { "ACME", "acme", "Other" });
        Table(source, "Value", SummaryType.DistinctCount);
        Assert.Equal(2, source.ComputedBottomSummaries[0].GetRawValue("Value", SummaryType.DistinctCount));

        source.StringCompareOptions = CompareOptions.Ordinal;

        Assert.Equal(3, source.ComputedBottomSummaries[0].GetRawValue("Value", SummaryType.DistinctCount));
    }

    // ── Labels, formats and several aggregates of one property ────

    [Fact]
    public void DefaultLabels_AndFormats_Apply()
    {
        var source = Build(new object?[] { 1, 2, 3, 4 });
        var row = new TableSummaryRow("T");
        row.Columns.Add(new SummaryColumnDescription("Value", SummaryType.StdDev, "N2"));
        row.Columns.Add(new SummaryColumnDescription("Value", SummaryType.StdDevPop, "N2"));
        row.Columns.Add(new SummaryColumnDescription("Value", SummaryType.Var, "N2"));
        row.Columns.Add(new SummaryColumnDescription("Value", SummaryType.VarPop, "N2"));
        row.Columns.Add(new SummaryColumnDescription("Value", SummaryType.DistinctCount));
        source.AddTableSummaryRow(row);

        Assert.Equal("StdDev: 1.29  |  StdDevP: 1.12  |  Var: 1.67  |  VarP: 1.25  |  Distinct: 4",
            Assert.Single(source.ComputedBottomSummaries).Values["Value"]);
    }

    [Fact]
    public void StatisticsAndSumAndDistinct_OfOneProperty_ShareOneAggregate()
    {
        var row = Table(Build(new object?[] { 1, 2, 3, 3 }), "Value",
            SummaryType.Sum, SummaryType.Var, SummaryType.DistinctCount, SummaryType.Count);

        Assert.Equal(9d, row.GetRawValue("Value", SummaryType.Sum));
        Assert.Equal(0.9166666666666666, (double)row.GetRawValue("Value", SummaryType.Var)! / 1, 10);
        Assert.Equal(3, row.GetRawValue("Value", SummaryType.DistinctCount));
        Assert.Equal(4, row.GetRawValue("Value", SummaryType.Count));
    }

    // ── Group and caption summaries ───────────────────────────────

    private static List<Row> GroupRows() => new()
    {
        new Row { Group = "A", Value = 2, Tag = "x" },
        new Row { Group = "A", Value = 4, Tag = "X" },
        new Row { Group = "A", Value = 6, Tag = "y" },
        new Row { Group = "B", Value = 10, Tag = "z" },
        new Row { Group = "B", Value = null, Tag = "z" },
        new Row { Group = "C", Value = 5, Tag = "z" },
    };

    private static KumikoSource GroupedSource(List<Row> rows)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Value", PropertyName = "Value" },
            new KumikoColumn { Header = "Tag", PropertyName = "Tag" },
            new KumikoColumn { Header = "Group", PropertyName = "Group" },
        });
        source.SetItems(rows);
        source.AddGroupDescription(new GroupDescription("Group"));
        source.AddGroupSummaryRow(new GroupSummaryRow("G")
        {
            Columns =
            {
                new SummaryColumnDescription("Value", SummaryType.StdDev),
                new SummaryColumnDescription("Value", SummaryType.VarPop),
                new SummaryColumnDescription("Tag", SummaryType.DistinctCount),
            },
        });
        source.CaptionSummary = new CaptionSummaryDescription
        {
            Columns =
            {
                new SummaryColumnDescription("Value", SummaryType.StdDevPop) { Format = "N2" },
                new SummaryColumnDescription("Tag", SummaryType.DistinctCount),
            },
        };
        return source;
    }

    [Fact]
    public void GroupSummaries_ComputePerGroup()
    {
        var source = GroupedSource(GroupRows());

        var a = Assert.Single(source.GetGroupSummaries("Group=A")!);
        Assert.Equal(2d, a.GetRawValue("Value", SummaryType.StdDev));
        Assert.Equal(8d / 3, (double)a.GetRawValue("Value", SummaryType.VarPop)!, 10);
        Assert.Equal(2, a.GetRawValue("Tag", SummaryType.DistinctCount)); // x/X count once, y

        var b = Assert.Single(source.GetGroupSummaries("Group=B")!);
        Assert.Null(b.GetRawValue("Value", SummaryType.StdDev)); // one number
        Assert.Equal(0d, b.GetRawValue("Value", SummaryType.VarPop));
        Assert.Equal(1, b.GetRawValue("Tag", SummaryType.DistinctCount));

        var c = Assert.Single(source.GetGroupSummaries("Group=C")!);
        Assert.Null(c.GetRawValue("Value", SummaryType.StdDev));
    }

    [Fact]
    public void CaptionSummaries_ComputePerGroup()
    {
        var source = GroupedSource(GroupRows());

        Assert.Equal("StdDevP: 1.63 | Distinct: 2", source.GetCaptionSummaryText("Group=A"));
        Assert.Equal("StdDevP: 0.00 | Distinct: 1", source.GetCaptionSummaryText("Group=B"));
    }

    [Fact]
    public void TableAndGroupSummaries_ShareOneSource()
    {
        var source = GroupedSource(GroupRows());
        var row = Table(source, "Value", SummaryType.Var, SummaryType.DistinctCount);

        Assert.Equal(5, row.GetRawValue("Value", SummaryType.DistinctCount)); // 2, 4, 6, 10, 5
        Assert.Equal(Reference(new double[] { 2, 4, 6, 10, 5 }).SampleVar, (double)row.GetRawValue("Value", SummaryType.Var)!, 10);
    }

    // ── A changed value ───────────────────────────────────────────

    [Fact]
    public void ChangedItemValue_RecomputesTheTableStatistics()
    {
        var rows = new List<Row>
        {
            new() { Value = 2 }, new() { Value = 4 }, new() { Value = 4 }, new() { Value = 4 },
            new() { Value = 5 }, new() { Value = 5 }, new() { Value = 7 }, new() { Value = 9 },
        };
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[] { new KumikoColumn { Header = "Value", PropertyName = "Value" } });
        source.SetItems(rows);
        source.AddTableSummaryRow(new TableSummaryRow("T")
        {
            Columns =
            {
                new SummaryColumnDescription("Value", SummaryType.StdDevPop),
                new SummaryColumnDescription("Value", SummaryType.Var),
                new SummaryColumnDescription("Value", SummaryType.DistinctCount),
                new SummaryColumnDescription("Value", SummaryType.Sum),
            },
        });
        Assert.Equal(2d, source.ComputedBottomSummaries[0].GetRawValue("Value", SummaryType.StdDevPop));
        Assert.Equal(5, source.ComputedBottomSummaries[0].GetRawValue("Value", SummaryType.DistinctCount));

        rows[0].Value = 100;
        rows[1].Value = 5;
        rows[7].Value = null;

        var expected = new double[] { 100, 5, 4, 4, 5, 5, 7 };
        var row = source.ComputedBottomSummaries[0];
        Assert.Equal(Reference(expected).SampleVar, (double)row.GetRawValue("Value", SummaryType.Var)!, 8);
        Assert.Equal(Math.Sqrt(Reference(expected).PopVar), (double)row.GetRawValue("Value", SummaryType.StdDevPop)!, 8);
        Assert.Equal(4, row.GetRawValue("Value", SummaryType.DistinctCount)); // 100, 5, 4, 7
        Assert.Equal(130d, row.GetRawValue("Value", SummaryType.Sum));
    }

    [Fact]
    public void ChangedItemValue_RecomputesTheGroupStatistics()
    {
        var rows = GroupRows();
        var source = GroupedSource(rows);

        rows[2].Value = 12;                  // A: 2, 4, 12
        rows[1].Tag = "y";                   // A tags: x, y, y
        rows[4].Value = 20;                  // B: 10, 20

        var a = Assert.Single(source.GetGroupSummaries("Group=A")!);
        Assert.Equal(Math.Sqrt(Reference(new double[] { 2, 4, 12 }).SampleVar), (double)a.GetRawValue("Value", SummaryType.StdDev)!, 8);
        Assert.Equal(2, a.GetRawValue("Tag", SummaryType.DistinctCount));
        var b = Assert.Single(source.GetGroupSummaries("Group=B")!);
        Assert.Equal(25d, (double)b.GetRawValue("Value", SummaryType.VarPop)!, 8);
        Assert.Equal($"StdDevP: {Math.Sqrt(Reference(new double[] { 2, 4, 12 }).PopVar).ToString("N2", CultureInfo.InvariantCulture)} | Distinct: 2",
            source.GetCaptionSummaryText("Group=A"));
    }
}
