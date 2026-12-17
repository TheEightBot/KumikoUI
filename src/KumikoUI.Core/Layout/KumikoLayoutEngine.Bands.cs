using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

// Making the columns of a header band wide enough for its text (#346).
public sealed partial class KumikoLayoutEngine
{
    /// <summary>
    /// The narrowest width that shows the whole header of <paramref name="band"/>: its text and the padding on both
    /// sides. Measured again only when the text or the font changed.
    /// </summary>
    internal float MeasureBandFitWidth(KumikoColumnBand band, IDrawingContext measuringContext, KumikoStyle style)
    {
        string header = band.Header ?? string.Empty;
        var font = band.HeaderCellStyle?.Font is { } own ? style.ScaleFont(own) : style.BandHeaderFont;
        var measured = band.HeaderMeasure;
        if (!measured.IsCurrentFor(header, font))
        {
            _headerMeasurePaint.Font = font;
            float width = header.Length > 0 ? measuringContext.MeasureText(header, _headerMeasurePaint).Width : 0f;
            measured.Store(header, font, float.IsNaN(width) || width < 0f ? 0f : width);
        }
        return MathF.Ceiling(measured.TextWidth) + (band.HeaderCellStyle?.Padding ?? style.HeaderPadding) * 2 + HeaderFitMargin;
    }

    /// <summary>
    /// Raises <see cref="KumikoColumn.HeaderFitWidth"/> of the columns under a band whose text is wider than they are,
    /// in proportion to their own. A column with an explicit width keeps it and counts with it, so a band over such
    /// columns only may still truncate its text. Call after <see cref="UpdateHeaderFitWidths"/>; does nothing without
    /// bands.
    /// </summary>
    private void FitBandHeaders(KumikoSource source, IDrawingContext measuringContext, KumikoStyle style)
    {
        int depth = source.BandDepth;
        if (depth == 0) return;

        var columns = source.DisplayColumnArray;
        // Inner bands first: raising their columns in proportion for an outer band keeps them wide enough
        for (int level = depth - 1; level >= 0; level--)
        {
            for (int i = 0; i < columns.Length;)
            {
                var band = source.BandAt(columns[i], level);
                int first = i++;
                if (band == null) continue;
                // By freeze mode, not by pane: the panes are settled only after the widths
                while (i < columns.Length && columns[i].FreezeMode == columns[first].FreezeMode &&
                       source.BandAt(columns[i], level) == band) i++;

                float flexible = 0f, fixedWidth = 0f;
                for (int c = first; c < i; c++)
                {
                    if (columns[c].HasExplicitWidth) fixedWidth += columns[c].Width;
                    else flexible += columns[c].HeaderFitWidth;
                }

                float needed = MeasureBandFitWidth(band, measuringContext, style) - fixedWidth;
                if (flexible <= 0f || flexible >= needed) continue;
                for (int c = first; c < i; c++)
                    if (!columns[c].HasExplicitWidth) columns[c].HeaderFitWidth *= needed / flexible;
            }
        }
    }
}
