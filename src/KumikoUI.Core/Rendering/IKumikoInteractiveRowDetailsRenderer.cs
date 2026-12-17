namespace KumikoUI.Core.Rendering;

/// <summary>A details panel renderer whose panel has something to tap, as <see cref="IInteractiveCellRenderer"/> is for cells.</summary>
public interface IKumikoInteractiveRowDetailsRenderer : IKumikoRowDetailsRenderer
{
    /// <summary>
    /// The panel was tapped. The grid commits an open edit first, and neither selects the row nor reads anything about it
    /// afterwards, so the handler may remove it.
    /// </summary>
    /// <param name="context">The panel, with the bounds it was drawn in.</param>
    /// <param name="x">Tap X, in the same coordinates as <see cref="KumikoRowDetailsContext.Bounds"/>.</param>
    /// <param name="y">Tap Y.</param>
    /// <returns>Whether the tap did something.</returns>
    bool OnTap(in KumikoRowDetailsContext context, float x, float y);

    /// <summary>
    /// Whether a tap at (<paramref name="x"/>, <paramref name="y"/>) would do something: the grid shows a hand cursor
    /// there. Called on every hover move over the panel, so it should not allocate. The default is <c>false</c>.
    /// </summary>
    /// <param name="context">The panel.</param>
    /// <param name="x">Pointer X, as for <see cref="OnTap"/>.</param>
    /// <param name="y">Pointer Y.</param>
    /// <returns>Whether there is a control.</returns>
    bool HasControlAt(in KumikoRowDetailsContext context, float x, float y) => false;

    /// <summary>Raised when a panel looks different without the grid knowing (an image arrived). The grid redraws.</summary>
    event EventHandler? RedrawRequested;
}
