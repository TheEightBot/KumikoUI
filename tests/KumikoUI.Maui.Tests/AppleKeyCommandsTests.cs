using KumikoUI.Core.Input;

namespace KumikoUI.Maui.Tests;

/// <summary>The shortcuts claimed from UIKit (<see cref="AppleKeyCommands"/>) against the grid's default key bindings.</summary>
public class AppleKeyCommandsTests
{
    [Fact]
    public void EveryClaimedShortcut_IsBoundByDefault()
    {
        var table = KumikoKeyBindings.CreateDefault();
        foreach (var (key, modifiers) in AppleKeyCommands.EditingLetters.Concat(AppleKeyCommands.Arrows))
            Assert.NotEqual(KumikoKeyCommand.None, table[new KumikoShortcut(key, modifiers)]);
    }

    [Fact]
    public void NoShortcut_IsClaimedTwice()
    {
        var all = AppleKeyCommands.EditingLetters.Concat(AppleKeyCommands.Arrows).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Theory]
    [InlineData(KumikoKey.C, InputModifiers.Control, true)]
    [InlineData(KumikoKey.Z, InputModifiers.Control | InputModifiers.Shift, true)]
    [InlineData(KumikoKey.C, InputModifiers.Control | InputModifiers.Shift, false)]
    [InlineData(KumikoKey.Y, InputModifiers.Control | InputModifiers.Alt, false)]
    [InlineData(KumikoKey.L, InputModifiers.Control | InputModifiers.Shift, false)]
    public void OnlyTheExactCombination_IsLeftToItsKeyCommand(KumikoKey key, InputModifiers modifiers, bool expected) =>
        Assert.Equal(expected, AppleKeyCommands.IsEditingLetter(key, modifiers));

    [Theory]
    [InlineData(KumikoKeyCommand.MoveFirstRow)]
    [InlineData(KumikoKeyCommand.MoveLastRow)]
    [InlineData(KumikoKeyCommand.MoveFirstColumn)]
    [InlineData(KumikoKeyCommand.MoveLastColumn)]
    [InlineData(KumikoKeyCommand.ExtendFirstRow)]
    [InlineData(KumikoKeyCommand.ExtendLastRow)]
    [InlineData(KumikoKeyCommand.ExtendFirstColumn)]
    [InlineData(KumikoKeyCommand.ExtendLastColumn)]
    [InlineData(KumikoKeyCommand.ExpandRowDetails)]
    [InlineData(KumikoKeyCommand.CollapseRowDetails)]
    [InlineData(KumikoKeyCommand.ExpandAllRowDetails)]
    [InlineData(KumikoKeyCommand.CollapseAllRowDetails)]
    public void TheArrowCommands_HaveAClaimedShortcut(KumikoKeyCommand command)
    {
        var table = KumikoKeyBindings.CreateDefault();
        Assert.Contains(AppleKeyCommands.Arrows, a => table[new KumikoShortcut(a.Key, a.Modifiers)] == command);
    }

    [Theory]
    [InlineData(KumikoKey.F5, false, false)]
    [InlineData(KumikoKey.F5, true, true)]
    [InlineData(KumikoKey.S, false, false)]
    [InlineData(KumikoKey.Digit1, false, false)]
    [InlineData(KumikoKey.ContextMenu, false, false)]
    [InlineData(KumikoKey.S, true, true)]
    [InlineData(KumikoKey.F2, false, true)] // the keys 1.0 took
    [InlineData(KumikoKey.Down, false, true)]
    [InlineData(KumikoKey.Enter, false, true)]
    public void OnlyTheKeysOfVersion1_AreTakenWithoutBeingHandled(KumikoKey key, bool handled, bool expected) =>
        Assert.Equal(expected, AppleKeyCommands.IsTaken(key, handled));

    [Theory]
    [InlineData(KumikoKey.G, InputModifiers.Control)]
    [InlineData(KumikoKey.Digit1, InputModifiers.Control)]
    [InlineData(KumikoKey.F5, InputModifiers.Control)]
    [InlineData(KumikoKey.Home, InputModifiers.None)] // as in 1.0
    [InlineData(KumikoKey.F2, InputModifiers.None)]
    public void TheControlKey_IsTheShortcutModifier(KumikoKey key, InputModifiers expected)
    {
        Assert.Equal(expected, AppleKeyCommands.Modifiers(key, shift: false, command: false, option: false, control: true));
        Assert.Equal(InputModifiers.Control | InputModifiers.Shift, AppleKeyCommands.Modifiers(key, true, true, false, false));
        Assert.Equal(InputModifiers.Alt, AppleKeyCommands.Modifiers(key, false, false, true, false));
    }

    [Fact]
    public void AControlShortcut_RunsItsBinding()
    {
        var bindings = KumikoKeyBindings.CreateDefault();
        var shortcut = new KumikoShortcut(KumikoKey.G, InputModifiers.Control);
        bindings[shortcut] = KumikoKeyCommand.SelectAll;
        var pressed = new KumikoShortcut(KumikoKey.G, AppleKeyCommands.Modifiers(KumikoKey.G, false, false, false, control: true));
        Assert.Equal(KumikoKeyCommand.SelectAll, bindings[pressed]);
    }
}
