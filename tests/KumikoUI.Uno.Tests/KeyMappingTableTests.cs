using KumikoUI.Core.Input;
using KumikoUI.Hosting.Tests;
using KumikoUI.Uno.Input;
using Windows.System;

namespace KumikoUI.Uno.Tests;

/// <summary>The Uno host's key mapping (<see cref="InputMapping"/>) against the shared <see cref="KeyMappingTable"/> (#450).</summary>
public class KeyMappingTableTests
{
    [Theory]
    [MemberData(nameof(KeyMappingTable.Rows), MemberType = typeof(KeyMappingTable))]
    public void MapsEveryKeyOfTheTable(HostKey key, InputModifiers modifiers, KumikoKey expected) =>
        Assert.Equal(expected, InputMapping.ToGridKey(ToVirtualKey(key), modifiers));

    private static VirtualKey ToVirtualKey(HostKey key) => key switch
    {
        HostKey.Up => VirtualKey.Up,
        HostKey.Down => VirtualKey.Down,
        HostKey.Left => VirtualKey.Left,
        HostKey.Right => VirtualKey.Right,
        HostKey.Home => VirtualKey.Home,
        HostKey.End => VirtualKey.End,
        HostKey.PageUp => VirtualKey.PageUp,
        HostKey.PageDown => VirtualKey.PageDown,
        HostKey.Tab => VirtualKey.Tab,
        HostKey.Enter => VirtualKey.Enter,
        HostKey.Escape => VirtualKey.Escape,
        HostKey.Space => VirtualKey.Space,
        HostKey.Delete => VirtualKey.Delete,
        HostKey.Backspace => VirtualKey.Back,
        HostKey.F2 => VirtualKey.F2,
        HostKey.F10 => VirtualKey.F10,
        HostKey.Menu => VirtualKey.Application,
        HostKey.A => VirtualKey.A,
        HostKey.C => VirtualKey.C,
        HostKey.F => VirtualKey.F,
        HostKey.V => VirtualKey.V,
        HostKey.X => VirtualKey.X,
        HostKey.Y => VirtualKey.Y,
        HostKey.Z => VirtualKey.Z,
        HostKey.D => VirtualKey.D,
        HostKey.W => VirtualKey.W,
        HostKey.Digit0 => VirtualKey.Number0,
        HostKey.Digit1 => VirtualKey.Number1,
        HostKey.F1 => VirtualKey.F1,
        HostKey.F5 => VirtualKey.F5,
        HostKey.F12 => VirtualKey.F12,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };
}
