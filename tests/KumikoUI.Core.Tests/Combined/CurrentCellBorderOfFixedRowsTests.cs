using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>The current cell's border is drawn over the fill of a row that does not scroll (#356).</summary>
public class CurrentCellBorderOfFixedRowsTests
{
    [Theory]
    [InlineData("frozen", 0)]
    [InlineData("pinned", 0)]
    [InlineData("frozen bottom", 29)]
    [InlineData("pinned bottom", 29)]
    [InlineData("scrolling", 1)]
    public void TheBorder_IsDrawnLast_InTheRow(string kind, int row)
    {
        var g = new InputGrid(configure: x =>
        {
            switch (kind)
            {
                case "frozen": x.Source.FrozenRowCount = 1; break;
                case "pinned": x.Source.Pin(x.Items[5], KumikoPinPosition.Top); break;
                case "frozen bottom": x.Source.FrozenBottomRowCount = 1; break;
                case "pinned bottom": x.Source.Pin(x.Items[5], KumikoPinPosition.Bottom); break;
            }
            x.Select(row, 1);
        });

        var ops = g.RenderRecorded().Ops;

        var border = ops.LastOrDefault(o => o.Kind == DrawOpKind.DrawRect && o.Rect.X == 120 && o.Rect.Width == 80);
        Assert.NotNull(border);
        var y = border.Rect.Y + 1;
        Assert.DoesNotContain(ops, o => o.Index > border.Index && o.Kind == DrawOpKind.FillRect &&
            o.Visible is { } v && v.X <= 120 && v.Right >= 200 && v.Y <= y && v.Bottom >= y);
    }
}
