using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Theming;

/// <summary>
/// Every built-in theme is unchanged by the token layer (#447): each public property of the theme's
/// <see cref="KumikoStyle"/>, and every drawing call of a featured frame drawn with it, compared with files recorded
/// before the styles were derived from <see cref="KumikoThemeMode"/> tokens.
/// </summary>
/// <remarks>Set <c>KUMIKO_UPDATE_GOLDENS=1</c> to rewrite the files in <c>ThemeGoldens</c> after an intended change.</remarks>
[Collection(nameof(RenderAllocationCollection))]
public class ThemeGoldenTests
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public int Score { get; set; }
        public bool Active { get; set; }
        public string Dept { get; set; } = "";
    }

    public static TheoryData<KumikoThemeMode> Themes => new()
    {
        KumikoThemeMode.Light, KumikoThemeMode.Dark, KumikoThemeMode.HighContrast,
    };

    [Theory]
    [MemberData(nameof(Themes))]
    public void EveryStylePropertyOfTheTheme_IsWhatItWas(KumikoThemeMode theme) =>
        AssertGolden($"{theme}.style.txt", DescribeStyle(KumikoTheme.Create(theme)));

    [Theory]
    [MemberData(nameof(Themes))]
    public void AFrameDrawnWithTheTheme_IsWhatItWas(KumikoThemeMode theme) =>
        AssertGolden($"{theme}.frame.txt", RecordFrame(KumikoTheme.Create(theme)));

    private static string DescribeStyle(KumikoStyle style)
    {
        var sb = new StringBuilder();
        foreach (var p in typeof(KumikoStyle).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.Name != nameof(KumikoStyle.Version))
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            object? value = p.GetValue(style);
            string text = value switch
            {
                null => "null",
                float f => f.ToString("R", CultureInfo.InvariantCulture),
                double d => d.ToString("R", CultureInfo.InvariantCulture),
                KumikoFont font => $"{font.Family} {font.Size.ToString(CultureInfo.InvariantCulture)} bold={font.IsBold} italic={font.IsItalic}",
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                Delegate => "delegate",
                _ when value.GetType().IsValueType || value is string => value.ToString() ?? "",
                _ => value.GetType().Name,
            };
            sb.Append(p.Name).Append(" = ").Append(text).Append('\n');
        }
        return sb.ToString();
    }

    private static string RecordFrame(KumikoStyle style)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name), Width = 110, FreezeMode = ColumnFreezeMode.Left },
            new KumikoColumn { Header = "Score", PropertyName = nameof(Item.Score), Width = 80, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Active", PropertyName = nameof(Item.Active), Width = 70, ColumnType = KumikoColumnType.Boolean },
            new KumikoColumn { Header = "Dept", PropertyName = nameof(Item.Dept), Width = 90 },
        });
        source.SetItems(Enumerable.Range(0, 30).Select(i => new Item
        {
            Name = $"N{i:D2}", Score = i * 7, Active = i % 3 == 0, Dept = i % 2 == 0 ? "Eng" : "Ops",
        }).ToList());
        source.AddGroupDescription(new GroupDescription(nameof(Item.Dept)));
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "Totals", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription { PropertyName = nameof(Item.Score), SummaryType = SummaryType.Sum } },
        });
        style.ShowRowDragHandle = true;
        var selection = new KumikoSelectionModel(source);
        var scroll = new ScrollState { ViewportWidth = 360, ViewportHeight = 300 };
        var renderer = new KumikoRenderer();
        renderer.Render(new RecordingDrawingContext(), source, scroll, selection, style);
        selection.CurrentCell = new CellPosition(2, 1);
        selection.SelectRange(2, 3);
        var ctx = new RecordingDrawingContext();
        renderer.Render(ctx, source, scroll, selection, style);

        var sb = new StringBuilder();
        foreach (var op in ctx.Ops)
        {
            sb.Append(op.Kind).Append(' ').Append(R(op.Rect)).Append(' ').Append(op.Color);
            if (op.StrokeWidth != 1f) sb.Append(" w").Append(F(op.StrokeWidth));
            if (op.Clip is { } clip) sb.Append(" clip").Append(R(clip));
            if (op.Text != null) sb.Append(" \"").Append(op.Text).Append('"');
            if (op.Font is { } font) sb.Append(" font ").Append(font.Family).Append(' ').Append(F(font.Size)).Append(font.IsBold ? " bold" : "");
            if (op.Kind == DrawOpKind.Line) sb.Append($" ({F(op.X1)},{F(op.Y1)})-({F(op.X2)},{F(op.Y2)})");
            if (op.Points is { } points) foreach (var p in points) sb.Append(' ').Append(F(p.X)).Append(',').Append(F(p.Y));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string R(KumikoRect r) => $"[{F(r.X)},{F(r.Y)} {F(r.Width)}x{F(r.Height)}]";
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static void AssertGolden(string name, string actual)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (Environment.GetEnvironmentVariable("KUMIKO_UPDATE_GOLDENS") == "1")
            {
                // Rewrites the source files (a local, non-deterministic build has the real source path)
                File.WriteAllText(SourceGoldenPath(name), actual);
                return;
            }

            // The goldens are copied next to the test assembly (the csproj); CI's deterministic build maps source paths
            string path = Path.Combine(AppContext.BaseDirectory, "Theming", "ThemeGoldens", name);
            Assert.True(File.Exists(path), $"Missing golden {path}; run with KUMIKO_UPDATE_GOLDENS=1.");
            var e = File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n');
            var a = actual.Split('\n');
            int i = 0;
            while (i < e.Length && i < a.Length && e[i] == a[i]) i++;
            if (i < e.Length || i < a.Length)
                Assert.Fail($"{name}: first difference at line {i + 1}\nexpected: {(i < e.Length ? e[i] : "<end>")}\nactual:   {(i < a.Length ? a[i] : "<end>")}");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static string SourceGoldenPath(string name, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "ThemeGoldens", name);
}
