using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>One changed cell: whose, which column, and the value before and after.</summary>
/// <param name="Item">The row's item.</param>
/// <param name="Column">The cell's column.</param>
/// <param name="OldValue">The value before the change.</param>
/// <param name="NewValue">The value after the change.</param>
public readonly record struct KumikoCellChange(object Item, KumikoColumn Column, object? OldValue, object? NewValue);
