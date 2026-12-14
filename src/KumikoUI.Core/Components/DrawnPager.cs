using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Data;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// The drawn pager (#345), a bar over a <see cref="KumikoPager"/>: first and previous page, a window of page numbers,
/// next and last page, the page size and the rows shown ("51-100 of 1,234"). The grid draws one below its rows while
/// paging is on. A bar narrower than <see cref="CompactWidth"/> shows "Page 3 of 25" instead of the page numbers; the
/// page size and the rows are left out when they do not fit. After a failed load it shows the message and a retry button.
/// </summary>
/// <remarks>
/// It lays itself out when the pager's state, its bounds or its font change; a frame that shows the same state measures
/// and allocates nothing.
/// </remarks>
public sealed class DrawnPager : DrawnComponent, IDrawnSemantics
{
    /// <summary>The width below which the page numbers are replaced by "Page 3 of 25".</summary>
    public const float CompactWidth = 480f;

    private const float ButtonWidth = 32f;
    private float _buttonWidth = ButtonWidth; // at the style's text scale
    private const float Gap = 4f;
    private const float EdgePadding = 8f;

    private readonly KumikoPager _pager;
    private readonly List<Item> _items = new();
    private readonly List<int> _pages = new();   // the page number window; -1 an ellipsis
    private readonly Dictionary<int, string> _semanticNames = new(); // of the last layout, so reading them again is free
    private LayoutKey _laidOut;
    private bool _hasLayout;

    private Item? _hover;
    private Item? _pressed;
    private PagerPart _focusPart = PagerPart.None;
    private int _focusPage;

    /// <summary>What the layout was made from; nothing is measured again while it stays the same.</summary>
    private readonly record struct LayoutKey(float X, float Y, float Width, float Height, KumikoFont Font, KumikoStrings Strings, CultureInfo Culture,
        KumikoPagerState State, int PageIndex, int PageCount, int Total, int First, int Last, int PageSize, int Options,
        bool CanNext, string? Error);

    /// <summary>One piece of the bar: a button, or (part None) a text.</summary>
    private readonly record struct Item(PagerPart Part, int Page, KumikoRect Bounds, string Text, bool Enabled,
        KumikoTextAlignment Alignment = KumikoTextAlignment.Center, bool IsError = false, bool Wraps = false);

    /// <summary>Creates a pager bar.</summary>
    /// <param name="pager">The paging state it shows and changes (<see cref="KumikoSource.Paging"/>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="pager"/> is null.</exception>
    public DrawnPager(KumikoPager pager)
    {
        ArgumentNullException.ThrowIfNull(pager);
        _pager = pager;
    }

    // ── Styling ──────────────────────────────────────────────────

    /// <summary>The font of every text.</summary>
    public KumikoFont Font { get; set; } = new("Default", 12);

    /// <summary>The background of the bar.</summary>
    public KumikoColor BackgroundColor { get; set; } = new(245, 245, 245);

    /// <summary>The color of the texts and the arrows.</summary>
    public KumikoColor TextColor { get; set; } = new(30, 30, 30);

    /// <summary>The fill of the current page's button and the retry button, and the focus outline.</summary>
    public KumikoColor AccentColor { get; set; } = new(0, 120, 215);

    /// <summary>The line above the bar.</summary>
    public KumikoColor BorderColor { get; set; } = new(200, 200, 200);

    /// <summary>The color of the message after a failed load.</summary>
    public KumikoColor ErrorTextColor { get; set; } = new(176, 0, 32);

    /// <summary>Takes the colors, the font and the icons from a grid style.</summary>
    /// <param name="style">The style.</param>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is null.</exception>
    public void ApplyTheme(KumikoStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        IconProvider = style.IconProvider;
        Font = style.PagerFont ?? style.CellFont;
        _buttonWidth = ButtonWidth * style.TextScale;
        BackgroundColor = style.PagerBackgroundColor ?? style.HeaderBackgroundColor;
        TextColor = style.PagerTextColor ?? style.HeaderTextColor;
        AccentColor = style.PagerAccentColor ?? style.AccentColor;
        BorderColor = style.HeaderBorderColor;
        ErrorTextColor = style.PagerErrorTextColor ?? style.LoadMoreErrorTextColor;
    }

    // ── Events ───────────────────────────────────────────────────

    /// <summary>
    /// Raised when the page-size button is used, to show the sizes (<see cref="KumikoPager.PageSizeOptions"/>) at
    /// <see cref="PageSizeBounds"/>; the grid opens a menu. Without a handler the button steps to the next size.
    /// </summary>
    public event EventHandler? PageSizeMenuRequested;

    /// <summary>Raised with the name of the button the keyboard moved to, for the screen reader.</summary>
    internal event Action<string>? AnnouncementRequested;

    /// <summary>Asked before a user gesture changes the page; false keeps it (an open edit that is refused).</summary>
    internal Func<bool>? BeforeChange { get; set; }

    /// <summary>The page-size button on the last frame, in the bar's coordinates; empty when it is not shown.</summary>
    public KumikoRect PageSizeBounds => Find(PagerPart.PageSize)?.Bounds ?? KumikoRect.Empty;

    // ── Layout ───────────────────────────────────────────────────

    private void EnsureLayout(IDrawingContext ctx)
    {
        var key = new LayoutKey(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, Font, _pager.Strings, _pager.Culture, _pager.State, _pager.PageIndex,
            _pager.PageCount, _pager.TotalItemCount, _pager.FirstRowNumber, _pager.LastRowNumber, _pager.PageSize,
            _pager.PageSizeOptions.Count, _pager.CanGoNext, _pager.ErrorText);
        if (_hasLayout && key == _laidOut) return;
        _laidOut = key;
        _hasLayout = true;
        _items.Clear();
        _semanticNames.Clear();

        var paint = Paints.Get(color: TextColor, font: Font);
        float Measure(string text) => ctx.MeasureText(text, paint).Width;
        string Number(int value) => value.ToString("N0", key.Culture);

        var b = Bounds;
        float height = Math.Max(0, Math.Min(_buttonWidth, b.Height - 8));
        float y = b.Y + (b.Height - height) / 2;
        bool compact = b.Width < CompactWidth * _buttonWidth / ButtonWidth;
        bool failed = key.State == KumikoPagerState.Failed;
        float x = b.X + EdgePadding;
        float right = b.Right - EdgePadding;

        void Button(PagerPart part, int page, string text, float width, bool enabled)
        {
            _items.Add(new Item(part, page, new KumikoRect(x, y, width, height), text, enabled));
            x += width + Gap;
        }

        // A failed page on a narrow bar: without room for the message, First and Last make way for it
        string message = failed ? key.Error ?? key.Strings.PagerLoadFailed : string.Empty;
        float messageNeeds = failed ? Measure(message) + 1 : 0;
        float retryWidth = failed ? Measure(key.Strings.PagerRetry) + 2 * EdgePadding : 0;
        bool showEnds = !failed || !compact ||
            messageNeeds <= right - x - 4 * (_buttonWidth + Gap) - retryWidth - EdgePadding;

        if (showEnds) Button(PagerPart.First, 0, string.Empty, _buttonWidth, _pager.CanGoFirst);
        Button(PagerPart.Previous, 0, string.Empty, _buttonWidth, _pager.CanGoPrevious);
        if (compact || key.PageCount < 0)
        {
            string label = key.PageCount >= 0
                ? string.Format(key.Culture, key.Strings.PagerPageOf, Number(key.PageIndex + 1), Number(key.PageCount))
                : string.Format(key.Culture, key.Strings.PagerPage, Number(key.PageIndex + 1));
            float room = right - x - 2 * (_buttonWidth + Gap);
            if (!failed || !compact)
            {
                float width = Math.Max(0, Math.Min(Measure(label) + 2 * Gap, room));
                _items.Add(new Item(PagerPart.None, 0, new KumikoRect(x, y, width, height), label, true));
                x += width + Gap;
            }
        }
        else
        {
            FillPageWindow(key.PageIndex, key.PageCount);
            foreach (int page in _pages)
            {
                if (page < 0)
                {
                    _items.Add(new Item(PagerPart.None, 0, new KumikoRect(x, y, _buttonWidth / 2, height), "…", true));
                    x += _buttonWidth / 2 + Gap;
                    continue;
                }
                string text = Number(page + 1);
                Button(PagerPart.Page, page, text, Math.Max(_buttonWidth, Measure(text) + 2 * EdgePadding), true);
            }
        }
        Button(PagerPart.Next, 0, string.Empty, _buttonWidth, _pager.CanGoNext);
        if (showEnds) Button(PagerPart.Last, 0, string.Empty, _buttonWidth, _pager.CanGoLast);

        if (failed)
        {
            var bounds = new KumikoRect(Math.Max(x, right - retryWidth), y, retryWidth, height);
            float messageWidth = Math.Min(messageNeeds, bounds.X - EdgePadding - x);
            if (messageWidth > _buttonWidth)
            {
                // On more lines where one is too narrow, in the full height of the bar
                bool wraps = messageNeeds > messageWidth;
                _items.Add(new Item(PagerPart.None, 0,
                    new KumikoRect(bounds.X - EdgePadding - messageWidth, wraps ? b.Y : y, messageWidth, wraps ? b.Height : height),
                    message, true, KumikoTextAlignment.Right, IsError: true, Wraps: wraps));
            }
            _items.Add(new Item(PagerPart.Retry, 0, bounds, key.Strings.PagerRetry, true));
            return;
        }

        if (key.Last > 0)
        {
            string rows = key.Total >= 0
                ? string.Format(key.Culture, key.Strings.PagerRows, Number(key.First), Number(key.Last), Number(key.Total))
                : string.Format(key.Culture, key.Strings.PagerRowsUnknownTotal, Number(key.First), Number(key.Last));
            float width = Measure(rows) + 1;
            if (right - width >= x + Gap)
            {
                _items.Add(new Item(PagerPart.None, 0, new KumikoRect(right - width, y, width, height), rows, true, KumikoTextAlignment.Right));
                right -= width + 2 * EdgePadding;
            }
        }

        if (key.Options >= 2)
        {
            // The size button, and its label when there is room for that too
            string size = Number(key.PageSize);
            float width = Measure(size) + 2 * EdgePadding + 14;
            if (right - width < x + Gap) return;
            _items.Add(new Item(PagerPart.PageSize, 0, new KumikoRect(right - width, y, width, height), size, true, KumikoTextAlignment.Left));
            right -= width + Gap;
            float labelWidth = Measure(key.Strings.PagerPageSize) + 1;
            if (right - labelWidth >= x + Gap)
                _items.Add(new Item(PagerPart.None, 0, new KumikoRect(right - labelWidth, y, labelWidth, height),
                    key.Strings.PagerPageSize, true, KumikoTextAlignment.Right));
        }
    }

    /// <summary>The first and the last page, the current one and its neighbors, with -1 where pages are left out.</summary>
    private void FillPageWindow(int current, int count)
    {
        _pages.Clear();
        int from = Math.Max(1, Math.Min(current - 1, count - 5)), to = Math.Min(count - 2, Math.Max(current + 1, 4));
        if (count > 0) _pages.Add(0);
        if (from == 2) from = 1; // an ellipsis in place of one page saves nothing
        if (to == count - 3) to = count - 2;
        if (from > 1) _pages.Add(-1);
        for (int page = from; page <= to; page++) _pages.Add(page);
        if (to < count - 2) _pages.Add(-1);
        if (count > 1) _pages.Add(count - 1);
    }

    // ── Drawing ──────────────────────────────────────────────────

    /// <inheritdoc/>
    public override void OnDraw(IDrawingContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        if (!IsVisible) return;
        EnsureLayout(ctx);
        ctx.FillRect(Bounds, Paints.Get(color: BackgroundColor));
        ctx.DrawLine(Bounds.X, Bounds.Y, Bounds.Right, Bounds.Y, Paints.Get(color: BorderColor));

        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            bool current = item.Part == PagerPart.Page && item.Page == _laidOut.PageIndex;
            bool filled = current || item.Part == PagerPart.Retry;
            bool active = IsEnabled && item.Enabled;
            if (filled) ctx.FillRoundRect(item.Bounds, 4, Paints.Get(color: AccentColor));
            if (item.Part != PagerPart.None && active && (Is(_hover, item) || Is(_pressed, item)))
                ctx.FillRoundRect(item.Bounds, 4, Paints.Get(color: AccentColor.WithAlpha(Is(_pressed, item) ? (byte)70 : (byte)35)));

            var color = item.IsError ? ErrorTextColor : filled ? OnAccent() : active ? TextColor : TextColor.WithAlpha(90);
            switch (item.Part)
            {
                case PagerPart.First: DrawArrow(ctx, item.Bounds, color, left: true, bar: true); break;
                case PagerPart.Previous: DrawArrow(ctx, item.Bounds, color, left: true, bar: false); break;
                case PagerPart.Next: DrawArrow(ctx, item.Bounds, color, left: false, bar: false); break;
                case PagerPart.Last: DrawArrow(ctx, item.Bounds, color, left: false, bar: true); break;
                case PagerPart.PageSize:
                    var r = item.Bounds;
                    ctx.DrawRoundRect(r, 4, Paints.Get(color: BorderColor));
                    ctx.DrawTextInRect(item.Text, new KumikoRect(r.X + EdgePadding, r.Y, r.Width - EdgePadding, r.Height),
                        Paints.Get(color: color, font: Font), KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
                    IconProvider.DrawIcon(ctx, KumikoIcon.DropDown, new KumikoRect(r.Right - 18, r.Y + (r.Height - 10) / 2, 10, 10),
                        Paints.Get(color: color, strokeWidth: 1.5f));
                    break;
                default:
                    ctx.DrawTextInRect(item.Text, item.Bounds, Paints.Get(color: color, font: Font), item.Alignment,
                        KumikoVerticalAlignment.Center, clip: true, item.Wraps ? KumikoTextWrap.Word : KumikoTextWrap.None);
                    break;
            }
            if (IsFocused && item.Part == _focusPart && item.Page == _focusPage && item.Part != PagerPart.None)
                ctx.DrawRoundRect(item.Bounds, 4, Paints.Get(color: filled ? TextColor : AccentColor, strokeWidth: 2));
        }
    }

    /// <summary>White or black, whichever reads better on the accent.</summary>
    private KumikoColor OnAccent() =>
        AccentColor.R * 299 + AccentColor.G * 587 + AccentColor.B * 114 > 150_000 ? KumikoColor.Black : KumikoColor.White;

    private void DrawArrow(IDrawingContext ctx, KumikoRect bounds, KumikoColor color, bool left, bool bar)
    {
        float half = 4f * _buttonWidth / ButtonWidth;
        var paint = Paints.Get(color: color, strokeWidth: 1.5f);
        float cx = bounds.X + bounds.Width / 2, cy = bounds.Y + bounds.Height / 2;
        float tip = left ? cx - half / 2 : cx + half / 2, back = left ? cx + half / 2 : cx - half / 2;
        ReadOnlySpan<KumikoPoint> points = stackalloc KumikoPoint[3]
        {
            new KumikoPoint(back, cy - half), new KumikoPoint(tip, cy), new KumikoPoint(back, cy + half),
        };
        ctx.DrawPolyline(points, paint);
        if (!bar) return;
        float barX = left ? tip - 3 : tip + 3;
        ctx.DrawLine(barX, cy - half, barX, cy + half, paint);
    }

    private static bool Is(Item? candidate, Item item) =>
        candidate is { } c && c.Part == item.Part && c.Page == item.Page;

    // ── Pointer ──────────────────────────────────────────────────

    /// <summary>The button at a point: its whole height of the bar takes the press.</summary>
    private Item? ButtonAt(float x, float y)
    {
        if (y < Bounds.Y || y >= Bounds.Bottom) return null;
        foreach (var item in _items)
            if (item.Part != PagerPart.None && x >= item.Bounds.X - Gap / 2 && x < item.Bounds.Right + Gap / 2) return item;
        return null;
    }

    private Item? Find(PagerPart part)
    {
        foreach (var item in _items)
            if (item.Part == part) return item;
        return null;
    }

    /// <summary>Whether a press at the point would do something: the pointer shows a hand.</summary>
    internal bool IsActionAt(float x, float y) => IsEnabled && ButtonAt(x, y) is { Enabled: true };

    /// <inheritdoc/>
    public override bool OnPointerDown(KumikoPointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!IsEnabled) return false;
        _pressed = ButtonAt(e.X, e.Y);
        InvalidateVisual();
        return true;
    }

    /// <inheritdoc/>
    public override bool OnPointerMove(KumikoPointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var at = ButtonAt(e.X, e.Y);
        if (_pressed is { } pressed && !Is(at, pressed)) _pressed = null; // dragged off: releasing does nothing
        SetHover(e.DeviceType == KumikoPointerDeviceType.Touch ? null : at);
        return true;
    }

    private void SetHover(Item? hover)
    {
        if (hover?.Part == _hover?.Part && hover?.Page == _hover?.Page) return;
        _hover = hover;
        InvalidateVisual();
    }

    /// <summary>The pointer left the bar.</summary>
    internal void ClearHover() => SetHover(null);

    /// <inheritdoc/>
    public override bool OnPointerUp(KumikoPointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var pressed = _pressed;
        _pressed = null;
        InvalidateVisual();
        if (pressed is { } item && Is(ButtonAt(e.X, e.Y), item)) Activate(item);
        return true;
    }

    /// <inheritdoc/>
    public override void OnPointerCancel(KumikoPointerEventArgs e)
    {
        _pressed = null;
        InvalidateVisual();
    }

    private void Activate(Item item)
    {
        if (!item.Enabled || !IsEnabled) return;
        if (item.Part == PagerPart.Page && item.Page == _pager.PageIndex && _pager.State == KumikoPagerState.Idle) return;
        if (BeforeChange?.Invoke() == false) return;
        const KumikoPageChangeReason user = KumikoPageChangeReason.User;
        switch (item.Part)
        {
            case PagerPart.First: _pager.GoTo(0, user); break;
            case PagerPart.Previous: _pager.Step(-1, user); break;
            case PagerPart.Next: _pager.Step(1, user); break;
            case PagerPart.Last: _pager.Last(user); break;
            case PagerPart.Page: _pager.GoTo(item.Page, user); break;
            case PagerPart.Retry: _pager.Reload(); break;
            case PagerPart.PageSize:
                if (PageSizeMenuRequested is { } handler) handler(this, EventArgs.Empty);
                else StepPageSize();
                break;
        }
        InvalidateVisual();
    }

    private void StepPageSize()
    {
        var options = _pager.PageSizeOptions;
        int at = -1;
        for (int i = 0; i < options.Count; i++)
            if (options[i] == _pager.PageSize) at = i;
        _pager.PageSize = options[(at + 1) % options.Count];
    }

    // ── Keyboard ─────────────────────────────────────────────────

    /// <summary>
    /// Left and Right move between the buttons, Home and End to the first and the last, Enter and Space press one.
    /// Other keys are left to the grid.
    /// </summary>
    /// <param name="e">The key.</param>
    /// <returns>Whether the key was used.</returns>
    public override bool OnKeyDown(KumikoKeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!IsFocused || !IsEnabled || e.HasCommand || e.HasAlt) return false;
        switch (e.Key)
        {
            case KumikoKey.Left: MoveFocus(-1); return true;
            case KumikoKey.Right: MoveFocus(1); return true;
            case KumikoKey.Home: FocusAt(0, 1); return true;
            case KumikoKey.End: FocusAt(_items.Count - 1, -1); return true;
            case KumikoKey.Enter or KumikoKey.Space:
                int index = FocusedIndex();
                if (index >= 0) Activate(_items[index]);
                return true;
            default: return false;
        }
    }

    /// <inheritdoc/>
    protected override void OnGotFocus()
    {
        // The current page's button, or the first one that does something.
        _focusPart = PagerPart.Page;
        _focusPage = _pager.PageIndex;
        if (FocusedIndex() < 0) FocusAt(0, 1);
        else Announce(_items[FocusedIndex()]);
    }

    private int FocusedIndex()
    {
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Part != PagerPart.None && _items[i].Part == _focusPart && _items[i].Page == _focusPage) return i;
        return -1;
    }

    private void MoveFocus(int step)
    {
        int from = FocusedIndex();
        if (from < 0) FocusAt(step > 0 ? 0 : _items.Count - 1, step);
        else FocusAt(from + step, step);
    }

    private void FocusAt(int index, int step)
    {
        for (; index >= 0 && index < _items.Count; index += step)
        {
            var item = _items[index];
            if (item.Part == PagerPart.None || !item.Enabled) continue;
            _focusPart = item.Part;
            _focusPage = item.Page;
            Announce(item);
            InvalidateVisual();
            return;
        }
    }

    private void Announce(Item item) => AnnouncementRequested?.Invoke(NameOf(item));

    private string NameOf(Item item)
    {
        var strings = _pager.Strings;
        return item.Part switch
        {
            PagerPart.First => strings.PagerFirst,
            PagerPart.Previous => strings.PagerPrevious,
            PagerPart.Next => strings.PagerNext,
            PagerPart.Last => strings.PagerLast,
            PagerPart.Page => string.Format(_pager.Culture, strings.PagerPage, item.Text),
            PagerPart.PageSize => $"{strings.PagerPageSize}: {item.Text}",
            _ => item.Text,
        };
    }

    // ── Accessibility ────────────────────────────────────────────

    // A button is numbered by what it does, so it stays the same element when the pages around it change; the labels are
    // numbered after all buttons, in their order
    private const int LabelItems = 1_000_000_000;
    private const int PageItems = 16;

    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.Toolbar;

    string? IDrawnSemantics.SemanticName => _pager.Strings.PagerLabel;

    int IDrawnSemantics.FocusedSemanticItem =>
        IsFocused && FocusedIndex() is >= 0 and var index ? SemanticNumber(_items[index]) : -1;

    int IDrawnSemantics.SemanticItemCount => _items.Count;

    private static int SemanticNumber(Item item) => item.Part == PagerPart.Page ? PageItems + item.Page : (int)item.Part;

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Part != PagerPart.None) buffer.Add(SemanticNumber(_items[i]));
            else if (_items[i].Text != "…") buffer.Add(LabelItems + i);
        }
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        info = default;
        if (item >= LabelItems)
        {
            int label = item - LabelItems;
            if (label >= _items.Count || _items[label].Part != PagerPart.None) return false;
            info = new DrawnSemanticItem { Role = KumikoSemanticRole.Text, Name = _items[label].Text, Bounds = _items[label].Bounds };
            return true;
        }
        for (int i = 0; i < _items.Count; i++)
        {
            var button = _items[i];
            if (button.Part == PagerPart.None || SemanticNumber(button) != item) continue;
            if (!_semanticNames.TryGetValue(item, out string? name)) _semanticNames[item] = name = NameOf(button);
            info = DrawnSemanticItem.Button(name, button.Bounds, IsEnabled && button.Enabled);
            if (button.Part == PagerPart.Page && button.Page == _pager.PageIndex) info.States |= KumikoSemanticStates.Selected;
            return true;
        }
        return false;
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        if (action != KumikoSemanticActions.Activate) return false;
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Part == PagerPart.None || SemanticNumber(_items[i]) != item || !_items[i].Enabled) continue;
            Activate(_items[i]);
            return true;
        }
        return false;
    }

    /// <summary>The buttons of the last frame with their names, for tests and accessibility.</summary>
    internal IEnumerable<(PagerPart Part, int Page, KumikoRect Bounds, string Name, bool Enabled)> Buttons =>
        _items.Where(i => i.Part != PagerPart.None).Select(i => (i.Part, i.Page, i.Bounds, NameOf(i), i.Enabled));

    /// <summary>The texts of the last frame that are not buttons.</summary>
    internal IEnumerable<string> Labels => _items.Where(i => i.Part == PagerPart.None).Select(i => i.Text);
}

/// <summary>What a piece of <see cref="DrawnPager"/> does.</summary>
internal enum PagerPart
{
    None,
    First,
    Previous,
    Page,
    Next,
    Last,
    PageSize,
    Retry,
}
