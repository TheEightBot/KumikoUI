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
}
