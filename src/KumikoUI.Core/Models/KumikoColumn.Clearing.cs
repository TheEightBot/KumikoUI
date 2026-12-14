namespace KumikoUI.Core.Models;

// The value a cleared cell gets (#387).
public partial class KumikoColumn
{
    /// <summary>
    /// The value the cells of this column get when they are cleared (the Delete key or a cut while cells are selected),
    /// converted to the property's type. <c>null</c>, the default, empties the cell: null for a reference or nullable
    /// property, and the type's default (0, false) for any other.
    /// </summary>
    public object? ClearValue { get; set; }
}
