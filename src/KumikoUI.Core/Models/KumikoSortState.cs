namespace KumikoUI.Core.Models;

/// <summary>
/// One sorted column of a <see cref="KumikoViewState"/>: the column's name and its direction. The position in
/// <see cref="KumikoViewState.Sorts"/> is the sort priority (the first entry is the primary sort).
/// </summary>
/// <param name="ColumnKey">
/// The column's name: <see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/> (the rule
/// <see cref="KumikoLayoutState"/> uses), so a view model never needs the column objects.
/// </param>
/// <param name="Direction">
/// The sort direction. An entry with <see cref="KumikoSortDirection.None"/> is ignored when the state is applied.
/// </param>
public sealed record KumikoSortState(string ColumnKey, KumikoSortDirection Direction);
