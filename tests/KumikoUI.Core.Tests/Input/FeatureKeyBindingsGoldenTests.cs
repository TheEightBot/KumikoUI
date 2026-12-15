using System.Globalization;
using System.Text;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.RowDetails;
using KumikoUI.Core.Tests.Tree;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// The same walk as <see cref="DefaultKeyBindingsGoldenTests"/> over the features that came after the 1.0.0 keys and are
/// off by default (undo, row edits, the new-item row, trees, the filter row and panel, cell units, row details, paging, the
/// keys of the headers), each turned on. Recorded before their keys became commands of <see cref="KumikoKeyBindings"/>:
/// the default table must go on doing what each feature did with its own keys.
/// </summary>
/// <remarks>Set <c>KUMIKO_UPDATE_GOLDENS=1</c> to rewrite the file after an intended change.</remarks>
public class FeatureKeyBindingsGoldenTests
{
    private const string GoldenFile = "Input/KeyGoldens/feature-keys.txt";

    private static readonly (string Name, Func<InputGrid> Build)[] Scenarios =
    {
        ("undo", () => Edited(redo: false)),
        ("redo", () => Edited(redo: true)),
        ("rowEdit", () =>
        {
            var g = New(x => x.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
            g.Select(5, 0);
            EditCell(g, "changed");
            return g;
        }),
        ("rowEditing", () =>
        {
            var g = New(x => x.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
            g.Select(5, 0);
            g.Key(KumikoKey.F2);
            return g;
        }),
        ("aboveNewRow", () => WithNewRow(KumikoNewRowPosition.Bottom, g => g.Select(2, 1))),
        ("newRow", () => WithNewRow(KumikoNewRowPosition.Bottom, g => { g.Select(2, 1); g.Key(KumikoKey.Down); })),
        ("newItem", () => WithNewRow(KumikoNewRowPosition.Bottom, g => { g.Select(2, 1); g.Key(KumikoKey.Down); g.Key(KumikoKey.Enter); })),
        ("belowNewRow", () => WithNewRow(KumikoNewRowPosition.Top, g => g.Select(0, 1))),
        ("topNewRow", () => WithNewRow(KumikoNewRowPosition.Top, g => { g.Select(0, 1); g.Key(KumikoKey.Up); })),
        ("tree", () => Tree(0)),
        ("treeLeaf", () => Tree(1)),
        ("belowFilterRow", () => WithFilterRow(g => g.Select(0, 1))),
        ("filterRow", () => WithFilterRow(g => { g.Select(0, 1); g.Key(KumikoKey.Up); })),
        ("filterPanel", () => New(g =>
        {
            g.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
            g.Source.SetColumnFilter(g.City, new FilterDescription(g.City) { SelectedValues = new HashSet<string> { "Oslo" } });
        }, select: true)),
        ("cells", () => New(g =>
        {
            g.Selection.Mode = KumikoSelectionMode.Extended;
            g.Selection.Unit = KumikoSelectionUnit.Cell;
        }, select: true)),
        ("details", () => New(g =>
        {
            g.Source.RowDetails.Renderer = new RowDetailsGridTests.ButtonPanel();
            g.Source.RowDetails.SetExpanded(g.Items[7], true);
        }, select: true)),
        ("paging", () => New(g => { g.Source.Paging.PageSize = 10; g.Source.Paging.GoToPage(1); }, select: true)),
        ("aboveHeaders", () => New(g => g.Input.AllowHeaderKeyboardNavigation = true, select: true)),
        ("header", () => WithHeaders(g => g.Input.FocusColumnHeader(g.City, g.Scroll, g.Style, g.Source))),
        ("chip", () => WithHeaders(g => { g.Input.FocusColumnHeader(g.City, g.Scroll, g.Style, g.Source); g.Key(KumikoKey.Up); })),
    };

    private static InputGrid New(Action<InputGrid> configure, bool select = false)
    {
        var g = new InputGrid(rows: 30, configure: configure);
        if (select) g.Select(5, 2);
        return g;
    }

    private static void EditCell(InputGrid g, string text)
    {
        g.Key(KumikoKey.F2);
        foreach (char c in text) g.Type(c);
        g.Key(KumikoKey.Tab);
        g.Edit.CancelEdit();
    }

    private static InputGrid Edited(bool redo)
    {
        var g = New(x => x.Edit.UndoStack.IsEnabled = true);
        g.Select(5, 0);
        EditCell(g, "one");
        g.Select(6, 0);
        EditCell(g, "two");
        if (redo) g.Edit.UndoStack.Undo();
        g.Select(8, 1);
        return g;
    }

    private static InputGrid WithNewRow(KumikoNewRowPosition position, Action<InputGrid> setup)
    {
        var g = new InputGrid(rows: 3, configure: x => x.Source.NewRowPosition = position);
        setup(g);
        return g;
    }

    private static InputGrid Tree(int row)
    {
        var g = TreeInput.Create();
        g.Select(row, 0);
        return g;
    }

    private static InputGrid WithFilterRow(Action<InputGrid> setup)
    {
        var g = New(x =>
        {
            x.Style.ShowFilterRow = true;
            x.Input.FilterRowDelay = TimeSpan.Zero; // no UI thread here for a typing delay to come back to
        });
        setup(g);
        return g;
    }

    private static InputGrid WithHeaders(Action<InputGrid> setup)
    {
        var g = New(x =>
        {
            x.Input.AllowHeaderKeyboardNavigation = true;
            x.Source.AddGroupDescription(new GroupDescription("Dept"));
            x.Source.AddGroupDescription(new GroupDescription("City"));
        }, select: true);
        setup(g);
        return g;
    }

    /// <summary>One line per key press: whether it was handled, and what it changed.</summary>
    private static string Record()
    {
        var sb = new StringBuilder();
        foreach (var (name, build) in Scenarios)
        {
            foreach (KumikoKey key in Enum.GetValues<KumikoKey>().Where(k => k <= KumikoKey.F || k == KumikoKey.L))
            {
                for (int mods = 0; mods < 16; mods++)
                {
                    foreach (var ch in new char?[] { null, ' ' })
                    {
                        if (ch != null && key is not (KumikoKey.Character or KumikoKey.Space)) continue;
                        var g = build();
                        var before = State(g);
                        var e = g.Key(key, (InputModifiers)mods, ch);
                        sb.Append(name).Append('|').Append(key).Append('|').Append(mods).Append('|').Append(ch is null ? '-' : 's')
                          .Append(" => ").Append(e.Handled ? 'H' : '.');
                        foreach (string change in State(g).Except(before)) sb.Append(' ').Append(change);
                        sb.Append('\n');
                    }
                }
            }
        }
        return sb.ToString();
    }

    private static string[] State(InputGrid g)
    {
        var s = g.Source;
        var input = g.Input;
        return new[]
        {
            $"cell={g.Selection.CurrentCell.Row},{g.Selection.CurrentCell.Column}",
            $"rows={g.Selection.SelectedRows.Count}",
            $"cells={(g.Selection.SelectsCells ? g.Selection.CellSelection.CellCount : 0)}",
            $"edit={g.Edit.IsEditing}", $"rowEdit={g.Edit.IsRowEditing}", $"newItem={g.Edit.IsNewItemPending}",
            $"newRow={g.Selection.IsNewRowCurrent},{g.Selection.NewRowColumn}",
            string.Create(CultureInfo.InvariantCulture, $"scroll={g.Scroll.OffsetX:0.#},{g.Scroll.OffsetY:0.#}"),
            $"count={s.RowCount}",
            $"undo={g.Edit.UndoStack.CanUndo}", $"redo={g.Edit.UndoStack.CanRedo}",
            $"at={input.FocusArea},{input.FocusedHeader?.Header},{input.FocusedChip?.PropertyName}",
            $"filterRow={input.FilterRowColumn?.Header},{input.IsFilterRowEditing}", $"filtered={s.IsFiltered}",
            $"details={s.RowDetailsOrNull?.ExpandedCount ?? 0}", $"page={s.PagingOrNull?.PageIndex ?? 0}",
            $"popups={input.PopupManager.HasActivePopups}",
            $"sort={string.Join(",", s.Columns.Where(c => c.SortDirection != KumikoSortDirection.None).Select(c => c.Header))}",
            $"order={string.Concat(s.DisplayColumns.Select(c => c.Header.Length == 0 ? '?' : c.Header[0]))}",
            $"groups={string.Join(",", s.GroupDescriptions.Select(d => d.PropertyName))}",
        };
    }

    [Fact]
    public void EveryKeyAndModifier_BehavesAsRecordedBeforeTheKeysBecameCommands()
    {
        string actual = Record();
        if (Environment.GetEnvironmentVariable("KUMIKO_UPDATE_GOLDENS") == "1")
        {
            File.WriteAllText(Path.Combine(FindTestsDir(), GoldenFile), actual);
            return;
        }

        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, GoldenFile)).Replace("\r\n", "\n").Split('\n');
        var got = actual.Split('\n');
        Assert.Equal(expected.Length, got.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.True(expected[i] == got[i], $"line {i + 1}:\n  expected {expected[i]}\n  actual   {got[i]}");
    }

    private static string FindTestsDir([System.Runtime.CompilerServices.CallerFilePath] string file = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(file))!;
}
