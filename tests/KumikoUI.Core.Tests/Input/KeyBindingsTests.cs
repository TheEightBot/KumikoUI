using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Remappable key bindings and the cancelable PreviewKeyDown (#342).</summary>
public class KeyBindingsTests
{
    private static InputGrid Grid(Action<InputGrid>? configure = null) => new(rows: 30, configure: configure);

    private static KumikoShortcut Plain(KumikoKey key) => new(key, InputModifiers.None);

    [Fact]
    public void Default_IsIndependentPerCall_AndPerController()
    {
        var a = KumikoKeyBindings.CreateDefault();
        var b = KumikoKeyBindings.CreateDefault();
        a[Plain(KumikoKey.Enter)] = KumikoKeyCommand.MoveRight;

        Assert.Equal(KumikoKeyCommand.Activate, b[Plain(KumikoKey.Enter)]);
        Assert.NotSame(new KumikoInputController().KeyBindings, new KumikoInputController().KeyBindings);
    }

    [Fact]
    public void Default_HasTheDocumentedKeys()
    {
        var t = KumikoKeyBindings.CreateDefault();
        Assert.Equal(KumikoKeyCommand.MoveDown, t[Plain(KumikoKey.Down)]);
        Assert.Equal(KumikoKeyCommand.ExtendDown, t[new(KumikoKey.Down, InputModifiers.Shift)]);
        Assert.Equal(KumikoKeyCommand.MoveFirstCell, t[new(KumikoKey.Home, InputModifiers.Control)]);
        Assert.Equal(KumikoKeyCommand.ExtendRowEnd, t[new(KumikoKey.End, InputModifiers.Shift)]);
        Assert.Equal(KumikoKeyCommand.PreviousTabStop, t[new(KumikoKey.Tab, InputModifiers.Shift)]);
        Assert.Equal(KumikoKeyCommand.SelectAll, t[new(KumikoKey.A, InputModifiers.Control)]);
        Assert.Equal(KumikoKeyCommand.Copy, t[new(KumikoKey.C, InputModifiers.Meta)]);
        Assert.Equal(KumikoKeyCommand.Copy, t[new(KumikoKey.C, InputModifiers.Control)]);
        Assert.Equal(KumikoKeyCommand.ClearSelection, t[Plain(KumikoKey.Escape)]);
        Assert.Equal(KumikoKeyCommand.DeleteRows, t[Plain(KumikoKey.Delete)]);
        Assert.Equal(KumikoKeyCommand.DeleteRows, t[new(KumikoKey.Backspace, InputModifiers.Meta)]);
        Assert.False(t.TryGetCommand(new(KumikoKey.C, InputModifiers.None), out _));
    }

    [Fact]
    public void Indexer_UnboundIsNone_TryGetCommandTellsBoundNoneApart()
    {
        var t = new KumikoKeyBindings();
        var s = Plain(KumikoKey.Enter);
        Assert.Equal(KumikoKeyCommand.None, t[s]);
        Assert.False(t.TryGetCommand(s, out _));

        t[s] = KumikoKeyCommand.None;
        Assert.True(t.TryGetCommand(s, out var c));
        Assert.Equal(KumikoKeyCommand.None, c);
        Assert.Equal(1, t.Count);
        Assert.Single(t.Bindings);

        Assert.True(t.Remove(s));
        Assert.False(t.Remove(s));
        t[s] = KumikoKeyCommand.Activate;
        t.Clear();
        Assert.Equal(0, t.Count);
    }

    [Fact]
    public void KeyBindings_CannotBeNull()
    {
        Assert.Throws<ArgumentNullException>(() => new KumikoInputController().KeyBindings = null!);
    }

    [Fact]
    public void Remap_EnterMovesRight()
    {
        var g = Grid();
        g.Input.KeyBindings[Plain(KumikoKey.Enter)] = KumikoKeyCommand.MoveRight;
        g.Select(5, 0);

        var e = g.Key(KumikoKey.Enter);

        Assert.True(e.Handled);
        Assert.Equal(new CellPosition(5, 1), g.Selection.CurrentCell);
        Assert.False(g.Edit.IsEditing);
    }

    [Fact]
    public void Remap_ReplacingTheWholeTable_Works()
    {
        var g = Grid();
        var table = new KumikoKeyBindings();
        table[new(KumikoKey.Down, InputModifiers.Control)] = KumikoKeyCommand.MovePageDown;
        g.Input.KeyBindings = table;
        g.Select(0, 0);

        Assert.False(g.Key(KumikoKey.Down).Handled); // no longer bound
        Assert.Equal(new CellPosition(0, 0), g.Selection.CurrentCell);
        Assert.True(g.Key(KumikoKey.Down, InputModifiers.Control).Handled);
        Assert.True(g.Selection.CurrentCell.Row > 1);
    }

    [Fact]
    public void Remap_ADifferentKeyRunsTheCommand()
    {
        var g = Grid();
        g.Input.KeyBindings[new(KumikoKey.Y, InputModifiers.Control)] = KumikoKeyCommand.SelectAll;

        Assert.True(g.Key(KumikoKey.Y, InputModifiers.Control).Handled);
        Assert.Equal(30, g.Selection.SelectedRows.Count);
    }

    [Fact]
    public void Remap_ExtendCommandOnADifferentKey_ExtendsTheSelection()
    {
        var g = Grid();
        g.Input.KeyBindings[Plain(KumikoKey.Y)] = KumikoKeyCommand.ExtendDown;
        g.Tap(10, g.RowY(1));

        g.Key(KumikoKey.Y);

        Assert.Equal(new[] { 1, 2 }, g.Selection.SelectedRows.OrderBy(r => r));
    }

    [Fact]
    public void Remap_DefaultPlainDownNoLongerExtendsWithAlt_OnlyTheNamedCombinationChanges()
    {
        var g = Grid();
        g.Input.KeyBindings[Plain(KumikoKey.Down)] = KumikoKeyCommand.MovePageDown;
        g.Select(0, 0);

        g.Key(KumikoKey.Down, InputModifiers.Alt); // another combination: still one row down
        Assert.Equal(1, g.Selection.CurrentCell.Row);
        g.Key(KumikoKey.Down);
        Assert.True(g.Selection.CurrentCell.Row > 2);
    }

    [Fact]
    public void Unbind_EscapeIsLeftToTheHost()
    {
        var g = Grid();
        g.Select(3, 1);
        Assert.True(g.Input.KeyBindings.Remove(Plain(KumikoKey.Escape)));

        var e = g.Key(KumikoKey.Escape);

        Assert.False(e.Handled);
        Assert.Equal(new CellPosition(3, 1), g.Selection.CurrentCell);
    }

    [Fact]
    public void BindToNone_LeavesTheKeyUnhandled_AndDoesNotType()
    {
        var g = Grid();
        g.Select(3, 0);
        g.Input.KeyBindings[Plain(KumikoKey.Down)] = KumikoKeyCommand.None;
        g.Input.KeyBindings[Plain(KumikoKey.Character)] = KumikoKeyCommand.None;

        Assert.False(g.Key(KumikoKey.Down).Handled);
        Assert.Equal(new CellPosition(3, 0), g.Selection.CurrentCell);
        Assert.False(g.Type('z').Handled); // bound to nothing: typing does not start an edit
        Assert.False(g.Edit.IsEditing);
    }

    [Fact]
    public void UnboundCharacterKey_StillStartsTyping()
    {
        var g = Grid();
        g.Select(3, 0);

        Assert.True(g.Type('z').Handled);
        Assert.True(g.Edit.IsEditing);
    }

    [Fact]
    public void LetterWithItsCharacter_AndNoShortcutModifier_Types()
    {
        var g = Grid();
        g.Select(3, 0);

        Assert.True(g.Key(KumikoKey.A, character: 'a').Handled);
        Assert.True(g.Edit.IsEditing);
    }

    [Fact]
    public void Remap_AddsABindingToAKeyTheGridDidNotUse()
    {
        var g = Grid();
        g.Select(3, 0);
        g.Input.KeyBindings[new(KumikoKey.Delete, InputModifiers.Shift)] = KumikoKeyCommand.MoveFirstCell;

        Assert.True(g.Key(KumikoKey.Delete, InputModifiers.Shift).Handled);
        Assert.Equal(new CellPosition(0, 0), g.Selection.CurrentCell);
    }

    [Fact]
    public void Remap_DeleteRowsOnAnotherKey_DeletesWhenAllowed()
    {
        var g = Grid(x => x.Input.AllowDeleting = true);
        g.Input.KeyBindings[Plain(KumikoKey.X)] = KumikoKeyCommand.DeleteRows;
        g.Tap(10, g.RowY(2));

        Assert.True(g.Key(KumikoKey.X).Handled);
        Assert.Equal(29, g.Source.RowCount);
    }

    [Fact]
    public void ToggleSelectionOnAGroupHeader_ExpandsAndCollapses_WhateverKeyIsBound()
    {
        var g = Grid(x => x.Source.AddGroupDescription(new GroupDescription("City")));
        g.Select(0, 1);
        int before = g.Source.RowCount;
        g.Input.KeyBindings[Plain(KumikoKey.Y)] = KumikoKeyCommand.ToggleSelection;

        Assert.True(g.Key(KumikoKey.Y).Handled);

        Assert.True(g.Source.RowCount < before);
    }

    // ── PreviewKeyDown ──

    [Fact]
    public void Preview_ReportsTheKeyAndTheCommand()
    {
        var g = Grid();
        g.Select(4, 2);
        KumikoPreviewKeyEventArgs? seen = null;
        KumikoKey key = KumikoKey.None; InputModifiers mods = InputModifiers.None; bool editing = true; CellPosition cell = default;
        KumikoKeyCommand command = KumikoKeyCommand.None; char? ch = null;
        g.Input.PreviewKeyDown += (_, a) =>
        {
            seen = a; key = a.Key; mods = a.Modifiers; editing = a.IsEditing; cell = a.CurrentCell; command = a.Command; ch = a.Character;
        };

        g.Key(KumikoKey.Down, InputModifiers.Shift, 'q');

        Assert.NotNull(seen);
        Assert.Equal(KumikoKey.Down, key);
        Assert.Equal(InputModifiers.Shift, mods);
        Assert.False(editing);
        Assert.Equal(new CellPosition(4, 2), cell);
        Assert.Equal(KumikoKeyCommand.ExtendDown, command);
        Assert.Equal('q', ch);
    }

    [Fact]
    public void Preview_HandledStopsTheGrid_AndReportsTheKeyHandled()
    {
        var g = Grid();
        g.Select(4, 2);
        g.Input.PreviewKeyDown += (_, a) => a.Handled = a.Key == KumikoKey.Down;

        var e = g.Key(KumikoKey.Down);

        Assert.True(e.Handled);
        Assert.Equal(new CellPosition(4, 2), g.Selection.CurrentCell);

        g.Key(KumikoKey.Up); // not taken: the grid moves
        Assert.Equal(new CellPosition(3, 2), g.Selection.CurrentCell);
    }

    [Fact]
    public void Preview_NotHandled_LeavesTheGridBehaviorAlone()
    {
        var g = Grid();
        g.Select(4, 2);
        int raised = 0;
        g.Input.PreviewKeyDown += (_, _) => raised++;

        Assert.True(g.Key(KumikoKey.Down).Handled);

        Assert.Equal(1, raised);
        Assert.Equal(new CellPosition(5, 2), g.Selection.CurrentCell);
    }

    [Fact]
    public void Preview_UnboundKey_ReportsNone()
    {
        var g = Grid();
        var commands = new List<KumikoKeyCommand>();
        g.Input.PreviewKeyDown += (_, a) => commands.Add(a.Command);

        g.Key(KumikoKey.Q, character: 'q');
        g.Input.KeyBindings[Plain(KumikoKey.Down)] = KumikoKeyCommand.None;
        g.Key(KumikoKey.Down);

        Assert.Equal(new[] { KumikoKeyCommand.None, KumikoKeyCommand.None }, commands);
    }

    [Fact]
    public void Preview_DuringAnEdit_CanTakeTheKeyFromTheEditor()
    {
        var g = Grid();
        g.Select(4, 0);
        g.Key(KumikoKey.F2);
        Assert.True(g.Edit.IsEditing);
        bool? editing = null;
        KumikoKeyCommand? command = null;
        g.Input.PreviewKeyDown += (_, a) =>
        {
            editing = a.IsEditing;
            command = a.Command;
            a.Handled = a.Key == KumikoKey.Escape;
        };

        var e = g.Key(KumikoKey.Escape);

        Assert.True(e.Handled);
        Assert.True(g.Edit.IsEditing); // the Escape that would have canceled the edit never arrived
        Assert.True(editing);
        Assert.Equal(KumikoKeyCommand.None, command); // the editor's keys are not commands
    }

    [Fact]
    public void Preview_DuringAnEdit_NotHandled_EditorStillGetsTheKey()
    {
        var g = Grid();
        g.Select(4, 0);
        g.Key(KumikoKey.F2);
        g.Input.PreviewKeyDown += (_, _) => { };

        g.Key(KumikoKey.Escape);

        Assert.False(g.Edit.IsEditing);
    }

    [Fact]
    public void Preview_NotRaisedForKeyUp()
    {
        var g = Grid();
        int raised = 0;
        g.Input.PreviewKeyDown += (_, _) => raised++;

        g.Input.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Down, IsKeyDown = false }, g.Scroll, g.Selection, g.Style, g.Source);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void Preview_ComesAfterPopups()
    {
        var g = Grid();
        float fx = KumikoInputController.HeaderScreenX(g.Age, g.Scroll, g.Source, g.Style);
        g.Tap(fx + g.Age.Width - g.Style.CellPadding - 5, InputGrid.HeaderY);
        Assert.IsType<KumikoUI.Core.Components.DrawnFilterPopup>(g.Input.ActivePopup);
        int raised = 0;
        g.Input.PreviewKeyDown += (_, _) => raised++;

        g.Key(KumikoKey.Down);

        Assert.Equal(0, raised); // the popup took it
    }

    [Fact]
    public void Preview_ReusesOneInstance_SoKeysAllocateNothingExtra()
    {
        var g = Grid();
        var seen = new List<KumikoPreviewKeyEventArgs>();
        g.Input.PreviewKeyDown += (_, a) => seen.Add(a);

        g.Key(KumikoKey.Down);
        g.Key(KumikoKey.Down);

        Assert.Same(seen[0], seen[1]);
    }

    [Fact]
    public void Preview_HandlerThatThrows_DoesNotBreakTheNextKey()
    {
        var g = Grid();
        g.Select(0, 0);
        bool first = true;
        g.Input.PreviewKeyDown += (_, _) => { if (first) { first = false; throw new InvalidOperationException(); } };

        Assert.Throws<InvalidOperationException>(() => g.Key(KumikoKey.Down));
        Assert.True(g.Key(KumikoKey.Down).Handled);
        Assert.Equal(1, g.Selection.CurrentCell.Row);
    }
}
