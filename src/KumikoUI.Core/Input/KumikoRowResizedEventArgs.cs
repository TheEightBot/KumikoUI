namespace KumikoUI.Core.Input;

/// <summary>Provides data for the <see cref="KumikoInputController.RowResized"/> event.</summary>
public sealed class KumikoRowResizedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoRowResizedEventArgs"/> class.</summary>
    /// <param name="rowIndex">The row in the current view.</param>
    /// <param name="dataItem">The row's item.</param>
    /// <param name="oldHeight">The height before.</param>
    /// <param name="newHeight">The height now.</param>
    public KumikoRowResizedEventArgs(int rowIndex, object dataItem, float oldHeight, float newHeight)
    {
        RowIndex = rowIndex;
        DataItem = dataItem;
        OldHeight = oldHeight;
        NewHeight = newHeight;
    }

    /// <summary>The row in the current view.</summary>
    public int RowIndex { get; }

    /// <summary>The row's item. Save the height under a key of it to set it again with <see cref="Models.KumikoSource.SetRowHeight"/>.</summary>
    public object DataItem { get; }

    /// <summary>The height of the row's cells before, in pixels, without the grid's text scaling.</summary>
    public float OldHeight { get; }

    /// <summary>
    /// The height of the row's cells now, in pixels, without the grid's text scaling: what
    /// <see cref="Models.KumikoSource.SetRowHeight"/> takes.
    /// </summary>
    public float NewHeight { get; }
}
