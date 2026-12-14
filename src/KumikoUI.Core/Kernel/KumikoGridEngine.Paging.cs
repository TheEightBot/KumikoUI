using KumikoUI.Core.Data;

namespace KumikoUI.Core.Kernel;

// Paging (#345): another page starts at its top, with the current cell on its first row in the column it was in.
public sealed partial class KumikoGridEngine
{
    private int _currentColumnBeforePage = -1;

    private void InitializePaging()
    {
        Source.Paging.PageChanging += (_, _) =>
            _currentColumnBeforePage = Selection.CurrentCell.IsValid ? Selection.CurrentCell.Column : _currentColumnBeforePage;
        Source.Paging.PageChanged += OnPageChanged;
    }

    private void OnPageChanged(object? sender, KumikoPageChangedEventArgs e)
    {
        Scroll.ScrollTo(Scroll.OffsetX, 0);
        int column = _currentColumnBeforePage;
        _currentColumnBeforePage = -1;
        // A current cell whose item is on the new page too (after a sort) stays on it.
        if (column >= 0 && !Selection.CurrentCell.IsValid && Source.RowCount > 0 && column < Source.Columns.Count)
            Selection.SetCurrentCell(0, column);
        _host?.InvalidateFrame();
    }
}
