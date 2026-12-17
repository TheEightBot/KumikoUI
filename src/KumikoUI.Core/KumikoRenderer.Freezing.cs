using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

public sealed partial class KumikoRenderer
{
    /// <summary>The dragged line beside a frozen pane (#381), at the column edge it would land on, in viewport coordinates.</summary>
    private void DrawFrozenDividerDrag(IDrawingContext ctx, ScrollState scroll, float top)
    {
        if (_inputController is not { FrozenDividerDrag: not ColumnFreezeMode.None } input) return;
        ctx.DrawLine(input.FrozenDividerX, top, input.FrozenDividerX, scroll.ViewportHeight,
            input.FrozenDividerDrag == ColumnFreezeMode.Left ? _paintCache.FrozenColumnDivider : _paintCache.RightFrozenColumnDivider);
    }
}
