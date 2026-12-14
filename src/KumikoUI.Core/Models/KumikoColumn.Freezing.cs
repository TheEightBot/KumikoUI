namespace KumikoUI.Core.Models;

// Freezing by the user (#381).
public partial class KumikoColumn
{
    /// <summary>
    /// Whether the user may freeze and unfreeze this column, from the column menu or by dragging the line beside the
    /// frozen columns, while <see cref="Input.KumikoInputController.AllowColumnFreezing"/> is on. When false the column
    /// keeps its <see cref="FreezeMode"/>, and the line cannot be dragged past it. Code can still set
    /// <see cref="FreezeMode"/>. Default: true (false for a <see cref="KumikoSelectionColumn"/>).
    /// </summary>
    public bool AllowFreezing { get; set; } = true;
}
