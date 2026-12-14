using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// The popup's width: what its labels, buttons and operator names need in the language, font and text scale in use,
/// from <see cref="BaseWidth"/> up to what fits the grid. Both pages count, so switching between them keeps the width. The
/// listed values never widen it: a long one is shortened, and its full text stays in the accessibility tree.
/// Where the grid is too narrow for two labels next to each other, they go below each other.
/// </summary>
public sealed partial class DrawnFilterPopup : IMeasuredPopup
{
    /// <summary>The least width, at a text scale of 1.</summary>
    private const float BaseWidth = 220f;

    /// <summary>The widest a predefined filter's label, which the app writes, makes the popup (at a text scale of 1).</summary>
    private const float MaxPredefinedFilterWidth = 360f;

    private const float ViewportMargin = 4f; // on both sides, when the popup is wider than its base width
    private const float LabelGap = 4f;       // after a label
    private const float ButtonPadding = 6f;  // on both sides of a button's text
    private const float SortLabelX = 18f;    // after the arrow
    private const float SelectLabelX = 24f;  // after the check box

    /// <summary>What the labels were measured for; nothing is measured again while it stays the same.</summary>
    private readonly record struct WidthKey(KumikoStrings Strings, KumikoFont SmallFont, KumikoFont OperatorFont, float TextScale, string? Note);

    private WidthKey _measuredFor;
    private float _labelsWidth;     // the popup's width with every label in full; 0 until the first frame
    private float _sortPairWidth;   // the content width the two sort labels need next to each other
    private float _selectPairWidth; // the same for Select All and Deselect All

    private float PopupWidth
    {
        get
        {
            float least = BaseWidth * _textScale;
            float width = Math.Max(least, _labelsWidth);
            return PopupViewport.Width > 0
                ? Math.Min(width, Math.Max(Math.Min(least, PopupViewport.Width), PopupViewport.Width - ViewportMargin * 2))
                : width;
        }
    }

    private bool StacksSortRows => _sortPairWidth > PopupWidth - PopupPadding * 2;
    private bool StacksSelectRows => _selectPairWidth > PopupWidth - PopupPadding * 2;

    private float SortSectionHeight => StacksSortRows ? SortRowHeight * 2 : SortRowHeight;
    private float SelectSectionHeight => StacksSelectRows ? ButtonRowHeight * 2 : ButtonRowHeight;

    /// <summary>The two halves of a section, or its two rows when the labels do not fit next to each other.</summary>
    private static (KumikoRect First, KumikoRect Second) Pair(float x, float y, float width, float rowHeight, bool stacked) => stacked
        ? (new KumikoRect(x, y, width, rowHeight), new KumikoRect(x, y + rowHeight, width, rowHeight))
        : (new KumikoRect(x, y, width / 2, rowHeight), new KumikoRect(x + width / 2, y, width / 2, rowHeight));

    void IMeasuredPopup.Measure(IDrawingContext ctx) => MeasureLabels(ctx);

    private void MeasureLabels(IDrawingContext ctx)
    {
        var key = new WidthKey(Strings, SmallFont, _operators[0].Font, _textScale, ValuesNote);
        if (key == _measuredFor) return;
        _measuredFor = key;

        var strings = key.Strings;
        var paint = Paints.Get(color: TextColor, font: SmallFont, isAntiAlias: true);
        float Text(string? text) => string.IsNullOrEmpty(text) ? 0 : MathF.Ceiling(ctx.MeasureText(text, paint).Width);

        var firstSort = _column.FirstSortDirection;
        _sortPairWidth = 2 * (SortLabelX + LabelGap + Math.Max(
            Text(strings.SortLabel(_column.ColumnType, firstSort)),
            Text(strings.SortLabel(_column.ColumnType, KumikoColumn.Opposite(firstSort)))));
        _selectPairWidth = 2 * (SelectLabelX + LabelGap + Math.Max(Text(strings.FilterSelectAll), Text(strings.FilterDeselectAll)));

        float content = Math.Max(_sortPairWidth, _selectPairWidth);
        float button = Math.Max(Text(strings.FilterOk), Math.Max(Text(strings.FilterCancel), Text(strings.FilterClear)));
        content = Math.Max(content, 3 * (button + ButtonPadding * 2) + 8);
        content = Math.Max(content, Text(strings.FilterSearchPlaceholder) + 12);
        content = Math.Max(content, Text(key.Note) + 8);

        float predefined = 0;
        foreach (var item in _quick) predefined = Math.Max(predefined, Text(item.Text));
        if (predefined > 0)
            content = Math.Max(content, Math.Min(predefined + CheckboxSize + 14, MaxPredefinedFilterWidth * _textScale));

        if (HasConditionPage)
        {
            // Room for the dot of the page that is not shown, on both sides as the text is centered
            float tab = Math.Max(Text(strings.FilterValuesTab), Text(strings.FilterConditionsTab)) + 2 * 10;
            float combination = Math.Max(Text(strings.FilterAnd), Text(strings.FilterOr)) + ButtonPadding * 2;
            content = Math.Max(content, 2 * (Math.Max(tab, combination) + 2));
            content = Math.Max(content, Text(strings.FilterValuePlaceholder) + 12);
            content = Math.Max(content, Text(_kind == FilterConditionKind.Date ? strings.EnterDate : strings.EnterNumber));

            var box = _operators[0];
            paint = Paints.Get(color: TextColor, font: box.Font, isAntiAlias: true);
            foreach (var item in box.Items)
                content = Math.Max(content, Text(item.DisplayText) + box.ArrowWidth + box.Padding * 2);
        }

        _labelsWidth = content + PopupPadding * 2;
        Resize();
    }

    /// <summary>Takes a new <see cref="DrawnComponent.PopupViewport"/> into account; nothing when the width stays.</summary>
    internal void FitToViewport()
    {
        if (Bounds.Width != PopupWidth) Resize();
    }

    private void Resize() => Bounds = new KumikoRect(Bounds.X, Bounds.Y, PopupWidth, ComputePopupHeight());
}
