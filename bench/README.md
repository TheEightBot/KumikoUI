# Benchmarks

[BenchmarkDotNet](https://benchmarkdotnet.org/) projects. They are not part of `KumikoUI.sln` and do not run on pull requests: timings on a shared CI runner are too noisy to gate a build. The allocation budgets below are enforced by unit tests instead.

```bash
dotnet run -c Release --project bench/KumikoUI.Benchmarks -- --filter '*'              # everything
dotnet run -c Release --project bench/KumikoUI.Benchmarks -- --filter '*Render*'       # one class
dotnet run -c Release --project bench/KumikoUI.Benchmarks -- --filter '*' --job short  # quick, approximate
```

The `Benchmarks` workflow (`.github/workflows/benchmarks.yml`) runs the suite on demand (Actions, "Run workflow") and every Monday, and uploads the reports as the `benchmark-results` artifact. Its numbers come from a shared Linux runner and drift from run to run; compare them with each other, not with the table below.

## Benchmarks

All use `[MemoryDiagnoser]` and deterministic data (row `i` is a pure function of `i`).

- `SkiaFrameBenchmarks` (#62): one grid-like frame (header, 30 x 8 cells, grid lines) drawn through `SkiaDrawingContext`, creating every `SKPaint`/`SKFont`/`SKTypeface` per frame (`PerFrameObjects`, the behavior before #62) versus reusing a long-lived `SkiaResourceCache` (`SharedCache`, what the hosts do). `WithText=false` leaves out the text calls, because SkiaSharp's `SKCanvas.DrawText` allocates a text blob per call either way. On an Apple M4 Max: 3,416 B and 148 us per frame without text versus 40 B (the context object) and 136 us with the cache; with text, 43,400 B / 527 us versus 39,720 B / 496 us.
- `PropertyAccessBenchmarks` (#17): reading a column for 10 000 rows through `KumikoSource.GetCellValue`, and sorting by it, with generated accessors (`[KumikoGridItem]`), `KumikoColumn.ValueAccessor`, the reflection fallback, and the compiled-expression lookup used before #17.
- `DictionaryRowBenchmarks` (#361): dictionary rows against generated accessors (spec #107 section 8.9): reading a column for 10 000 `Dictionary<string, object?>` rows of 20 keys with the key present and with a missing key (an ignore-case scan of the 20 keys), and sorting 100 000 rows by a numeric key. `--job short` on an Apple M4 Max: a present key reads in 1.9x the generated time (117 us vs 62 us for 10 000 cells) with no allocations, a missing key in about 54 ns per cell with no allocations, and the 100 000-row sort takes 1.13x the POCO sort (36 ms vs 32 ms).
- `RenderBenchmarks` (#68, #70): one `KumikoRenderer.Render` frame of a 30-row × 10-column visible grid into a no-op `IDrawingContext`. `Plain` is a bare grid, `Featured` adds multi-column sort, a filter, grouping, group, caption and table summaries, a frozen column and the drag handle. `Scrolling` moves the plain grid a row and 7 px further each frame (200 offsets, then wraps), so each frame reveals a row the display text cache hasn't seen. `Plain_FrameStatsOn` draws the frame-time overlay too. The first two and `FrameStatsOn` measure the steady state after warm-up frames.
- `DataBenchmarks` (#70): the data pipeline on 100 000 rows, each benchmark one view rebuild: sort by int, string and date columns and by two columns; text-contains and numeric-greater-than filters; one- and two-level grouping with group and table summaries; sort, filter and group together; and `KumikoLayoutEngine.ComputeColumnWidths` for 10 columns.
- `IncrementalBenchmarks` (#70): adding and removing one item at the end and in the middle of an `ObservableCollection` of 100 000 items with no sort, filter or grouping active (handled without rebuilding the view).
- `BackgroundRebuildBenchmarks` (#254): sorting 1 000 000 rows synchronously on the calling thread (`Synchronous`, `BackgroundRebuildThreshold` off) versus in the background (`Background_EndToEnd`: from the request until the sorted view is published). The UI thread's share of a background sort (the call, copying the item references, swapping the view in) is asserted by `BackgroundRebuildTests.ToggleSort_On1MRows_NeverBlocksTheUiThreadLongerThanAFrame` (`Category=Performance`): about 1 ms on the reference machine.
- `RowLayoutBenchmarks` (#320): the row offset index behind variable row height at 100 000 and 1 000 000 rows of measured, varying heights: a row's top (`RowToY`), the row at a y (`YToRow`), re-measuring one row (`MeasureOneRow`, two Fenwick point updates), and a sort followed by the first query (`SortThenFirstQuery`, the sort plus re-mapping every height from the per-item cache).
- `AutoRowHeightRenderBenchmarks` (#320): one `KumikoRenderer.Render` frame of a 30-row grid in `RowHeightMode.Auto` with two wrapping columns, into a no-op context that implements the wrapping members: `AutoSteady` after warm-up (every visible row measured), `AutoScrolling` revealing and measuring one row per frame.
- `LiveUpdateBenchmarks` (#69): 100 items of a 100 000-row source raise `PropertyChanged` for a summarized property, as a live feed does. `HundredChanges_Sum` has a Sum summary, which follows each change in constant time; `HundredChanges_Max_Batched` has a Max summary and makes the changes inside one `BeginUpdate` scope, so the table summaries are recomputed once over the visible rows (nothing is re-sorted, re-filtered or regrouped). Before #69 each change rebuilt the whole view.
- `PdfExportBenchmarks` (#340): a PDF export of 100 000 rows × 6 columns on A4 pages (1,924) to a discarding stream, plain and with one grouping level and a group summary (`Grouped`), so group headers repeat with "(continued)". `dotnet run -c Release --project bench/KumikoUI.Benchmarks -- pdf-memory [rows] [--grouped]` runs one export outside BenchmarkDotNet and prints the time, the managed bytes allocated and the working set before and at its peak (sampled), which includes Skia's native per-document state.
- `ExpressionColumnBenchmarks` (#378): sorting 100 000 rows by an expression column (`Quantity * UnitPrice`, its parsed tree walked through the generated accessors), against the same computation as a `KumikoColumn.ValueAccessor` lambda and a sort by a plain bound property (the baseline).
- `PagingBenchmarks` (#345): client paging over 100 000 sorted rows with a page size of 50: moving to another page (`ChangePage`) and a sort that rebuilds the view and cuts the first page (`SortAndShowTheFirstPage`).
- `VirtualizationBenchmarks` (#360): a virtual source of two million rows: setting it (`OpenTwoMillionRows`, which reads the count and touches no row) and reading the cells of a 40-row screen of loaded rows and of placeholders.
- `TreeBenchmarks` and `TreeRenderBenchmarks` (#470): the tree grid on 100 100 items in three levels (100 roots, 10 children each, 99 leaves each). Building the tree from its collections, collapsing and expanding every node and one node of 1 000 rows, inserting and removing a subtree of 1 001 items, a filter that keeps ancestors (a tenth of the leaves match), a sort within siblings, all on the calling thread; and one frame of 30 rows × 10 columns, still and scrolling. That a still frame allocates nothing is also a unit test (`RenderAllocationTests.SteadyState_Tree_AllocatesNothing`).

## Measured numbers

Apple M4 Max (16 cores), macOS 27.2, .NET SDK 10.0.403 / runtime 10.0.14, Arm64 RyuJIT, Release build, 2026-11-10. Render rows are `--job medium` (2 launches × 15 iterations); the 100 000-row rows are `--job short` (3 iterations; the multi-millisecond rebuilds vary a few percent, GC-heavy ones more).

| Operation | Mean | Allocated |
|---|---:|---:|
| Render 30×10, plain | 2.9 µs | 0 B |
| Render 30×10, featured (sort, filter, group, summaries, frozen column, drag handle) | 6.3 µs | 0 B |
| Render 30×10 while scrolling (one new row per frame) | 3.7 µs | 501 B |
| Render 30×10, plain, frame-time overlay on | 3.2 µs (median) | 0 B |
| `ComputeColumnWidths`, 10 columns | 0.1 µs | 0 B |
| Sort 100K rows, int column | 24 ms | 3.4 MB |
| Sort 100K rows, string column | 57 ms | 1.1 MB |
| Sort 100K rows, date column | 173 ms | 3.4 MB |
| Sort 100K rows, two columns | 25 ms | 4.2 MB |
| Filter 100K rows, text contains | 2.2 ms | 1.3 KB |
| Filter 100K rows, numeric greater than | 1.4 ms | 2.3 MB |
| Group 100K rows, one level, with summaries | 21 ms | 10.3 MB |
| Group 100K rows, two levels, with summaries | 42 ms | 10.4 MB |
| Sort + filter + group together | 55 ms | 14.8 MB |
| `ObservableCollection` add and remove one item, 100K rows | 128 µs | 432 B |
| `ObservableCollection` insert and remove in the middle, 100K rows | 178 µs | 432 B |
| 100 `PropertyChanged` of a summed property, 100K rows (Sum summary) | 24 µs | 100 KB |
| 100 `PropertyChanged` of a property with a Max summary, one batch, 100K rows | 1.9 ms | 2.3 MB |
| PDF export, 100K rows × 6 columns, A4 (#340, `--job short`, 2026-11-29) | 1.9 s | 167 MB |
| PDF export, same, grouped with a group summary | 1.9 s | 188 MB |

The tree grid (#470), same machine, `--job short`, 2026-12-14. Other builds kept the machine busy (load average 42), so the times are upper bounds with a wide spread; the allocations are exact.

| Operation, 100 100 items in 3 levels | Mean | Allocated |
|---|---:|---:|
| Build the tree and its first view | 68 ms | 36.9 MB |
| Collapse all, then expand all | 3.0 ms | 3.1 MB |
| Collapse, then expand, one node of 1 000 rows | 0.75 ms | 1.6 MB |
| Insert, then remove, a subtree of 1 001 items | 11 ms | 8.1 MB |
| Set or clear a filter, keeping ancestors | 46 ms | 32.1 MB |
| Sort within siblings | 63 ms | 63.5 MB |
| Render 30×10, steady | 4.7 µs | 0 B |
| Render 30×10 while scrolling | 5.3 µs | 554 B |

At 60 fps a frame has 16.7 ms; the render loop itself uses well under 1% of that for a 30 × 10 viewport. What a user sees also includes the drawing backend (SkiaSharp), which these benchmarks leave out by drawing into a no-op context, so per-device frame rates must be measured on the device with the frame-time overlay (below).

Since #254 a sort reads each row's sort value once instead of twice per comparison, so sorting an int or date column allocates about 35 bytes per row (one boxed value) instead of about 900, and the grids rebuild sources of 10,000 rows or more on a worker, so a sort, filter or grouping change no longer blocks the UI thread for the rebuild (see `BackgroundRebuildBenchmarks`). The sort, filter and grouping rows were remeasured for #254 on 2026-11-13 on the same machine (`--job short`, while other builds ran). The date column is still the slowest sort: its comparisons, not its reads, are the cost.

## Performance budgets

A budget is a number a change must not break. The first column is the intent, the second says how it is checked.

| Operation | Time budget (reference machine above) | Allocation budget | How it is checked |
|---|---|---|---|
| Render a 30×10 frame, steady state | ≤ 20 µs | exactly 0 B | `RenderAllocationTests` (0 B, every CI run); time by benchmark |
| Render with the frame-time overlay on, between text updates | ≤ 20 µs | exactly 0 B | `PerformanceBudgetTests` (0 B); time by benchmark |
| Scrolling frame (one new row) | ≤ 20 µs | ≤ 2 KB | by benchmark |
| Render a 30×10 frame, `RowHeightMode.Auto` with 2 wrapped columns (or a `RowHeightResolver`), steady state | ≤ 25 µs | exactly 0 B | `RowHeightAllocationTests` (0 B, every CI run, also through SkiaSharp); time by `AutoRowHeightRenderBenchmarks` |
| Scrolling frame in `Auto`, one new row with 2 wrapped cells | ≤ 80 µs | ≤ 8 KB | `AutoRowHeightRenderBenchmarks` |
| First frame after a jump into unmeasured rows (30 rows × 2 wrapped cells) | ≤ 4 ms (the per-frame measuring budget) | ≤ 256 KB | by benchmark |
| Re-map row heights after sorting 100K rows, all measured | ≤ 5 ms on top of the sort | ≤ 64 B once the arrays are sized | `RowLayoutBenchmarks` |
| Row to y, y to row, 1M rows of varying height | ≤ 150 ns | 0 B | `RowLayoutBenchmarks`; `KumikoRowLayoutTests` (0 B) |
| Sort 100K rows | ≤ 300 ms | ≤ 8 MB | `PerformanceBudgetTests` (allocation); time by benchmark |
| Filter 100K rows (text or numeric) | ≤ 10 ms | ≤ 5 MB | `PerformanceBudgetTests` (allocation); time by benchmark |
| Group 100K rows, 1–2 levels, with summaries | ≤ 100 ms | ≤ 12 MB | `PerformanceBudgetTests` (allocation); time by benchmark |
| Add or remove one item (`ObservableCollection`, no transforms) | ≤ 1 ms | ≤ 4 KB | `PerformanceBudgetTests` (allocation); time by benchmark |
| 100 `PropertyChanged` of a summed property, 100K rows | ≤ 16 ms in total on the calling thread | — | `ViewPipelineTests` (time, `Category=Performance`); benchmark |

- **Allocation budgets gate CI.** They are unit tests in `tests/KumikoUI.Core.Tests/Rendering` that count bytes with `GC.GetAllocatedBytesForCurrentThread`, which is deterministic. The data-pipeline ceilings are about 1.7 to 2× what the operations allocate today: they catch an accidental per-row allocation, not drift. When an optimization lowers the real number, lower the ceiling with it.
- **Time budgets do not gate CI.** They are about 3× the measured mean, for the reference machine. Check them by running the benchmarks before and after a change to a hot path; a change that breaks one explains why in its pull request.
- The frame rate a device reaches depends on the device, the data and the Skia backend. Publish a device's number from the overlay, not from these benchmarks.

## Frame-time overlay

`ShowFrameStats` (MAUI bindable property, Uno dependency property, or `KumikoRenderer.ShowFrameStats` in Core) draws `render ms | fps | bytes allocated per frame` in the grid's top-right corner, averaged over 250 ms windows. Render time covers `KumikoRenderer.Render` (layout, cells and chrome into the drawing context); fps is the rate of frames actually drawn, so it reads low while the grid is idle and redraws only on demand. Turn it on in the Large Data page of either sample app, scroll, and read it. Off, it costs one boolean check per frame.
