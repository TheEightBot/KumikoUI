using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// The search panel's width: at least 300, and wider when the placeholder or the count label needs it in the language,
/// font and text scale in use, up to what fits the grid. While it is open it only grows, so the box does not move with
/// every count.
/// </summary>
internal sealed partial class DrawnSearchPanel : IMeasuredPopup
{
    private const float ViewportMargin = 8f; // on both sides, when the panel is wider than its base width

    private float BaseWidth => 300f * _textScale;
    private float LeastCountWidth => 70f * _textScale;

    /// <summary>What the panel holds besides the box and the count label.</summary>
    private float FixedWidth => Padding * 2 + Gap * 2 + ButtonSize * 3;

    private float CountWidth => Math.Max(LeastCountWidth, _countWidth);

    internal float PanelWidth
    {
        get
        {
            float least = BaseWidth;
            float box = Math.Max(least - FixedWidth - LeastCountWidth, _placeholderWidth);
            float width = Math.Max(least, FixedWidth + box + CountWidth);
            return PopupViewport.Width > 0
                ? Math.Min(width, Math.Max(Math.Min(least, PopupViewport.Width), PopupViewport.Width - ViewportMargin * 2))
                : width;
        }
    }

    private KumikoStrings? _measuredStrings;
    private KumikoFont _measuredFont;
    private string? _measuredCount;
    private float _placeholderWidth; // of the box that shows the placeholder in full; 0 until the first frame
    private float _countWidth;       // the widest count label so far

    void IMeasuredPopup.Measure(IDrawingContext ctx) => MeasureTexts(ctx);

    private void MeasureTexts(IDrawingContext ctx)
    {
        var strings = _source.Strings;
        string count = CountText;
        bool same = ReferenceEquals(strings, _measuredStrings) && Font == _measuredFont;
        if (same && ReferenceEquals(count, _measuredCount)) return;

        var paint = Paints.Get(color: PlaceholderColor, font: Font);
        if (!same)
        {
            _measuredStrings = strings;
            _measuredFont = Font;
            _placeholderWidth = MathF.Ceiling(ctx.MeasureText(strings.SearchPlaceholder, paint).Width) + 12;
            _countWidth = MathF.Ceiling(ctx.MeasureText(strings.SearchNoMatches, paint).Width);
        }
        _measuredCount = count;
        if (count.Length > 0) _countWidth = Math.Max(_countWidth, MathF.Ceiling(ctx.MeasureText(count, paint).Width));
        Bounds = new KumikoRect(Bounds.X, Bounds.Y, PanelWidth, PanelHeight);
    }
}
