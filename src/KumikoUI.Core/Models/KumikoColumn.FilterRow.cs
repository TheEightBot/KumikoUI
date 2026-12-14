using KumikoUI.Core.Components;

namespace KumikoUI.Core.Models;

// The column's cell in the filter row (#343).
public partial class KumikoColumn
{
    private bool _showInFilterRow = true;

    /// <summary>
    /// Whether the column has a cell in the filter row (<see cref="KumikoStyle.ShowFilterRow"/>). False leaves its cell
    /// blank; the column can still be filtered from its filter popup and from code. Default: true. The operator a
    /// filter cell starts with is the column's default operator (<see cref="DefaultTextFilterOperator"/>,
    /// <see cref="DefaultNumericFilterOperator"/>, <see cref="DefaultDateFilterOperator"/>). Columns that do not allow
    /// filtering, Image, Template and Selection columns have no filter cell, nor do text, number and date columns with
    /// <see cref="AllowConditionFilter"/> off.
    /// </summary>
    public bool ShowInFilterRow
    {
        get => _showInFilterRow;
        set => SetField(ref _showInFilterRow, value);
    }

    /// <summary>The filter cell's state: the operator the user picked and its cached display text. Null until it is used.</summary>
    internal FilterRowCellState? FilterRowState { get; set; }
}
