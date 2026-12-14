using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// Where the details panels are (#341): under the cells of their rows, as wide as the viewport without the drag handle
/// column, whatever the horizontal scroll. The renderer and the input controller share it.
/// </summary>
internal static class RowDetailsGeometry
{
    /// <summary>The left edge and the width of every panel.</summary>
    public static (float Left, float Width) GetSpan(ScrollState scroll, KumikoStyle style)
    {
        float left = RowSwipe.BandLeft(style);
        return (left, Math.Max(0, RowSwipe.BandRight(scroll, style) - left));
    }

    /// <summary>The panel of <paramref name="row"/> in viewport coordinates, whole even when it is partly scrolled out; false when it shows none.</summary>
    public static bool TryGetBounds(int row, ScrollState scroll, KumikoStyle style, KumikoSource source, out KumikoRect bounds)
    {
        var rows = source.RowLayout;
        float height = rows.GetDetailsHeight(row, style);
        if (height <= 0)
        {
            bounds = default;
            return false;
        }
        var (left, width) = GetSpan(scroll, style);
        float top = KumikoScroller.GetRowY(source, style, scroll, row) + rows.GetCellHeight(row, style);
        bounds = new KumikoRect(left, top, width, height);
        return true;
    }
}
