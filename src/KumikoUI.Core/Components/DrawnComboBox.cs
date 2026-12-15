using System.Globalization;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// Fully custom-drawn combo box with dropdown popup.
/// Supports item selection, keyboard navigation, and filterable search; a drop-down with several columns
/// (<see cref="DropdownColumns"/>), and auto-complete from an asynchronous <see cref="ItemsProvider"/>.
/// </summary>
public sealed partial class DrawnComboBox : DrawnComponent, IValueEditor
{
    private readonly List<DrawnComboBoxItem> _items = new();
    private int _selectedIndex = -1;
    private int _highlightedIndex = -1;
    private bool _isDropdownOpen;
    private int _pressedItemIndex = -1;
    private string _filterText = string.Empty;
    private List<DrawnComboBoxItem>? _filteredItems;
    // The selected item when it is not in the list: the current value while an auto-complete search shows other
    // items, or a value SetSelectedValue(value, text) kept although no item has it. _selectedIndex is -1 then.
    private DrawnComboBoxItem? _retainedSelection;
    private DrawnComboBoxItem? _selectionAtOpen;
    // Free-text mode (AllowsFreeText): the text typed since the last pick, committed when it matches no item
    private string? _freeText;
    private string? _freeTextAtOpen;
    private KumikoComparer _comparer = KumikoComparer.Default;

    // Pointer state of a press in the open dropdown: on the list (a tap picks, a drag scrolls) or the scrollbar
    private PressTarget _pressTarget;
    private float _pressY;
    private float _lastPanY;
    private bool _isPanning;
    private float _scrollbarGrab;

    private const float DragThreshold = 6f;
    private const float ScrollbarHitWidth = 12f;
    private const float MinThumbHeight = 20f;
    private const int WheelItemsPerNotch = 3;

    private enum PressTarget { None, List, Scrollbar }

    // ── Style ───────────────────────────────────────────────────

    /// <summary>Font used for both the selected text and dropdown items.</summary>
    public KumikoFont Font { get; set; } = new("Default", 13);
    /// <summary>Text color for items and the selected display text.</summary>
    public KumikoColor TextColor { get; set; } = new(30, 30, 30);
    /// <summary>Background fill color of the main combo box area.</summary>
    public KumikoColor BackgroundColor { get; set; } = KumikoColor.White;
    /// <summary>Border color of the combo box when not focused.</summary>
    public KumikoColor BorderColor { get; set; } = new(180, 180, 180);
    /// <summary>Border color applied when the combo box has input focus.</summary>
    public KumikoColor FocusedBorderColor { get; set; } = new(0, 120, 215);
    /// <summary>Background fill color of the dropdown list area.</summary>
    public KumikoColor DropdownBackgroundColor { get; set; } = KumikoColor.White;
    /// <summary>Color used to highlight the item under the pointer or keyboard focus.</summary>
    public KumikoColor HighlightColor { get; set; } = new(0, 120, 215, 40);
    /// <summary>Color of the dropdown toggle arrow.</summary>
    public KumikoColor ArrowColor { get; set; } = new(100, 100, 100);
    /// <summary>Horizontal padding inside the combo box text area.</summary>
    public float Padding { get; set; } = 6f;
    /// <summary>Width reserved for the dropdown arrow button.</summary>
    public float ArrowWidth { get; set; } = 24f;
    private float _textScale = 1f; // of the grid's style (#367)
    /// <summary>Height of each item row in the dropdown list.</summary>
    public float ItemHeight { get; set; } = 28f;
    /// <summary>Maximum height of the dropdown list before scrolling is enabled.</summary>
    public float MaxDropdownHeight { get; set; } = 200f;
    /// <summary>Current vertical scroll offset within the dropdown list.</summary>
    public float DropdownScrollOffset { get; set; }

    // ── Theming ─────────────────────────────────────────────────

    /// <summary>
    /// Sets the font of the selected text and the dropdown items, so the editor draws and measures its text like the grid's cells.
    /// <see cref="ApplyTheme"/> calls it with the grid's cell font; the grid calls it again with the column's
    /// own font when the column has one.
    /// </summary>
    /// <param name="font">The font to use: family, size, bold and italic.</param>
    public void ApplyFont(KumikoFont font)
    {
        Font = font;
        InvalidateVisual();
    }

    /// <summary>
    /// Applies theme colors from a <see cref="KumikoStyle"/> so the combo box
    /// visually matches the current grid theme.
    /// </summary>
    public void ApplyTheme(KumikoStyle style)
    {
        IconProvider = style.IconProvider;
        ItemHeight *= style.TextScale / _textScale;
        _textScale = style.TextScale;
        ApplyFont(style.CellFont);
        var bg = style.BackgroundColor;
        var txt = style.CellTextColor;

        TextColor = txt;
        BackgroundColor = bg;
        BorderColor = style.GridLineColor;
        FocusedBorderColor = style.AccentColor;
        DropdownBackgroundColor = bg;
        HighlightColor = style.AccentColor.WithAlpha(40);

        // Arrow: midpoint between text and background
        ArrowColor = new KumikoColor(
            (byte)((txt.R + bg.R) / 2),
            (byte)((txt.G + bg.G) / 2),
            (byte)((txt.B + bg.B) / 2));
    }

    // ── Properties ──────────────────────────────────────────────

    /// <summary>Items in the dropdown.</summary>
    public IReadOnlyList<DrawnComboBoxItem> Items => _items;

    /// <summary>
    /// The selected item's index in <see cref="Items"/>: -1 when nothing is selected, or when the selected item is not in
    /// the list (<see cref="SetSelectedValue(object?, string)"/>, the current value while an auto-complete search shows
    /// other items). Setting it selects that item.
    /// </summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_selectedIndex == value && _retainedSelection == null) return;
            var old = SelectedItem;
            _selectedIndex = Math.Clamp(value, -1, _items.Count - 1);
            _retainedSelection = null;
            RaiseValueChanged(old?.Value, SelectedValue);
            InvalidateVisual();
        }
    }

    /// <summary>The selected item (null if none); it may be one that is not in <see cref="Items"/> (see <see cref="SelectedIndex"/>).</summary>
    public DrawnComboBoxItem? SelectedItem =>
        _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : _retainedSelection;

    /// <summary>The value of the selected item.</summary>
    public object? SelectedValue => SelectedItem?.Value;

    /// <summary>Display text of the selected item.</summary>
    public string SelectedText => SelectedItem?.DisplayText ?? string.Empty;

    /// <summary>Is the dropdown currently open?</summary>
    public bool IsDropdownOpen => _isDropdownOpen;

    /// <summary>
    /// Enable search/filter mode: typed characters narrow the dropdown to the items containing them. When
    /// false, a typed character jumps to the next item starting with it. In a grid, set from
    /// <see cref="KumikoColumn.EditorIsFilterable"/>.
    /// </summary>
    public bool IsFilterable
    {
        get => _isFilterable;
        set { _isFilterable = value; _filteredItems = null; }
    }
    private bool _isFilterable;

    /// <summary>
    /// Whether typing edits a search text (shown in the box while the drop-down is open) instead of jumping between
    /// items: <see cref="IsFilterable"/>, or an <see cref="ItemsProvider"/> to search with.
    /// </summary>
    private bool IsSearchMode => IsFilterable || ItemsProvider != null;

    /// <summary>
    /// Compares the typed text with the items' texts: what filtering (<see cref="IsFilterable"/>) and typeahead match,
    /// case-insensitively in its culture by default. In a grid, the grid's <see cref="KumikoSource.Comparer"/>.
    /// Setting null restores <see cref="KumikoComparer.Default"/>.
    /// </summary>
    public KumikoComparer Comparer
    {
        get => _comparer;
        set { _comparer = value ?? KumikoComparer.Default; _filteredItems = null; InvalidateVisual(); }
    }

    /// <summary>
    /// The texts the drop-down draws on its own (the search rows) and that a screen reader hears. In a grid, the grid's
    /// <see cref="KumikoSource.Strings"/>. Setting null restores <see cref="KumikoStrings.Default"/>.
    /// </summary>
    public KumikoStrings Strings
    {
        get => _strings;
        set { _strings = value ?? KumikoStrings.Default; InvalidateVisual(); }
    }
    private KumikoStrings _strings = KumikoStrings.Default;

    /// <summary>
    /// Whether typed text that matches no item is the combo box's value: Enter (or a commit by Tab or a click elsewhere)
    /// keeps the text, as <see cref="IValueEditor.Value"/>. Text equal to an item's display text is that item. When
    /// false (the default), Enter with no match keeps the drop-down open and sets <see cref="Validation"/> to
    /// <see cref="ValidationState.Error"/>. In a grid, set from <see cref="KumikoColumn.EditorAllowsFreeText"/>.
    /// </summary>
    public bool AllowsFreeText { get; set; }

    /// <summary>
    /// The box's validation state: <see cref="ValidationState.Error"/> after Enter found no item for the typed text (and
    /// <see cref="AllowsFreeText"/> is false); typing again clears it. An error draws the border in
    /// <see cref="ErrorBorderColor"/>.
    /// </summary>
    public ValidationState Validation
    {
        get => _validation;
        set { if (_validation == value) return; _validation = value; InvalidateVisual(); }
    }
    private ValidationState _validation;

    /// <summary>Border color when <see cref="Validation"/> is <see cref="ValidationState.Error"/>.</summary>
    public KumikoColor ErrorBorderColor { get; set; } = new(220, 50, 50);

    /// <summary>Placeholder when no item is selected.</summary>
    public string? Placeholder { get; set; }

    /// <summary>
    /// Property path on data objects to use for display text.
    /// When set, SetItemsFromSource() extracts display text from this property.
    /// </summary>
    public string? DisplayMemberPath { get; set; }

    /// <summary>
    /// Property path on data objects to use for the value.
    /// When set, SetItemsFromSource() extracts value from this property.
    /// </summary>
    public string? ValueMemberPath { get; set; }

    /// <summary>
    /// Returns the display text of a source item. Takes precedence over <see cref="DisplayMemberPath"/>;
    /// reflection-free.
    /// </summary>
    public Func<object, string?>? DisplaySelector { get; set; }

    /// <summary>
    /// Returns the value of a source item. Takes precedence over <see cref="ValueMemberPath"/>;
    /// reflection-free.
    /// </summary>
    public Func<object, object?>? ValueSelector { get; set; }

    // ── Events ──────────────────────────────────────────────────

    /// <summary>Raised when the selected item changes.</summary>
    public event EventHandler<ComboBoxSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>Raised when the dropdown opens.</summary>
    public event EventHandler? DropdownOpened;

    /// <summary>Raised when the dropdown closes.</summary>
    public event EventHandler? DropdownClosed;

    // ── Items management ────────────────────────────────────────

    /// <summary>Add an item to the dropdown.</summary>
    public void AddItem(string displayText, object? value = null)
    {
        _items.Add(new DrawnComboBoxItem(displayText, value ?? displayText));
        _filteredItems = null;
    }

    /// <summary>Add multiple items.</summary>
    public void AddItems(IEnumerable<string> displayTexts)
    {
        foreach (var text in displayTexts)
            _items.Add(new DrawnComboBoxItem(text, text));
        _filteredItems = null;
    }

    /// <summary>Set items from a collection with display/value paths.</summary>
    public void SetItems(IEnumerable<DrawnComboBoxItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        _filteredItems = null;
        _selectedIndex = -1;
        _retainedSelection = null;
        InvalidateVisual();
    }

    /// <summary>Clear all items.</summary>
    public void ClearItems()
    {
        _items.Clear();
        _filteredItems = null;
        _selectedIndex = -1;
        _retainedSelection = null;
        InvalidateVisual();
    }

    /// <summary>
    /// Populate items from a data source using DisplayMemberPath and ValueMemberPath.
    /// Falls back to ToString() if paths are not set. With <see cref="DropdownColumns"/>, each item's column texts are
    /// read here too, so set the columns first.
    /// </summary>
    public void SetItemsFromSource(System.Collections.IEnumerable source)
    {
        _items.Clear();
        _filteredItems = null;
        _selectedIndex = -1;
        _retainedSelection = null;
        AddItemsFromSource(source);
        InvalidateVisual();
    }

    /// <summary>Append an item for each non-null element of <paramref name="source"/>, read with the paths and selectors.</summary>
    private void AddItemsFromSource(System.Collections.IEnumerable source)
    {
        foreach (var item in source)
        {
            if (item == null) continue;

            string displayText = DisplaySelector != null
                ? DisplaySelector(item) ?? string.Empty
                : DisplayMemberPath != null
                    ? GetPropertyValue(item, DisplayMemberPath)?.ToString() ?? string.Empty
                    : item.ToString() ?? string.Empty;

            object? value = ValueSelector != null
                ? ValueSelector(item)
                : ValueMemberPath != null
                    ? GetPropertyValue(item, ValueMemberPath)
                    : item;

            _items.Add(_dropdownColumns.Count > 0
                ? new DrawnComboBoxItem(displayText, value, ReadColumnTexts(item, displayText))
                : new DrawnComboBoxItem(displayText, value));
        }
    }

    /// <summary>
    /// Select the item whose Value equals the given value, or whose value has the same text (an enum
    /// property shown with a list of names, a number with a list of strings). Nothing is selected when no
    /// item matches.
    /// </summary>
    public void SetSelectedValue(object? value) => SelectedIndex = IndexOfValue(value);

    /// <summary>
    /// Select the item whose value is <paramref name="value"/> (as <see cref="SetSelectedValue(object?)"/> matches it);
    /// when no item has it, keep <paramref name="value"/> selected anyway, shown as <paramref name="displayText"/>, until
    /// the user picks an item. The combo box then has a value (<see cref="IValueEditor.HasValue"/>) that commits
    /// unchanged. The grid opens an auto-complete editor (<see cref="ItemsProvider"/>) this way, since the cell's value
    /// is rarely among the items before the user types.
    /// </summary>
    /// <param name="value">The value to select; null selects nothing.</param>
    /// <param name="displayText">The text shown for <paramref name="value"/> when no item has it.</param>
    public void SetSelectedValue(object? value, string displayText)
    {
        int index = IndexOfValue(value);
        if (index >= 0 || value == null)
        {
            SelectedIndex = index;
            return;
        }

        var old = SelectedItem;
        _selectedIndex = -1;
        _retainedSelection = new DrawnComboBoxItem(displayText ?? string.Empty, value);
        RaiseValueChanged(old?.Value, value);
        InvalidateVisual();
    }

    private int IndexOfValue(object? value)
    {
        for (int i = 0; i < _items.Count; i++)
            if (Equals(_items[i].Value, value)) return i;

        if (value == null) return -1;
        string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Value != null && Convert.ToString(_items[i].Value, CultureInfo.InvariantCulture) == text) return i;
        return -1;
    }

    private static object? GetPropertyValue(object obj, string propertyPath) =>
        Data.KumikoAccessorRegistry.GetPath(obj.GetType(), propertyPath).GetValue(obj);

    /// <summary>
    /// The items the open drop-down lists: all of them, or those matching the filter text when
    /// <see cref="IsFilterable"/>. An <see cref="ItemsProvider"/>'s results are listed as they are: the provider did
    /// the matching.
    /// </summary>
    private List<DrawnComboBoxItem> GetVisibleItems()
    {
        if (!IsFilterable || ItemsProvider != null || string.IsNullOrEmpty(_filterText))
            return _items;

        if (_filteredItems == null)
        {
            _filteredItems = new List<DrawnComboBoxItem>();
            foreach (var item in _items)
            {
                if (!Matches(item, _filterText)) continue;
                _filteredItems.Add(item);
            }
        }

        return _filteredItems;
    }

    /// <summary>Whether <paramref name="item"/>'s display text, or its text in a searchable column, contains <paramref name="text"/>.</summary>
    private bool Matches(DrawnComboBoxItem item, string text)
    {
        if (_comparer.TextContains(item.DisplayText, text)) return true;
        var texts = item.Texts;
        for (int i = 0; i < texts.Length && i < _dropdownColumns.Count; i++)
            if (_dropdownColumns[i].IsSearchable && _comparer.TextContains(texts[i], text))
                return true;
        return false;
    }

    // ── Drawing ─────────────────────────────────────────────────

    /// <inheritdoc />
    public override void OnDraw(IDrawingContext ctx)
    {
        DrawMainBox(ctx);

        if (_isDropdownOpen)
            DrawDropdown(ctx);
    }

    private void DrawMainBox(IDrawingContext ctx)
    {
        var b = Bounds;

        // Background
        ctx.FillRect(b, Paints.Get(color: BackgroundColor));
        var border = Validation == ValidationState.Error ? ErrorBorderColor : IsFocused ? FocusedBorderColor : BorderColor;
        ctx.DrawRect(b, Paints.Get(color: border, strokeWidth: 1));

        // Selected text or placeholder
        float textX = b.X + Padding;
        float textY = b.Y + b.Height / 2;
        float textWidth = b.Width - ArrowWidth - Padding * 2;

        ctx.Save();
        ctx.ClipRect(new KumikoRect(textX, b.Y, textWidth, b.Height));

        // While searching, the box shows the typed text; an auto-complete box that has none yet keeps showing the value
        string displayText = IsSearchMode && _isDropdownOpen && IsFocused && (_filterText.Length > 0 || ItemsProvider == null)
            ? _filterText
            : _freeText is { Length: > 0 } freeText ? freeText
            : SelectedText;

        if (!string.IsNullOrEmpty(displayText))
        {
            ctx.DrawText(displayText, textX, textY, Paints.Get(color: TextColor, font: Font));
        }
        else if (!string.IsNullOrEmpty(Placeholder))
        {
            ctx.DrawText(Placeholder, textX, textY,
                Paints.Get(color: PlaceholderColor, font: Font));
        }

        ctx.Restore();

        // Dropdown arrow
        DrawArrow(ctx, b.X + b.Width - ArrowWidth, b.Y, ArrowWidth, b.Height);
    }

    private void DrawArrow(IDrawingContext ctx, float x, float y, float w, float h)
    {
        var paint = Paints.Get(color: ArrowColor, isAntiAlias: true);
        // A 12 px square centered in the arrow area; the glyph shows whether the dropdown is open
        const float size = 12f;
        IconProvider.DrawIcon(ctx, _isDropdownOpen ? KumikoIcon.DropDownOpen : KumikoIcon.DropDown,
            new KumikoRect(x + (w - size) / 2, y + (h - size) / 2, size, size), paint);
    }

    private void DrawDropdown(IDrawingContext ctx)
    {
        var items = GetVisibleItems();
        string? status = items.Count == 0 ? StatusText : null;
        if (items.Count == 0 && status == null) return;

        var dropRect = GetDropdownBounds();
        var list = ListBounds(dropRect);

        // Shadow
        ctx.FillRect(new KumikoRect(dropRect.X + 2, dropRect.Y + 2, dropRect.Width, dropRect.Height),
            Paints.Get(color: new KumikoColor(0, 0, 0, 30)));

        // Background
        ctx.FillRect(dropRect, Paints.Get(color: DropdownBackgroundColor));
        ctx.DrawRect(dropRect, Paints.Get(color: BorderColor, strokeWidth: 1));

        ctx.Save();
        ctx.ClipRect(dropRect);

        if (_dropdownColumns.Count > 0)
            DrawColumnHeader(ctx, new KumikoRect(dropRect.X, dropRect.Y, dropRect.Width, list.Y - dropRect.Y));

        // Items: the paints are resolved once per draw, not per item
        ctx.Save();
        ctx.ClipRect(list);
        var textPaint = Paints.Get(color: TextColor, font: Font);

        if (status != null)
        {
            ctx.DrawTextInRect(status, new KumikoRect(list.X + Padding, list.Y, Math.Max(0, list.Width - Padding * 2), ItemHeight),
                Paints.Get(color: PlaceholderColor, font: Font), KumikoTextAlignment.Left, KumikoVerticalAlignment.Center, true);
        }
        else
        {
            var highlightPaint = Paints.Get(color: HighlightColor);
            float sharedWidth = _dropdownColumns.Count > 0 ? SharedColumnWidth(list.Width) : 0;
            float y = list.Y - DropdownScrollOffset;
            for (int i = 0; i < items.Count; i++)
            {
                if (y + ItemHeight < list.Y) { y += ItemHeight; continue; }
                if (y > list.Y + list.Height) break;

                // Highlight
                if (i == _highlightedIndex)
                    ctx.FillRect(new KumikoRect(list.X, y, list.Width, ItemHeight), highlightPaint);

                // Item text: one cell per column, or the display text
                if (_dropdownColumns.Count > 0)
                    DrawItemColumns(ctx, items[i], list.X, y, sharedWidth, textPaint);
                else
                    ctx.DrawText(items[i].DisplayText, list.X + Padding, y + ItemHeight / 2, textPaint);

                y += ItemHeight;
            }
        }

        // Scrollbar: a thin thumb on the right edge of a list that scrolls (its hit area is wider)
        if (MaxDropdownScrollOffset > 0)
        {
            var thumb = ScrollbarThumb(list);
            byte alpha = _pressTarget == PressTarget.Scrollbar ? (byte)220 : (byte)150;
            ScrollThumb.Fill(ctx, new KumikoRect(list.Right - 5, thumb.Y, 4, thumb.Height),
                Paints.Get(color: ArrowColor.WithAlpha(alpha)));
        }

        ctx.Restore();
        ctx.Restore();
    }

    /// <summary>The color of the placeholder and of the drop-down's search rows.</summary>
    private static readonly KumikoColor PlaceholderColor = new(160, 160, 160);

    /// <summary>Get the bounding rect of the dropdown area (for popup hit testing).</summary>
    /// <remarks>
    /// The drop-down is as wide as the box, or <see cref="DropdownMinWidth"/> (by default the sum of the
    /// <see cref="DropdownColumns"/>' widths) when that is wider, and no wider than the viewport.
    /// </remarks>
    public KumikoRect GetDropdownBounds()
    {
        return PopupLayout.Place(Bounds, DropdownWidth, DropdownHeight, PopupViewport);
    }

    /// <summary>
    /// The height of the open dropdown: the column header and its items (or its search row), up to
    /// <see cref="MaxDropdownHeight"/>, and no more than the room the viewport
    /// (<see cref="DrawnComponent.PopupViewport"/>) leaves above or below the combo box.
    /// </summary>
    private float DropdownHeight
    {
        get
        {
            int rows = GetVisibleItems().Count;
            if (rows == 0 && StatusText != null) rows = 1;
            if (rows == 0) return 0;
            return Math.Min(Math.Min(HeaderRowHeight + rows * ItemHeight, MaxDropdownHeight),
                PopupLayout.RoomFor(Bounds, PopupViewport));
        }
    }

    /// <summary>The height of the drop-down's column header row: an item's height with <see cref="DropdownColumns"/>, else none.</summary>
    private float HeaderRowHeight => _dropdownColumns.Count > 0 ? ItemHeight : 0;

    /// <summary>The part of the drop-down that lists the items: below its column header.</summary>
    private KumikoRect ListBounds(KumikoRect dropBounds)
    {
        float header = Math.Min(HeaderRowHeight, dropBounds.Height);
        return new KumikoRect(dropBounds.X, dropBounds.Y + header, dropBounds.Width, dropBounds.Height - header);
    }

    /// <summary>The height of the list part of the open drop-down.</summary>
    private float ListHeight => Math.Max(0, DropdownHeight - HeaderRowHeight);

    /// <summary>
    /// Override HitTest to include the dropdown area when the dropdown is open.
    /// Without this, clicks on the dropdown items fall through to grid-level handling.
    /// </summary>
    public override bool HitTest(float x, float y)
    {
        if (base.HitTest(x, y)) return true;
        if (_isDropdownOpen)
            return GetDropdownBounds().Contains(x, y);
        return false;
    }

    // ── Input ───────────────────────────────────────────────────

    /// <inheritdoc />
    /// <remarks>
    /// A press on an item is picked on release (when the pointer has not dragged); a press on the list
    /// that drags scrolls it; a press on the scrollbar (the right edge of a list that scrolls) drags the
    /// thumb, or jumps to the press.
    /// </remarks>
    public override bool OnPointerDown(KumikoPointerEventArgs e)
    {
        if (!IsEnabled) return false;

        _pressedItemIndex = -1;
        _pressTarget = PressTarget.None;
        _isPanning = false;

        if (_isDropdownOpen)
        {
            var dropBounds = GetDropdownBounds();
            if (dropBounds.Contains(e.X, e.Y))
            {
                var list = ListBounds(dropBounds);
                _pressY = _lastPanY = e.Y;

                // The column header row is not an item: a press on it does nothing
                if (e.Y < list.Y) return true;

                if (MaxDropdownScrollOffset > 0 && e.X >= list.Right - ScrollbarHitWidth)
                {
                    _pressTarget = PressTarget.Scrollbar;
                    var thumb = ScrollbarThumb(list);
                    if (e.Y < thumb.Y || e.Y > thumb.Bottom)
                        ScrollThumbTo(list, e.Y - thumb.Height / 2); // jump: center the thumb on the press
                    _scrollbarGrab = e.Y - ScrollbarThumb(list).Y;
                    InvalidateVisual();
                    return true;
                }

                // Record which item was pressed – selection happens on release
                _pressTarget = PressTarget.List;
                int itemIndex = ItemIndexAt(list, e.Y);
                if (itemIndex >= 0)
                {
                    _pressedItemIndex = itemIndex;
                    _highlightedIndex = itemIndex;
                    InvalidateVisual();
                }
                return true;
            }
            else
            {
                CloseDropdown();
                return true;
            }
        }
        else
        {
            OpenDropdown();
            return true;
        }
    }

    /// <inheritdoc />
    public override bool OnPointerUp(KumikoPointerEventArgs e)
    {
        var pressed = _pressTarget;
        bool wasPanning = _isPanning;
        _pressTarget = PressTarget.None;
        _isPanning = false;

        if (_isDropdownOpen && pressed == PressTarget.List && !wasPanning && _pressedItemIndex >= 0)
        {
            var dropBounds = GetDropdownBounds();
            // Confirm selection only if pointer is still over the same item
            if (dropBounds.Contains(e.X, e.Y) && ItemIndexAt(ListBounds(dropBounds), e.Y) == _pressedItemIndex)
            {
                SelectItemFromFiltered(_pressedItemIndex);
                _pressedItemIndex = -1;
                CloseDropdown();
                RaiseEditCompleted();
                return true;
            }
        }

        _pressedItemIndex = -1;
        if (pressed == PressTarget.Scrollbar) InvalidateVisual();
        // Always consume pointer-up when the combobox editor is active.
        // Without this, the grid's HandlePointerUp falls through to
        // "click outside editor → commit" logic, immediately ending
        // the edit session before the user can interact with the dropdown.
        return true;
    }

    /// <inheritdoc />
    /// <remarks>
    /// With a press on the list, a move past a small threshold turns the press into a drag that scrolls
    /// the list (and picks nothing on release); with a press on the scrollbar, it drags the thumb.
    /// Otherwise it highlights the item under the pointer.
    /// </remarks>
    public override bool OnPointerMove(KumikoPointerEventArgs e)
    {
        if (!_isDropdownOpen) return false;

        var dropBounds = GetDropdownBounds();
        var list = ListBounds(dropBounds);
        switch (_pressTarget)
        {
            case PressTarget.Scrollbar:
                ScrollThumbTo(list, e.Y - _scrollbarGrab);
                return true;

            case PressTarget.List:
                if (!_isPanning && Math.Abs(e.Y - _pressY) > DragThreshold)
                {
                    _isPanning = true;
                    _pressedItemIndex = -1; // a drag scrolls; it never picks
                    _lastPanY = PanStart.Origin(_pressY, e.Y, DragThreshold);
                }
                if (_isPanning)
                {
                    ScrollDropdownTo(DropdownScrollOffset + (_lastPanY - e.Y));
                    _lastPanY = e.Y;
                    return true;
                }
                break;
        }

        if (dropBounds.Contains(e.X, e.Y))
        {
            int index = ItemIndexAt(list, e.Y);
            if (index >= 0 && index != _highlightedIndex)
            {
                _highlightedIndex = index;
                InvalidateVisual();
            }
            return true;
        }
        return _pressTarget != PressTarget.None;
    }

    /// <summary>The mouse wheel scrolls the open dropdown list.</summary>
    public override bool OnScroll(KumikoPointerEventArgs e)
    {
        if (!_isDropdownOpen || !GetDropdownBounds().Contains(e.X, e.Y)) return false;

        ScrollDropdownTo(DropdownScrollOffset - e.GetScrollPixelsY(ItemHeight * WheelItemsPerNotch));
        return true;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>Down, Up (and PageDown, PageUp, Home, End in the open dropdown) move the highlight, and the
    /// selection with it; Down, Up and Space open a closed dropdown. The column header row of a multi-column
    /// drop-down is never highlighted.</para>
    /// <para>Enter picks the highlighted item, closes the dropdown and completes the edit
    /// (<see cref="DrawnComponent.EditCompleted"/>); with the dropdown closed or nothing highlighted it is
    /// not handled. With typed text and no item to pick, Enter keeps the typed text and completes the edit when
    /// <see cref="AllowsFreeText"/>; otherwise it keeps the dropdown open and sets <see cref="Validation"/> to
    /// <see cref="ValidationState.Error"/> (and while an <see cref="ItemsProvider"/> search is still running it
    /// waits for it). Escape closes the open dropdown, restoring the selection it opened with; with the
    /// dropdown closed it is not handled.</para>
    /// <para>A typed character narrows the list when <see cref="IsFilterable"/>, or starts an
    /// <see cref="ItemsProvider"/> search; otherwise it jumps to the next item whose text starts with it
    /// (typeahead), and is not handled when no item does.</para>
    /// </remarks>
    public override bool OnKeyDown(KumikoKeyEventArgs e)
    {
        switch (e.Key)
        {
            case KumikoKey.Down:
                if (!_isDropdownOpen) { OpenDropdown(); return true; }
                MoveHighlight(1);
                return true;

            case KumikoKey.Up:
                if (!_isDropdownOpen) { OpenDropdown(); return true; }
                MoveHighlight(-1);
                return true;

            case KumikoKey.PageDown when _isDropdownOpen:
                MoveHighlight(Math.Max(1, VisibleItemSlots - 1));
                return true;

            case KumikoKey.PageUp when _isDropdownOpen:
                MoveHighlight(-Math.Max(1, VisibleItemSlots - 1));
                return true;

            case KumikoKey.Home when _isDropdownOpen:
                MoveHighlightTo(0);
                return true;

            case KumikoKey.End when _isDropdownOpen:
                MoveHighlightTo(GetVisibleItems().Count - 1);
                return true;

            case KumikoKey.Enter:
                if (!_isDropdownOpen) return false;
                if (_highlightedIndex < 0 || _highlightedIndex >= GetVisibleItems().Count)
                    return EnterWithoutItem();
                SelectItemFromFiltered(_highlightedIndex);
                CloseDropdown();
                RaiseEditCompleted();
                return true;

            case KumikoKey.Escape:
                if (!_isDropdownOpen) return false;
                RestoreSelectionAtOpen();
                CloseDropdown();
                return true;

            case KumikoKey.Space:
                return OnSpace();

            case KumikoKey.Backspace:
                if (!IsSearchMode || _filterText.Length == 0) return false;
                _filterText = _filterText[..^1];
                ApplyFilterChange();
                return true;
        }

        if (e.HasCommand || e.HasAlt || e.EnteredText is not { } text || char.IsControl(text[0]))
            return false;

        if (IsSearchMode)
        {
            if (!_isDropdownOpen) OpenDropdown();
            _filterText += text;
            ApplyFilterChange();
            return true;
        }

        // A space typed as text (hosts that capture the keyboard through a text box) is Space
        if (text == " ")
            return OnSpace();

        return TypeAhead(text);
    }

    /// <summary>
    /// Enter in the open drop-down with no item highlighted: the typed text is the value (free text), or, with typed
    /// text and nothing to pick, an error that keeps the drop-down open. Without typed text it is not handled.
    /// </summary>
    private bool EnterWithoutItem()
    {
        if (!IsSearchMode || _filterText.Length == 0) return false;

        // The search has not answered yet: wait for it
        if (IsSearching) return true;

        if (AllowsFreeText)
        {
            CloseDropdown();
            RaiseEditCompleted();
            return true;
        }

        Validation = ValidationState.Error;
        return true;
    }

    /// <summary>Space opens a closed dropdown; in an open searchable one it is part of the search text.</summary>
    private bool OnSpace()
    {
        if (!_isDropdownOpen) { OpenDropdown(); return true; }
        if (!IsSearchMode) return false;
        _filterText += " ";
        ApplyFilterChange();
        return true;
    }

    private void ApplyFilterChange()
    {
        _filteredItems = null;
        Validation = ValidationState.None;
        if (AllowsFreeText) SetFreeText(_filterText);

        if (ItemsProvider != null)
            ScheduleSearch();

        _highlightedIndex = GetVisibleItems().Count > 0 ? 0 : -1;
        DropdownScrollOffset = 0;
        InvalidateVisual();
    }

    /// <summary>
    /// Free-text mode: the typed text becomes the pending value (a change by the user, so the edit is dirty), until the
    /// user picks an item.
    /// </summary>
    private void SetFreeText(string? text)
    {
        if (text?.Length == 0) text = null;
        if (_freeText == text) return;
        var old = _freeText ?? SelectedValue;
        _freeText = text;
        RaiseValueChanged(old, (object?)text ?? SelectedValue);
    }

    /// <summary>
    /// Jump to the next item (after the highlighted one, wrapping) whose text starts with
    /// <paramref name="prefix"/>: typing the same letter again cycles through the items that start with it.
    /// </summary>
    private bool TypeAhead(string prefix)
    {
        var items = GetVisibleItems();
        int count = items.Count;
        if (count == 0) return false;

        int start = _isDropdownOpen ? _highlightedIndex : FilteredIndexOf(_selectedIndex);
        if (start < -1 || start >= count) start = -1;
        for (int step = 1; step <= count; step++)
        {
            int i = (start + step) % count;
            if (_comparer.TextStartsWith(items[i].DisplayText, prefix))
            {
                MoveHighlightTo(i);
                return true;
            }
        }
        return false;
    }

    private int FilteredIndexOf(int realIndex)
    {
        if (realIndex < 0 || realIndex >= _items.Count) return -1;
        return GetVisibleItems().IndexOf(_items[realIndex]);
    }

    /// <summary>The number of whole items the open dropdown shows at once.</summary>
    private int VisibleItemSlots =>
        ItemHeight > 0 ? Math.Max(1, (int)(ListHeight / ItemHeight)) : 1;

    private void MoveHighlight(int delta)
    {
        var items = GetVisibleItems();
        if (items.Count == 0) return;

        MoveHighlightTo(Math.Clamp(_highlightedIndex + delta, 0, items.Count - 1));
    }

    /// <summary>
    /// Highlight the item at <paramref name="filteredIndex"/> of the visible list and select it: the item
    /// the keyboard highlights is the combo box's value, so any commit (Enter, Tab, a click elsewhere)
    /// writes it. A screen reader hears the item (its column texts, with their headers).
    /// </summary>
    private void MoveHighlightTo(int filteredIndex)
    {
        var items = GetVisibleItems();
        if (items.Count == 0) return;

        _highlightedIndex = Math.Clamp(filteredIndex, 0, items.Count - 1);
        SelectItemFromFiltered(_highlightedIndex);
        EnsureHighlightVisible();
        InvalidateVisual();
        Announce(AccessibleText(items[_highlightedIndex]));
    }

    private void EnsureHighlightVisible()
    {
        if (_highlightedIndex < 0) return;
        float itemTop = _highlightedIndex * ItemHeight;
        float listHeight = ListHeight;

        if (itemTop < DropdownScrollOffset)
            DropdownScrollOffset = itemTop;
        else if (itemTop + ItemHeight > DropdownScrollOffset + listHeight)
            DropdownScrollOffset = itemTop + ItemHeight - listHeight;
    }

    // ── Dropdown scrolling ──────────────────────────────────────

    /// <summary>How far the dropdown list scrolls: its content height past the list's height.</summary>
    private float MaxDropdownScrollOffset
    {
        get
        {
            float content = GetVisibleItems().Count * ItemHeight;
            return Math.Max(0, content - Math.Min(content, ListHeight));
        }
    }

    private void ScrollDropdownTo(float offset)
    {
        float clamped = Math.Clamp(offset, 0, MaxDropdownScrollOffset);
        if (Math.Abs(clamped - DropdownScrollOffset) < 0.01f) return;
        DropdownScrollOffset = clamped;
        InvalidateVisual();
    }

    /// <summary>The scrollbar thumb's hit area: the right edge of the list, sized to the visible fraction.</summary>
    private KumikoRect ScrollbarThumb(KumikoRect list)
    {
        float content = GetVisibleItems().Count * ItemHeight;
        float thumbHeight = ScrollThumb.Length(list.Height, list.Height, content, MinThumbHeight);
        float thumbY = ScrollThumb.Start(list.Y, list.Height, thumbHeight, DropdownScrollOffset,
            MaxDropdownScrollOffset);
        return new KumikoRect(list.Right - ScrollbarHitWidth, thumbY, ScrollbarHitWidth, thumbHeight);
    }

    private void ScrollThumbTo(KumikoRect list, float thumbTop)
    {
        float offset = ScrollThumb.OffsetAt(thumbTop, list.Y, list.Height, ScrollbarThumb(list).Height,
            MaxDropdownScrollOffset);
        if (float.IsNaN(offset)) return;
        ScrollDropdownTo(offset);
    }

    /// <summary>The index in the visible list of the item at viewport y <paramref name="y"/>, or -1.</summary>
    private int ItemIndexAt(KumikoRect list, float y)
    {
        if (ItemHeight <= 0) return -1;
        float offset = y - list.Y + DropdownScrollOffset;
        if (offset < 0) return -1;
        int index = (int)(offset / ItemHeight);
        return index < GetVisibleItems().Count ? index : -1;
    }

    /// <summary>Select the item at <paramref name="filteredIndex"/> of the visible list: the user's pick, which ends free text.</summary>
    private void SelectItemFromFiltered(int filteredIndex)
    {
        var items = GetVisibleItems();
        if (filteredIndex < 0 || filteredIndex >= items.Count) return;

        SelectItem(items[filteredIndex]);
        if (_freeText != null)
        {
            var text = _freeText;
            _freeText = null;
            RaiseValueChanged(text, SelectedValue);
        }
    }

    /// <summary>
    /// Select the item at <paramref name="realIndex"/> of <see cref="Items"/> (-1 for none), raising
    /// <see cref="SelectionChanged"/> and <see cref="DrawnComponent.ValueChanged"/> when it changes.
    /// </summary>
    private void SelectIndex(int realIndex)
    {
        if (realIndex < -1 || realIndex >= _items.Count) return;
        SelectItem(realIndex >= 0 ? _items[realIndex] : null);
    }

    /// <summary>
    /// Select <paramref name="item"/> (null for none), which may be one that is not in <see cref="Items"/>, raising
    /// <see cref="SelectionChanged"/> and <see cref="DrawnComponent.ValueChanged"/> when it changes.
    /// </summary>
    private void SelectItem(DrawnComboBoxItem? item)
    {
        int index = item == null ? -1 : _items.IndexOf(item);
        if (index < 0 && item != null && IndexOfValue(item.Value) is var byValue and >= 0)
        {
            // An item kept outside the list (the value the drop-down opened with) that the list now has
            index = byValue;
            item = _items[index];
        }

        var oldItem = SelectedItem;
        if (ReferenceEquals(oldItem, item)) return;

        _selectedIndex = index;
        _retainedSelection = index < 0 ? item : null;
        SelectionChanged?.Invoke(this, new ComboBoxSelectionChangedEventArgs(oldItem, item));
        RaiseValueChanged(oldItem?.Value, item?.Value);
        InvalidateVisual();
    }

    /// <summary>Escape: the selection and the free text the drop-down opened with.</summary>
    private void RestoreSelectionAtOpen()
    {
        SelectItem(_selectionAtOpen);
        SetFreeText(_freeTextAtOpen);
        Validation = ValidationState.None;
    }

    /// <summary>
    /// Open the dropdown: clear the filter, highlight the selected item and scroll it into view. Escape
    /// restores the selection the dropdown opened with. With an <see cref="ItemsProvider"/> and a
    /// <see cref="MinimumSearchLength"/> of zero, it also searches for the empty text.
    /// </summary>
    public void OpenDropdown()
    {
        _isDropdownOpen = true;
        _highlightedIndex = _selectedIndex;
        _selectionAtOpen = SelectedItem;
        _freeTextAtOpen = _freeText;
        _filterText = string.Empty;
        _filteredItems = null;
        _pressTarget = PressTarget.None;
        _isPanning = false;
        DropdownScrollOffset = 0;
        EnsureHighlightVisible();
        if (ItemsProvider != null && MinimumSearchLength <= 0)
            ScheduleSearch();
        DropdownOpened?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>
    /// Close the dropdown and clear any active filter text. A pending <see cref="ItemsProvider"/> search is
    /// canceled, and its results are dropped.
    /// </summary>
    public void CloseDropdown()
    {
        _isDropdownOpen = false;
        _filterText = string.Empty;
        _filteredItems = null;
        CancelSearch();
        DropdownClosed?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Closes the dropdown when the combo box loses focus.</summary>
    protected override void OnLostFocus()
    {
        CloseDropdown();
        base.OnLostFocus();
    }

    // ── IValueEditor ────────────────────────────────────────────

    /// <summary>
    /// The value to commit: the typed text in free-text mode (<see cref="AllowsFreeText"/>) when the user typed since the
    /// last pick, unless it is an item's display text (then that item's value); otherwise the selected value.
    /// </summary>
    object? IValueEditor.Value => FreeTextValue(out var value) ? value : SelectedValue;

    bool IValueEditor.HasValue => SelectedItem != null || FreeTextValue(out _);

    bool IValueEditor.IsDirty => HasChangedSinceTracking;

    /// <summary>
    /// In free-text mode with typed text: the value it commits, which is the value of the item whose display text it is,
    /// or else the text itself.
    /// </summary>
    private bool FreeTextValue(out object? value)
    {
        value = null;
        if (!AllowsFreeText || _freeText is not { Length: > 0 } text) return false;

        foreach (var item in _items)
        {
            if (_comparer.TextEquals(item.DisplayText, text))
            {
                value = item.Value;
                return true;
            }
        }
        value = text;
        return true;
    }
}
