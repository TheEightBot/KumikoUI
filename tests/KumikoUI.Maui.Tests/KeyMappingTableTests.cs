using KumikoUI.Core.Input;
using KumikoUI.Hosting.Tests;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI host's key mappings against the shared <see cref="KeyMappingTable"/> (#450): Windows virtual keys
/// (<see cref="WindowsKeyInput"/>) and Android key codes (<see cref="AndroidTextInputMapper"/>). Apple keyboards reach
/// the grid through <c>UIKeyCommand</c>s, which only compile for iOS and Mac Catalyst.
/// </summary>
public class KeyMappingTableTests
{
    [Theory]
    [MemberData(nameof(KeyMappingTable.Rows), MemberType = typeof(KeyMappingTable))]
    public void Windows_MapsEveryKeyOfTheTable(HostKey key, InputModifiers modifiers, KumikoKey expected) =>
        Assert.Equal(expected, WindowsKeyInput.ToKumikoKey(Windows(key), modifiers));

    [Theory]
    [MemberData(nameof(KeyMappingTable.Rows), MemberType = typeof(KeyMappingTable))]
    public void Android_MapsEveryKeyOfTheTable(HostKey key, InputModifiers modifiers, KumikoKey expected)
    {
        bool command = (modifiers & (InputModifiers.Control | InputModifiers.Meta)) != 0;
        bool shift = (modifiers & InputModifiers.Shift) != 0;
        Assert.Equal(expected, AndroidTextInputMapper.MapKeyCode(Android(key), command, shift) ?? KumikoKey.None);
    }

    private static int Windows(HostKey key) => key switch
    {
        HostKey.Up => WindowsKeyInput.Up,
        HostKey.Down => WindowsKeyInput.Down,
        HostKey.Left => WindowsKeyInput.Left,
        HostKey.Right => WindowsKeyInput.Right,
        HostKey.Home => WindowsKeyInput.Home,
        HostKey.End => WindowsKeyInput.End,
        HostKey.PageUp => WindowsKeyInput.PageUp,
        HostKey.PageDown => WindowsKeyInput.PageDown,
        HostKey.Tab => WindowsKeyInput.Tab,
        HostKey.Enter => WindowsKeyInput.Enter,
        HostKey.Escape => WindowsKeyInput.Escape,
        HostKey.Space => WindowsKeyInput.Space,
        HostKey.Delete => WindowsKeyInput.Delete,
        HostKey.Backspace => WindowsKeyInput.Back,
        HostKey.F2 => WindowsKeyInput.F2,
        HostKey.F10 => WindowsKeyInput.F10,
        HostKey.Menu => WindowsKeyInput.Apps,
        HostKey.A => WindowsKeyInput.A,
        HostKey.C => WindowsKeyInput.C,
        HostKey.F => WindowsKeyInput.F,
        HostKey.V => WindowsKeyInput.V,
        HostKey.X => WindowsKeyInput.X,
        HostKey.Y => WindowsKeyInput.Y,
        HostKey.Z => WindowsKeyInput.Z,
        HostKey.D => 68,
        HostKey.W => 87,
        HostKey.Digit0 => 48,
        HostKey.Digit1 => 49,
        HostKey.F1 => 112,
        HostKey.F5 => 116,
        HostKey.F12 => 123,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    private static int Android(HostKey key) => key switch
    {
        HostKey.Up => AndroidTextInputMapper.KeycodeDpadUp,
        HostKey.Down => AndroidTextInputMapper.KeycodeDpadDown,
        HostKey.Left => AndroidTextInputMapper.KeycodeDpadLeft,
        HostKey.Right => AndroidTextInputMapper.KeycodeDpadRight,
        HostKey.Home => AndroidTextInputMapper.KeycodeMoveHome,
        HostKey.End => AndroidTextInputMapper.KeycodeMoveEnd,
        HostKey.PageUp => AndroidTextInputMapper.KeycodePageUp,
        HostKey.PageDown => AndroidTextInputMapper.KeycodePageDown,
        HostKey.Tab => AndroidTextInputMapper.KeycodeTab,
        HostKey.Enter => AndroidTextInputMapper.KeycodeEnter,
        HostKey.Escape => AndroidTextInputMapper.KeycodeEscape,
        HostKey.Space => AndroidTextInputMapper.KeycodeSpace,
        HostKey.Delete => AndroidTextInputMapper.KeycodeForwardDel,
        HostKey.Backspace => AndroidTextInputMapper.KeycodeDel,
        HostKey.F2 => AndroidTextInputMapper.KeycodeF2,
        HostKey.F10 => AndroidTextInputMapper.KeycodeF10,
        HostKey.Menu => AndroidTextInputMapper.KeycodeMenu,
        HostKey.A => AndroidTextInputMapper.KeycodeA,
        HostKey.C => AndroidTextInputMapper.KeycodeC,
        HostKey.F => AndroidTextInputMapper.KeycodeF,
        HostKey.V => AndroidTextInputMapper.KeycodeV,
        HostKey.X => AndroidTextInputMapper.KeycodeX,
        HostKey.Y => AndroidTextInputMapper.KeycodeY,
        HostKey.Z => AndroidTextInputMapper.KeycodeZ,
        HostKey.D => 32, // KEYCODE_D
        HostKey.W => 51, // KEYCODE_W
        HostKey.Digit0 => AndroidTextInputMapper.Keycode0,
        HostKey.Digit1 => AndroidTextInputMapper.Keycode0 + 1,
        HostKey.F1 => AndroidTextInputMapper.KeycodeF1,
        HostKey.F5 => AndroidTextInputMapper.KeycodeF1 + 4,
        HostKey.F12 => AndroidTextInputMapper.KeycodeF12,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };
}
