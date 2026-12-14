using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// The chips of the grouping panel, for a drag over them (#347).
public sealed partial class KumikoHitTester
{
    /// <summary>
    /// The chip of grouping level <paramref name="index"/> in viewport coordinates: as drawn last, or estimated while no
    /// frame shows these groups yet (see <see cref="HitTestGroupPanel"/>).
    /// </summary>
    internal KumikoRect ChipBounds(int index, KumikoStyle style, KumikoSource dataSource)
    {
        var groups = dataSource.GroupDescriptions;
        float panelHeight = style.GroupPanelHeight;
        if (RenderedRegions is { } rendered && rendered.Matches(groups, panelHeight)) return rendered.Chips[index].Bounds;

        float chipX = InteractionGeometry.FirstChipX(
            dataSource.Strings.GroupPanelLabel.Length * style.GroupPanelLabelFont.Size * 0.6f, style);
        for (int i = 0; ; i++)
        {
            float width = InteractionGeometry.ChipWidth(ChipText(groups[i], dataSource.Columns).Length * style.GroupPanelFont.Size * 0.6f);
            if (i == index)
                return new KumikoRect(chipX, InteractionGeometry.ChipY(panelHeight), width, InteractionGeometry.ChipHeight);
            chipX = InteractionGeometry.NextChipX(chipX, width);
        }
    }
}
