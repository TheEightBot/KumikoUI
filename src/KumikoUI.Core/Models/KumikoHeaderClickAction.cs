namespace KumikoUI.Core.Models;

/// <summary>What a click on a column header does (<see cref="KumikoSelectionModel.HeaderClickAction"/>).</summary>
public enum KumikoHeaderClickAction
{
    /// <summary>Sorts by the column. The default.</summary>
    Sort,

    /// <summary>
    /// Selects the whole column when <see cref="KumikoSelectionModel.Unit"/> selects cells; Shift extends from the
    /// anchor's column and Ctrl (Cmd on Apple platforms) adds or removes the column. With
    /// <see cref="KumikoSelectionUnit.Row"/> a header click still sorts.
    /// </summary>
    SelectColumn,
}
