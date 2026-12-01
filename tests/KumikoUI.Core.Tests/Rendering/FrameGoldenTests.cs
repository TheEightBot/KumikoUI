using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// Every drawing call of a grid frame, in order, compared with a recording made before the frame was split into
/// painters (#446): the split must draw exactly what the monolithic frame drew. Covers the three column panes, frozen
/// rows, grouping with sticky headers and summaries, a pinned footer, drag handles, the grouping panel, an open
/// editor, column and row drag overlays, scroll bars and the empty view.
/// </summary>
/// <remarks>Set <c>KUMIKO_UPDATE_GOLDENS=1</c> to rewrite the files in <c>FrameGoldens</c> after an intended change.</remarks>
[Collection(nameof(RenderAllocationCollection))] // shares the culture-sensitive text cache rules of that collection
public class FrameGoldenTests
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public string Dept { get; set; } = "";
        public int Score { get; set; }
        public bool Active { get; set; }
    }

    private sealed class Grid
    {
        public KumikoRenderer Renderer { get; } = new();
        public KumikoInputController Input { get; } = new();
        public KumikoSource Source { get; } = new();
        public KumikoStyle Style { get; } = new();
        public ScrollState Scroll { get; } = new() { ViewportWidth = 420, ViewportHeight = 300 };
        public EditSession Edit { get; } = new();
        public KumikoSelectionModel Selection { get; }
        public KumikoColumn[] Columns { get; }

        public Grid(int rows = 40)
        {
            Selection = new KumikoSelectionModel(Source);
            Columns = new[]
            {
                new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 110 },
                new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 70, ColumnType = KumikoColumnType.Numeric },
                new KumikoColumn { Header = "City", PropertyName = "City", Width = 100 },
                new KumikoColumn { Header = "Dept", PropertyName = "Dept", Width = 90 },
                new KumikoColumn { Header = "Score", PropertyName = "Score", Width = 90, ColumnType = KumikoColumnType.Numeric },
                new KumikoColumn { Header = "Active", PropertyName = "Active", Width = 70, ColumnType = KumikoColumnType.Boolean },
            };
            Source.SetColumns(Columns);
            Source.SetItems(Enumerable.Range(0, rows).Select(i => new Item
            {
                Name = $"N{i:D2}", Age = 20 + i % 5, City = i % 2 == 0 ? "Oslo" : "Rome",
                Dept = i % 3 == 0 ? "Eng" : "Ops", Score = i * 10, Active = i % 4 == 0,
            }).ToList());
            Edit.Style = Style;
            Input.EditSession = Edit;
            Renderer.InputController = Input;
        }

        public string Record(int dragColumn = -1, float dragColumnX = 0, int dragRow = -1, float dragRowY = 0)
        {
            var warm = new RecordingDrawingContext();
            Renderer.Render(warm, Source, Scroll, Selection, Style, dragColumn, dragColumnX, dragRow, dragRowY, Edit);
            var ctx = new RecordingDrawingContext();
            Renderer.Render(ctx, Source, Scroll, Selection, Style, dragColumn, dragColumnX, dragRow, dragRowY, Edit);
            return Serialize(ctx);
        }
    }

    public static TheoryData<string> Scenarios => new()
    {
        "plain", "scrolled", "frozen-panes", "frozen-rows", "grouped", "grouped-scrolled-sticky",
        "summaries-pinned", "drag-handle", "editing", "column-drag", "row-drag", "selection", "empty",
    };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void TheFrameDrawsWhatItDrewBeforeTheSplit(string scenario)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            string actual = Build(scenario);
            if (Environment.GetEnvironmentVariable("KUMIKO_UPDATE_GOLDENS") == "1")
            {
                // Rewrites the source files (a local, non-deterministic build has the real source path)
                File.WriteAllText(GoldenPath(scenario), actual);
                return;
            }

            // The goldens are copied next to the test assembly (the csproj); CI's deterministic build maps source paths
            string path = Path.Combine(AppContext.BaseDirectory, "Rendering", "FrameGoldens", scenario + ".txt");

            Assert.True(File.Exists(path), $"Missing golden {path}; run with KUMIKO_UPDATE_GOLDENS=1.");
            string expected = File.ReadAllText(path).ReplaceLineEndings("\n");
            if (expected != actual)
            {
                var e = expected.Split('\n');
                var a = actual.Split('\n');
                int i = 0;
                while (i < e.Length && i < a.Length && e[i] == a[i]) i++;
                Assert.Fail($"{scenario}: first difference at line {i + 1}\nexpected: {(i < e.Length ? e[i] : "<end>")}\nactual:   {(i < a.Length ? a[i] : "<end>")}");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static string Build(string scenario)
    {
        var g = new Grid(scenario == "empty" ? 0 : 40);
        switch (scenario)
        {
            case "plain":
                return g.Record();
            case "scrolled":
                g.Record();
                g.Scroll.OffsetX = 75;
                g.Scroll.OffsetY = 130;
                return g.Record();
            case "frozen-panes":
                g.Columns[0].FreezeMode = ColumnFreezeMode.Left;
                g.Columns[5].FreezeMode = ColumnFreezeMode.Right;
                g.Record();
                g.Scroll.OffsetX = 40;
                g.Scroll.OffsetY = 60;
                return g.Record();
            case "frozen-rows":
                g.Source.FrozenRowCount = 2;
                g.Columns[0].FreezeMode = ColumnFreezeMode.Left;
                g.Record();
                g.Scroll.OffsetY = 90;
                return g.Record();
            case "grouped":
                g.Source.AddGroupDescription(new GroupDescription("Dept"));
                g.Source.AddGroupSummaryRow(new GroupSummaryRow
                {
                    Name = "Sub", Columns = { new SummaryColumnDescription { PropertyName = "Score", SummaryType = SummaryType.Sum } },
                });
                return g.Record();
            case "grouped-scrolled-sticky":
                g.Source.AddGroupDescription(new GroupDescription("Dept"));
                g.Source.AddGroupDescription(new GroupDescription("City"));
                g.Record();
                g.Scroll.OffsetY = 210;
                return g.Record();
            case "summaries-pinned":
                g.Style.PinBottomSummaryRows = true;
                g.Source.AddTableSummaryRow(new TableSummaryRow
                {
                    Name = "Top", Position = SummaryPosition.Top,
                    Columns = { new SummaryColumnDescription { PropertyName = "Age", SummaryType = SummaryType.Average } },
                });
                g.Source.AddTableSummaryRow(new TableSummaryRow
                {
                    Name = "Totals", Position = SummaryPosition.Bottom,
                    Columns = { new SummaryColumnDescription { PropertyName = "Score", SummaryType = SummaryType.Sum } },
                });
                g.Record();
                g.Scroll.OffsetY = 50;
                return g.Record();
            case "drag-handle":
                g.Style.ShowRowDragHandle = true;
                g.Columns[5].FreezeMode = ColumnFreezeMode.Right;
                return g.Record();
            case "editing":
                g.Record();
                g.Selection.CurrentCell = new CellPosition(2, 0);
                g.Edit.BeginEdit(2, 0, g.Columns[0], g.Source, new KumikoRect(0, 112, 110, 36));
                return g.Record();
            case "column-drag":
                g.Record();
                return g.Record(dragColumn: 1, dragColumnX: 150);
            case "row-drag":
                g.Style.ShowRowDragHandle = true;
                g.Record();
                return g.Record(dragRow: 3, dragRowY: 180);
            case "selection":
                g.Selection.SelectRange(1, 2);
                g.Selection.CurrentCell = new CellPosition(4, 2);
                return g.Record();
            case "empty":
                return g.Record();
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario));
        }
    }

    private static string Serialize(RecordingDrawingContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var op in ctx.Ops)
        {
            sb.Append(op.Kind).Append(' ').Append(R(op.Rect)).Append(' ').Append(op.Color);
            if (op.StrokeWidth != 1f) sb.Append(" w").Append(F(op.StrokeWidth));
            if (op.Clip is { } clip) sb.Append(" clip").Append(R(clip));
            if (op.Text != null) sb.Append(" \"").Append(op.Text).Append('"').Append(' ').Append(op.HAlign);
            if (op.ClipsToRect) sb.Append(" cliprect");
            if (op.Kind == DrawOpKind.Line)
                sb.Append(" (").Append(F(op.X1)).Append(',').Append(F(op.Y1)).Append(")-(").Append(F(op.X2)).Append(',').Append(F(op.Y2)).Append(')');
            if (op.Points is { } points)
                foreach (var p in points) sb.Append(' ').Append(F(p.X)).Append(',').Append(F(p.Y));
            if (op.Font is { } font) sb.Append(" font ").Append(font.Family).Append(' ').Append(F(font.Size));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string R(KumikoRect r) => $"[{F(r.X)},{F(r.Y)} {F(r.Width)}x{F(r.Height)}]";
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static string GoldenPath(string scenario, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "FrameGoldens", scenario + ".txt");
}
