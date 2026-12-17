namespace KumikoUI.Core.Models;

// Grouping by the user (#347).
public partial class KumikoColumn
{
    private bool _allowGrouping = true;

    /// <summary>
    /// Whether the user can group by this column: drop its header on the grouping panel
    /// (<see cref="KumikoStyle.ShowGroupPanel"/>), or choose "Group by This Column" or "Ungroup" in the column menu.
    /// Grouping in code, and the chips of the grouping panel, work either way. Default: true.
    /// </summary>
    public bool AllowGrouping
    {
        get => _allowGrouping;
        set => SetField(ref _allowGrouping, value);
    }
}
