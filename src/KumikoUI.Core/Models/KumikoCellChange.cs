namespace KumikoUI.Core.Models;

/// <summary>A cell value that was changed. A list of them is enough to undo a change of many cells.</summary>
/// <param name="Item">The cell's data item.</param>
/// <param name="Column">The cell's column.</param>
/// <param name="OldValue">The value before the change.</param>
/// <param name="NewValue">The value written.</param>
public readonly record struct KumikoCellChange(object Item, KumikoColumn Column, object? OldValue, object? NewValue);
