namespace KumikoUI.Core.Models;

public partial class KumikoSelectionModel
{
    /// <summary>Moves the current cell to another row of the same column, selecting as the arrow keys do (#465).</summary>
    internal void NavigateToRow(int row, int totalRows) => MoveTo(row, _currentCell.Column, shift: false, totalRows);
}
