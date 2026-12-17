namespace KumikoUI.Core.Input;

/// <summary>The part of the grid the keyboard acts on (<see cref="KumikoInputController.FocusArea"/>).</summary>
public enum KumikoFocusArea
{
    /// <summary>The rows: keys act on the selection's current cell.</summary>
    Cells,

    /// <summary>A cell of the filter row (see <see cref="KumikoUI.Core.Models.KumikoStyle.ShowFilterRow"/>).</summary>
    FilterRow,

    /// <summary>A column header, <see cref="KumikoInputController.FocusedHeader"/>.</summary>
    ColumnHeaders,

    /// <summary>A chip of the grouping panel.</summary>
    GroupPanel,
}
