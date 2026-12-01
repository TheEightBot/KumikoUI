namespace KumikoUI.Core.Editing;

/// <summary>
/// How the grid edits a record when an edit trigger fires (a double tap, Enter, F2, typing): in the cell, or in a
/// form built from the columns (#364).
/// </summary>
public enum KumikoEditMode
{
    /// <summary>The edit opens a drawn editor in the cell (the default).</summary>
    InCell,

    /// <summary>
    /// The edit opens a form for the current row instead of a cell editor: <see cref="EditSession.EditFormRequested"/>
    /// is raised and the host shows its form (<see cref="KumikoEditForm"/>). Boolean cells still toggle in place.
    /// </summary>
    Form,
}
