using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

public sealed partial class KumikoRenderer
{
    /// <summary>The focus indicator of the column header that has the keyboard (#370), in the current cell's border.</summary>
    private void DrawHeaderFocus(IDrawingContext ctx, KumikoColumn column, KumikoRect header)
    {
        if (ReferenceEquals(_inputController?.FocusedHeader, column))
            ctx.DrawRect(header.Inflate(-1, -1), _paintCache.CurrentCellBorder);
    }
}
