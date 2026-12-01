namespace KumikoUI.Uno.Tests;

/// <summary>
/// The Uno grid's printing wiring (#386). This project runs the desktop head, where the decided behavior is no print
/// service (no print API is common to Windows, macOS and Linux), so the grid's <c>CanPrint</c> is false and
/// <c>PrintAsync</c> returns <c>NotSupported</c>. A <c>KumikoDataGrid</c> cannot be created without a running Uno app
/// here, so the tests cover the pieces the grid's members delegate to: the platform service factory and the command.
/// The print flow itself is covered in KumikoUI.Core.Tests, and through a real grid in KumikoUI.Maui.Tests.
/// </summary>
public class KumikoDataGridPrintingTests
{
    [Fact]
    public void TheDesktopHead_HasNoPlatformPrintService() =>
        Assert.Null(KumikoDataGrid.CreatePlatformPrintService(null));

    [Fact]
    public void PrintCommand_CanExecuteWhileTheGridCanPrint_AndExecutesOnlyThen()
    {
        bool canPrint = false;
        int prints = 0;
        var command = new PrintGridCommand(() => canPrint, () => prints++);

        Assert.False(command.CanExecute(null));
        command.Execute(null);
        Assert.Equal(0, prints);

        canPrint = true;
        Assert.True(command.CanExecute("ignored"));
        command.Execute("ignored");
        Assert.Equal(1, prints);
    }

    [Fact]
    public void PrintCommand_RaisesCanExecuteChanged_WhenTheServiceIsReplaced()
    {
        var command = new PrintGridCommand(() => true, () => { });
        object? sender = null;
        command.CanExecuteChanged += (s, _) => sender = s;

        command.RaiseCanExecuteChanged();

        Assert.Same(command, sender);
    }
}
