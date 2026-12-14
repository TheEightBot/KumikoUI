namespace KumikoUI.Core.Input;

/// <summary>
/// Provides data for <see cref="KumikoInputController.AutoFitRowRequested"/>: the controller cannot measure text, so the
/// host sets <see cref="Height"/> from <see cref="KumikoRenderer.MeasureRowContentHeight"/>.
/// </summary>
public sealed class KumikoAutoFitRowEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoAutoFitRowEventArgs"/> class.</summary>
    /// <param name="rowIndex">The row in the current view.</param>
    /// <param name="dataItem">The row's item.</param>
    public KumikoAutoFitRowEventArgs(int rowIndex, object dataItem)
    {
        RowIndex = rowIndex;
        DataItem = dataItem;
    }

    /// <summary>The row in the current view.</summary>
    public int RowIndex { get; }

    /// <summary>The row's item.</summary>
    public object DataItem { get; }

    /// <summary>The height that fits the row's content, set by the handler; <c>null</c> leaves the row as it is.</summary>
    public float? Height { get; set; }
}
