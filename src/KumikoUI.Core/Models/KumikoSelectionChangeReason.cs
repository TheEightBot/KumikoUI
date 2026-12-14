namespace KumikoUI.Core.Models;

/// <summary>What asked for a selection change (<see cref="KumikoSelectionChangingEventArgs.Reason"/>).</summary>
public enum KumikoSelectionChangeReason
{
    /// <summary>
    /// Code called a method of <see cref="KumikoSelectionModel"/>, or the grid did so itself (after it deleted rows or
    /// restored a layout).
    /// </summary>
    Programmatic,

    /// <summary>A tap, a click or a drag.</summary>
    Pointer,

    /// <summary>A key: navigation, Space or Escape.</summary>
    Keyboard,

    /// <summary>
    /// Every row at once: <see cref="KumikoSelectionModel.SelectAll"/> (from code or Ctrl+A), or the check-all box of a
    /// selection column, in either direction.
    /// </summary>
    SelectAll,

    /// <summary>The view model: a bound selected item, index or list (<see cref="KumikoSelectionBinder"/>).</summary>
    Binding,
}
