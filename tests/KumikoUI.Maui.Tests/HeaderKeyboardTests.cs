using KumikoUI.Core.Input;

namespace KumikoUI.Maui.Tests;

/// <summary>Keyboard access to the column headers (#370) on the MAUI grid: the property and the keys the hosts pass on.</summary>
public class HeaderKeyboardTests
{
    [Fact]
    public void AllowHeaderKeyboardNavigation_IsOffByDefault_AndReachesTheController()
    {
        var grid = new KumikoDataGrid();
        Assert.False(grid.AllowHeaderKeyboardNavigation);
        Assert.False(grid.InputController.AllowHeaderKeyboardNavigation);
        grid.AllowHeaderKeyboardNavigation = true;
        Assert.True(grid.InputController.AllowHeaderKeyboardNavigation);
    }

    [Fact]
    public void Windows_CtrlUp_AndAltDown_ReachCore_AndOnlyHandledOnesAreTakenFromThePage()
    {
        Assert.Equal(KumikoKey.Up, WindowsKeyInput.ToKumikoKey(WindowsKeyInput.Up, InputModifiers.Control));
        Assert.Equal(KumikoKey.Down, WindowsKeyInput.ToKumikoKey(WindowsKeyInput.Down, InputModifiers.Alt));
        Assert.True(WindowsKeyInput.ShouldMarkHandled(KumikoKey.Down, InputModifiers.Alt, handledByCore: true));
    }

    [Fact]
    public void Android_CtrlUp_AndAltDown_ReachCoreWithTheirModifiers()
    {
        var mapper = new AndroidTextInputMapper();
        Assert.True(mapper.MapKeyDown(AndroidTextInputMapper.KeycodeDpadUp, AndroidTextInputMapper.MetaCtrlOn, 0, out var up, out _, out var ctrl));
        Assert.Equal((KumikoKey.Up, InputModifiers.Control), (up, ctrl));
        Assert.True(mapper.MapKeyDown(AndroidTextInputMapper.KeycodeDpadDown, AndroidTextInputMapper.MetaAltOn, 0, out var down, out _, out var alt));
        Assert.Equal((KumikoKey.Down, InputModifiers.Alt), (down, alt));
    }
}
