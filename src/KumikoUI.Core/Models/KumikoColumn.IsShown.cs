namespace KumikoUI.Core.Models;

// Hiding the columns the rows are grouped by (#382).
public partial class KumikoColumn
{
    /// <summary>
    /// Whether <see cref="KumikoSource.ShowGroupedColumns"/> hides the column because the rows are grouped by it. The
    /// source keeps it; <see cref="IsVisible"/>, the app's and the user's choice, is never touched.
    /// </summary>
    internal bool HiddenByGrouping { get; set; }

    /// <summary>
    /// Whether the grid shows the column: <see cref="IsVisible"/>, unless the rows are grouped by it and
    /// <see cref="KumikoSource.ShowGroupedColumns"/> is off. Raises <see cref="PropertyChanged"/> when the
    /// grouping changes it; when <see cref="IsVisible"/> does, only that property is reported.
    /// </summary>
    public bool IsShown => _isVisible && !HiddenByGrouping;

    /// <summary>Raises <see cref="PropertyChanged"/> for <see cref="IsShown"/>.</summary>
    internal void RaiseIsShownChanged() => RaisePropertyChanged(nameof(IsShown));
}
