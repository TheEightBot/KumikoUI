using System.Text;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// Walks every <see cref="KumikoKey"/> with every modifier combination and three character inputs through
/// <see cref="KumikoInputController.HandleKey"/> in several grid states, and compares what happened (handled flag,
/// current cell, selected rows, editing, group expansion) with a recording made before the key handling was
/// rebuilt on <see cref="KumikoKeyBindings"/> (#342): the default bindings must behave exactly as the fixed table did.
/// </summary>
/// <remarks>Set <c>KUMIKO_UPDATE_GOLDENS=1</c> to rewrite the file after an intended change.</remarks>
public class DefaultKeyBindingsGoldenTests
{
    private const string GoldenFile = "Input/KeyGoldens/default-keys.txt";

    private static readonly (string Name, Action<InputGrid> Setup)[] Scenarios =
    {
        ("mid", g => g.Select(5, 2)),
        ("none", g => g.Selection.Clear()),
        ("first", g => g.Select(0, 0)),
        ("last", g => g.Select(29, 4)),
        ("selected", g => { g.Select(5, 2); g.Selection.SelectRange(3, 6); }),
        ("group", g => g.Select(0, 1)),
        ("groupClosed", g => { g.Select(0, 1); g.Source.ToggleGroupExpansion(0); }),
        ("editing", g => { g.Select(5, 0); g.Key(KumikoKey.F2); }),
    };

    private static InputGrid Build(string scenario)
    {
        bool grouped = scenario.StartsWith("group", StringComparison.Ordinal);
        var g = new InputGrid(rows: 30, configure: grouped
            ? x => x.Source.AddGroupDescription(new GroupDescription("City"))
            : null);
        Array.Find(Scenarios, s => s.Name == scenario).Setup(g);
        return g;
    }

    private static string Record()
    {
        var sb = new StringBuilder();
        var chars = new char?[] { null, 'x', ' ' };
        foreach (var (name, _) in Scenarios)
        {
            foreach (KumikoKey key in Enum.GetValues<KumikoKey>().Where(k => k <= KumikoKey.F)) // the keys of the recording; later ones only add bindable keys
            {
                for (int mods = 0; mods < 16; mods++)
                {
                    foreach (var ch in chars)
                    {
                        // Intended change (#342): a letter key that arrives with its character and no shortcut modifier
                        // starts typing like any other key; it used to be swallowed.
                        if (key == KumikoKey.A && ch != null) continue;
                        var g = Build(name);
                        bool grouped = name.StartsWith("group", StringComparison.Ordinal);
                        var e = g.Key(key, (InputModifiers)mods, ch);
                        sb.Append(name).Append('|').Append(key).Append('|').Append(mods).Append('|').Append(ch is { } c ? ((int)c).ToString() : "-")
                          .Append(" => ").Append(e.Handled ? 'H' : '.')
                          .Append(" cell=").Append(g.Selection.CurrentCell.Row).Append(',').Append(g.Selection.CurrentCell.Column)
                          .Append(" rows=").Append(string.Join(",", g.Selection.SelectedRows.OrderBy(r => r)))
                          .Append(" edit=").Append(g.Edit.IsEditing ? 1 : 0)
                          .Append(" scroll=").Append(g.Scroll.OffsetY.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
                        if (grouped) sb.Append(" rowCount=").Append(g.Source.RowCount);
                        sb.Append('\n');
                    }
                }
            }
        }
        return sb.ToString();
    }

    [Fact]
    public void EveryKeyAndModifier_BehavesAsRecordedBeforeKeyBindings()
    {
        string actual = Record();
        string path = Path.Combine(AppContext.BaseDirectory, GoldenFile);
        if (Environment.GetEnvironmentVariable("KUMIKO_UPDATE_GOLDENS") == "1")
        {
            string source = Path.Combine(FindTestsDir(), GoldenFile);
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.WriteAllText(source, actual);
            return;
        }

        var expected = File.ReadAllText(path).Replace("\r\n", "\n").Split('\n');
        var got = actual.Split('\n');
        Assert.Equal(expected.Length, got.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.True(expected[i] == got[i], $"line {i + 1}:\n  expected {expected[i]}\n  actual   {got[i]}");
    }

    private static string FindTestsDir([System.Runtime.CompilerServices.CallerFilePath] string file = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(file))!;
}
