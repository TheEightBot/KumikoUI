using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core;

// The style of cells a per-cell read-only rule locks (#358).
public sealed partial class KumikoRenderer
{
    // This frame's rule and style, or null when locked cells look like any other. Row measurement and auto-fit between
    // frames use the last frame's.
    private Func<object, KumikoColumn, bool>? _readOnlyResolver;
    private KumikoCellStyle? _readOnlyStyle;

    private void BeginReadOnlyFrame(KumikoStyle style, EditSession? editSession)
    {
        _readOnlyStyle = style.ReadOnlyCellStyle;
        _readOnlyResolver = _readOnlyStyle != null ? editSession?.CellReadOnlyResolver : null;
    }

    /// <summary>The read-only style when the rule locks the cell, else null. The rule runs only while a style is set.</summary>
    private KumikoCellStyle? ResolveReadOnlyStyle(object? dataItem, KumikoColumn column) =>
        _readOnlyResolver is { } resolver && dataItem != null && resolver(dataItem, column) ? _readOnlyStyle : null;
}
