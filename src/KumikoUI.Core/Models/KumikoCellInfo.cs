namespace KumikoUI.Core.Models;

/// <summary>
/// A cell by identity: its data item and its column. Unlike a visible row and column position it stays valid through a
/// sort, a filter, a regroup and a column reorder.
/// </summary>
/// <param name="DataItem">The cell's data item.</param>
/// <param name="Column">The cell's column.</param>
public readonly record struct KumikoCellInfo(object DataItem, KumikoColumn Column);
