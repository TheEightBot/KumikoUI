using System.Globalization;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using static KumikoUI.Core.Tests.Export.ExportTests;

namespace KumikoUI.Core.Tests.Export;

public class ExportingCellTests
{
    private static KumikoSource Grouped()
    {
        var source = Source();
        source.AddGroupDescription(new GroupDescription("Dept"));
        source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) } });
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "t", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) },
        });
        return source;
    }

    private static List<List<string>> Csv(KumikoSource source, KumikoExportOptions options) =>
        Rfc4180.Parse(source.ExportToCsvString(options));

    [Fact]
    public void WithoutCallbackOrStyles_CellsHaveNoStyleAndAreNotSkipped()
    {
        var snapshot = KumikoExportSnapshot.Create(Source());
        foreach (var row in snapshot.Rows)
        {
            foreach (var cell in row.Cells)
            {
                Assert.Null(cell.Style);
                Assert.False(cell.IsSkipped);
            }
        }
    }

    [Fact]
    public void TheCallbackSeesEveryKindOfRow_AndTheFormatName()
    {
        var kinds = new HashSet<KumikoExportRowKind>();
        var formats = new HashSet<string>();
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                kinds.Add(cell.RowKind);
                formats.Add(cell.FormatName);
            },
        };
        _ = Csv(Grouped(), options);
        Assert.Equal(new[]
        {
            KumikoExportRowKind.Header, KumikoExportRowKind.Data, KumikoExportRowKind.GroupHeader,
            KumikoExportRowKind.GroupSummary, KumikoExportRowKind.TableSummary,
        }.OrderBy(k => k), kinds.OrderBy(k => k));
        Assert.Equal(new[] { "CSV" }, formats);
    }

    [Fact]
    public void ADataCellCarriesItsItemColumnAndValue()
    {
        var seen = new List<(object? Item, string? Property, object? Value, int Index)>();
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data)
                    seen.Add((cell.DataItem, cell.Column?.PropertyName, cell.Value, cell.ColumnIndex));
                else
                    Assert.Null(cell.DataItem);
            },
        };
        var people = People();
        _ = Csv(Source(people), options);
        Assert.Equal(25, seen.Count);
        var first = seen[0];
        Assert.Same(people[0], first.Item);
        Assert.Equal("Name", first.Property);
        Assert.Equal("Ada", first.Value);
        Assert.Equal(0, first.Index);
        Assert.Equal(1200.5m, seen[2].Value);
    }

    [Fact]
    public void TextChangedMasksACsvCell()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Name")
                    cell.Text = new string('*', cell.Text.Length);
            },
        };
        var rows = Csv(Source(), options);
        Assert.Equal("Name", rows[0][0]);
        Assert.Equal("***", rows[1][0]);
        Assert.Equal("**", rows[3][0]);
        Assert.Equal("Eng", rows[1][1]);
    }

    [Fact]
    public void AssigningNullTextStoresAnEmptyString()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data) cell.Text = null!;
            },
        };
        var rows = Csv(Source(), options);
        Assert.All(rows.Skip(1), r => Assert.All(r, f => Assert.Equal("", f)));
    }

    [Fact]
    public void ValueChangedRecomputesTheDisplayText()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Salary")
                    cell.Value = 5m;
            },
        };
        var rows = Csv(Source(), options);
        Assert.Equal("5.00", rows[1][2]);
    }

    [Fact]
    public void ValueChangedInRawModeRecomputesTheInvariantText()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(new[] { new Person { Name = "X", Salary = 1m } }),
            new KumikoExportOptions
            {
                ValueMode = KumikoExportValueMode.RawValue,
                ExportingCell = cell =>
                {
                    if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Salary") cell.Value = 2.5m;
                },
            });
        var data = snapshot.Rows.Where(r => r.Kind == KumikoExportRowKind.Data).Select(r => r[2]).Single();
        Assert.Equal(2.5m, data.Value);
        Assert.Equal("2.5", data.Text);
    }

    [Fact]
    public void TextChangedOnlyMakesTheValueThatText_EvenInRawMode()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(),
            new KumikoExportOptions
            {
                ValueMode = KumikoExportValueMode.RawValue,
                ExportingCell = cell =>
                {
                    if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Salary") cell.Text = "n/a";
                },
            });
        foreach (var row in snapshot.Rows.Where(r => r.Kind == KumikoExportRowKind.Data))
        {
            Assert.Equal("n/a", row[2].Value);
            Assert.Equal("n/a", row[2].Text);
        }
    }

    [Fact]
    public void BothChanged_AreKeptAsGiven()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(),
            new KumikoExportOptions
            {
                ExportingCell = cell =>
                {
                    if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Salary")
                    {
                        cell.Value = 7m;
                        cell.Text = "seven";
                    }
                },
            });
        var row = snapshot.Rows.First(r => r.Kind == KumikoExportRowKind.Data);
        Assert.Equal(7m, row[2].Value);
        Assert.Equal("seven", row[2].Text);
    }

    [Fact]
    public void SkipWritesEmptyFields_AndKeepsTheColumnStructure()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Dept") cell.Skip = true;
            },
        };
        var rows = Csv(Source(), options);
        Assert.All(rows, r => Assert.Equal(5, r.Count));
        Assert.Equal("Dept", rows[0][1]);
        Assert.All(rows.Skip(1), r => Assert.Equal("", r[1]));
        Assert.Equal("Ada", rows[1][0]);
    }

    [Fact]
    public void SkipResetsForTheNextCell()
    {
        var skipped = 0;
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                Assert.False(cell.Skip);
                if (cell.ColumnIndex == 0) { cell.Skip = true; skipped++; }
            },
        };
        _ = Csv(Source(), options);
        Assert.Equal(6, skipped);
    }

    [Fact]
    public void ASkippedCellIsFlagged_AndHasNoValueOrText()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions { ExportingCell = c => c.Skip = c.ColumnIndex == 1 });
        foreach (var row in snapshot.Rows)
        {
            Assert.True(row[1].IsSkipped);
            Assert.Null(row[1].Value);
            Assert.Equal("", row[1].Text);
            Assert.False(row[0].IsSkipped);
        }
    }

    [Fact]
    public void TheHeaderRowCanBeRewritten()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header) cell.Text = cell.Text.ToUpperInvariant();
            },
        };
        Assert.Equal(new[] { "NAME", "DEPT", "SALARY", "HIRED", "ACTIVE" }, Csv(Source(), options)[0]);
    }

    [Fact]
    public void GroupHeaderRowsHaveOneCellInTheFirstColumn()
    {
        var calls = 0;
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.GroupHeader) return;
                calls++;
                Assert.Equal(0, cell.ColumnIndex);
                Assert.Null(cell.Column);
                cell.Text = "Dept " + cell.Text;
            },
        };
        var rows = Csv(Grouped(), options);
        Assert.Equal(2, calls);
        Assert.StartsWith("Dept ", rows[1][0]);
    }

    [Fact]
    public void SummaryCellsCanBeRestyledAndRewritten()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind is KumikoExportRowKind.GroupSummary or KumikoExportRowKind.TableSummary
                    && cell.Column?.PropertyName == "Salary")
                    cell.Text = "total";
            },
        };
        var rows = Csv(Grouped(), options);
        Assert.Contains(rows, r => r.Count == 5 && r[2] == "total");
        Assert.Equal("total", rows[^1][2]);
    }

    [Fact]
    public void ChangingAValueDropsTheSummaryType()
    {
        var snapshot = KumikoExportSnapshot.Create(Grouped(), new KumikoExportOptions
        {
            ValueMode = KumikoExportValueMode.RawValue,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.TableSummary && cell.Column?.PropertyName == "Salary") cell.Value = 1m;
            },
        });
        var last = snapshot.Rows.Last();
        Assert.Equal(1m, last[2].Value);
        Assert.Null(last[2].SummaryType);
    }

    [Fact]
    public void ANoOpCallbackKeepsValuesTextAndSummaryTypes()
    {
        var plain = KumikoExportSnapshot.Create(Grouped(), new KumikoExportOptions { ValueMode = KumikoExportValueMode.RawValue });
        var hooked = KumikoExportSnapshot.Create(Grouped(), new KumikoExportOptions { ValueMode = KumikoExportValueMode.RawValue, ExportingCell = _ => { } });
        var a = plain.Rows.Select(r => r.Cells.ToArray().Select(c => (c.Value, c.Text, c.SummaryType)).ToArray()).ToList();
        var b = hooked.Rows.Select(r => r.Cells.ToArray().Select(c => (c.Value, c.Text, c.SummaryType)).ToArray()).ToList();
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++) Assert.Equal(a[i], b[i]);
    }

    [Fact]
    public void GroupKeyColumnsHaveNoGridColumn()
    {
        var seen = new List<string?>();
        var options = new KumikoExportOptions
        {
            GroupLayout = KumikoExportGroupLayout.Columns,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.ColumnIndex == 0) seen.Add(cell.Column?.PropertyName);
            },
        };
        _ = Csv(Grouped(), options);
        Assert.Equal(5, seen.Count);
        Assert.All(seen, Assert.Null);
    }

    [Fact]
    public void StylesAreOnlyCarriedWithApplyCellStyles()
    {
        var red = new KumikoCellStyle { BackgroundColor = KumikoColor.FromRgb(255, 0, 0) };
        KumikoCellStyle? Resolver(object item, KumikoColumn column) => ((Person)item).Salary > 1000m ? red : null;

        var off = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions { CellStyleResolver = Resolver });
        Assert.All(off.Rows, r => Assert.All(r.Cells.ToArray(), c => Assert.Null(c.Style)));

        var on = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions { CellStyleResolver = Resolver, ApplyCellStyles = true });
        var data = on.Rows.Where(r => r.Kind == KumikoExportRowKind.Data).Select(r => (Salary: (decimal)r[2].Value!, Style: r[0].Style)).ToList();
        Assert.All(data, d =>
        {
            if (d.Salary > 1000m) Assert.Equal(red.BackgroundColor, d.Style!.BackgroundColor);
            else Assert.Null(d.Style);
        });
    }

    [Fact]
    public void TheCellStyleOverridesTheColumnStyle_AndTheRowStyleSitsUnderBoth()
    {
        var source = Source();
        var salary = Col(source, "Salary");
        salary.CellStyle = new KumikoCellStyle { TextColor = KumikoColor.FromRgb(0, 0, 255), TextAlignment = KumikoTextAlignment.Right };
        var snapshot = KumikoExportSnapshot.Create(source, new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => column.PropertyName == "Salary"
                ? new KumikoCellStyle { TextColor = KumikoColor.FromRgb(255, 0, 0) }
                : null,
            RowStyleResolver = item => new KumikoRowStyle
            {
                BackgroundColor = KumikoColor.FromRgb(1, 2, 3),
                TextColor = KumikoColor.FromRgb(9, 9, 9),
                Font = new KumikoFont("Mono", 12, bold: true),
            },
        });
        var row = snapshot.Rows.First(r => r.Kind == KumikoExportRowKind.Data);
        var name = row[0].Style!;
        Assert.Equal(KumikoColor.FromRgb(1, 2, 3), name.BackgroundColor);
        Assert.Equal(KumikoColor.FromRgb(9, 9, 9), name.TextColor);
        Assert.Equal("Mono", name.Font!.Value.Family);

        var cell = row[2].Style!;
        Assert.Equal(KumikoColor.FromRgb(255, 0, 0), cell.TextColor);          // the resolver over the column
        Assert.Equal(KumikoTextAlignment.Right, cell.TextAlignment);            // the column's own
        Assert.Equal(KumikoColor.FromRgb(1, 2, 3), cell.BackgroundColor);       // the row's
        Assert.Equal(KumikoColor.FromRgb(0, 0, 255), salary.CellStyle!.TextColor); // the column's style is never modified
    }

    [Fact]
    public void WithOnlyAColumnStyle_ItIsHandedOutAsIs()
    {
        var source = Source();
        var style = new KumikoCellStyle { BackgroundColor = KumikoColor.FromRgb(5, 5, 5) };
        Col(source, "Dept").CellStyle = style;
        var snapshot = KumikoExportSnapshot.Create(source, new KumikoExportOptions { ApplyCellStyles = true });
        foreach (var row in snapshot.Rows.Where(r => r.Kind == KumikoExportRowKind.Data))
        {
            Assert.Same(style, row[1].Style);
            Assert.Null(row[0].Style);
        }
    }

    [Fact]
    public void TheCallbackSeesTheResolvedStyle_AndCanReplaceOrClearIt()
    {
        var source = Source();
        var snapshot = KumikoExportSnapshot.Create(source, new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => new KumikoCellStyle { TextColor = KumikoColor.FromRgb(1, 1, 1) },
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.Data) return;
                Assert.NotNull(cell.Style);
                if (cell.ColumnIndex == 0) cell.Style = null;
                if (cell.ColumnIndex == 1) cell.Style = new KumikoCellStyle { BackgroundColor = KumikoColor.FromRgb(9, 9, 9) };
            },
        });
        var row = snapshot.Rows.First(r => r.Kind == KumikoExportRowKind.Data);
        Assert.Null(row[0].Style);
        Assert.Equal(KumikoColor.FromRgb(9, 9, 9), row[1].Style!.BackgroundColor);
        Assert.Equal(KumikoColor.FromRgb(1, 1, 1), row[2].Style!.TextColor);
    }

    [Fact]
    public void AStyleSetByTheCallbackIsIgnoredWithoutApplyCellStyles()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                Assert.Null(cell.Style);
                cell.Style = new KumikoCellStyle { BackgroundColor = KumikoColor.FromRgb(9, 9, 9) };
            },
        });
        Assert.All(snapshot.Rows, r => Assert.All(r.Cells.ToArray(), c => Assert.Null(c.Style)));
    }

    [Fact]
    public void AStyleOnAHeaderCellIsCarried()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions
        {
            ApplyCellStyles = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header)
                    cell.Style = new KumikoCellStyle { TextColor = KumikoColor.FromRgb(7, 7, 7) };
            },
        });
        var header = snapshot.Rows.First();
        Assert.All(header.Cells.ToArray(), c => Assert.Equal(KumikoColor.FromRgb(7, 7, 7), c.Style!.TextColor));
    }

    [Fact]
    public async Task ReadOnCallerThreadRunsTheCallbackOnTheCallingThread()
    {
        int caller = Environment.CurrentManagedThreadId;
        int first = 0;
        var options = new KumikoExportOptions
        {
            ReadOnCallerThread = true,
            ExportingCell = cell => { if (first == 0) first = Environment.CurrentManagedThreadId; },
        };
        await new KumikoCsvExporter().ExportAsync(Source(), new MemoryStream(), options);
        Assert.Equal(caller, first);
    }

    [Fact]
    public async Task ExportAsyncAppliesTheCallback()
    {
        using var stream = new MemoryStream();
        await new KumikoCsvExporter(new KumikoCsvOptions { EmitByteOrderMark = false }).ExportAsync(Source(), stream,
            new KumikoExportOptions { ExportingCell = c => { if (c.RowKind == KumikoExportRowKind.Data && c.ColumnIndex == 0) c.Text = "x"; } });
        var rows = Rfc4180.Parse(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        Assert.Equal("x", rows[1][0]);
    }

    [Fact]
    public void ACallbackExceptionPropagates()
    {
        var options = new KumikoExportOptions { ExportingCell = _ => throw new InvalidOperationException("boom") };
        Assert.Throws<InvalidOperationException>(() => Source().ExportToCsvString(options));
    }

    [Fact]
    public void TheSameInstanceIsReusedForEveryCell()
    {
        var instances = new HashSet<KumikoExportingCell>(ReferenceEqualityComparer.Instance);
        _ = Csv(Source(), new KumikoExportOptions { ExportingCell = cell => instances.Add(cell) });
        Assert.Single(instances);
    }

    [Fact]
    public void ARowStyleResolverThatReturnsNothingAddsNoStyle()
    {
        var snapshot = KumikoExportSnapshot.Create(Source(), new KumikoExportOptions
        {
            ApplyCellStyles = true,
            RowStyleResolver = _ => null,
            CellStyleResolver = (_, _) => null,
        });
        Assert.All(snapshot.Rows, r => Assert.All(r.Cells.ToArray(), c => Assert.Null(c.Style)));
    }

    [Fact]
    public void TheOptionsRecordKeepsTheNewMembersWhenCopied()
    {
        Action<KumikoExportingCell> callback = _ => { };
        var options = new KumikoExportOptions { ExportingCell = callback, ApplyCellStyles = true };
        var copy = options with { IncludeHeaders = false };
        Assert.Same(callback, copy.ExportingCell);
        Assert.True(copy.ApplyCellStyles);
        Assert.Equal(CultureInfo.InvariantCulture, Source().Culture);
    }
}

/// <summary>
/// The timing- and allocation-sensitive <c>ExportingCell</c> tests. They run alone (no other test class in parallel),
/// so a collection or a busy pool elsewhere cannot change what they measure.
/// </summary>
[Collection(nameof(ExportingCellSerialCollection))]
public class ExportingCellSerialTests
{
    [Fact]
    public void TheCallbackRunsOnAPoolThreadByDefault()
    {
        // The test body runs on a dedicated thread, which is never a pool thread, so a callback that sees a pool
        // thread cannot have been run inline and the result does not depend on how the pool schedules work.
        var threads = new List<(int Id, bool IsPool)>();
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                lock (threads) threads.Add((Environment.CurrentManagedThreadId, Thread.CurrentThread.IsThreadPoolThread));
            },
        };
        int caller = 0;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                caller = Environment.CurrentManagedThreadId;
                var source = Source(); // a source belongs to the thread that created it
                using var stream = new MemoryStream();
                new KumikoCsvExporter().ExportAsync(source, stream, options).GetAwaiter().GetResult();
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        Assert.NotEmpty(threads);
        Assert.DoesNotContain(threads, t => t.Id == caller);
        Assert.All(threads, t => Assert.True(t.IsPool));
    }

    [Fact]
    public void AMillionCallbacksAllocateNothingPerCell()
    {
        var items = new List<Person>();
        for (int i = 0; i < 20_000; i++) items.Add(new Person { Name = "n", Dept = "d", Salary = 1, Hired = DateTime.UnixEpoch, Active = true });
        var source = Source(items);
        long count = 0;
        var baseline = KumikoExportSnapshot.Create(source, new KumikoExportOptions { ValueMode = KumikoExportValueMode.RawValue });
        var hooked = KumikoExportSnapshot.Create(source, new KumikoExportOptions
        {
            ValueMode = KumikoExportValueMode.RawValue,
            ExportingCell = cell => count++,
        });
        // Warm up so the JIT and the first-use caches are out of the measurement.
        for (int i = 0; i < 3; i++)
        {
            foreach (var _ in baseline.Rows) { }
            foreach (var _ in hooked.Rows) { }
        }

        // Every pass is a synchronous section on this thread, measured with this thread's own counter, and the
        // class runs outside the parallel collections so no other test allocates or collects meanwhile. The counter
        // is rounded to allocation-context chunks when a collection intervenes, so the smallest of several passes
        // is the steady-state cost.
        long plain = long.MaxValue, withCallback = long.MaxValue;
        for (int pass = 0; pass < 5; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            foreach (var _ in baseline.Rows) { }
            plain = Math.Min(plain, GC.GetAllocatedBytesForCurrentThread() - before);

            count = 0;
            before = GC.GetAllocatedBytesForCurrentThread();
            foreach (var _ in hooked.Rows) { }
            withCallback = Math.Min(withCallback, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Equal(100_005, count); // 20,000 rows and the header, five columns each
        }

        Assert.True(withCallback - plain < 4096, $"The callback added {withCallback - plain} bytes over 100005 cells.");
    }
}

[CollectionDefinition(nameof(ExportingCellSerialCollection), DisableParallelization = true)]
public class ExportingCellSerialCollection { }
