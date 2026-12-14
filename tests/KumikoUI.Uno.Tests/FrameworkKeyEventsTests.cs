using KumikoUI.Core.Input;
using Microsoft.UI.Xaml.Input;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The key events of <c>UIElement</c> stay reachable on the grids. This is mostly a compile test: a grid event of the same
/// name and another type would hide them, and an app written for 1.0.0 would stop compiling (#342). eng/TypeNameCheck
/// makes the same comparison for every member, with WinUI's base types too.
/// </summary>
public class FrameworkKeyEventsTests
{
    [Fact]
    public void AnAppAttachesTheFrameworksKeyEvents_ToTheDataGrid()
    {
        var grid = new KumikoDataGrid();
        KeyEventHandler handler = (_, e) => e.Handled = true;

        grid.KeyDown += handler;
        grid.KeyUp += handler;
        grid.PreviewKeyDown += handler;
        grid.PreviewKeyUp += handler;
        grid.PreviewKeyDown -= handler;
        grid.KeyDown -= handler;

        grid.GridKeyDown += (object? _, KumikoGridKeyEventArgs e) => e.Handled = true; // the grid's own, beside them
    }

#pragma warning disable KUMIKOEXP002 // The tree grid is experimental.
    [Fact]
    public void AnAppAttachesTheFrameworksKeyEvents_ToTheTreeGrid()
    {
        var grid = new KumikoTreeGrid();
        KeyEventHandler handler = (_, e) => e.Handled = true;

        grid.KeyDown += handler;
        grid.KeyUp += handler;
        grid.PreviewKeyDown += handler;
        grid.PreviewKeyUp += handler;

        grid.GridKeyDown += (object? _, KumikoGridKeyEventArgs e) => e.Handled = true;
    }
#pragma warning restore KUMIKOEXP002
}
