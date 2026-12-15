using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// Custom-drawn Excel-style filter popup:
/// - sort ascending/descending;
/// - for a column with condition filters, a Values | Conditions switch (<see cref="Mode"/>);
/// - when the column defines <see cref="KumikoColumn.PredefinedFilters"/>, a check row for each above the page (#409);
/// - on Values: a search box (a <see cref="DrawnTextBox"/>) that narrows the value list, Select All / Deselect All
///   for the values shown, and a virtualized, scrollable checkbox list of the column's distinct values;
/// - on Conditions: two conditions, each an operator drop-down and a value editor for the column type (a text box,
///   a number parsed in the source's culture, or a date picker), joined by And or Or;
/// - OK / Cancel / Clear.
/// </summary>
/// <remarks>
/// The list scrolls by dragging (a press toggles its item only when released without moving past a small
/// threshold), by the mouse wheel, by dragging or clicking the scrollbar, and by the keyboard: Up/Down and
/// PageUp/PageDown move through the values, Space toggles the current one, Enter applies, Escape cancels.
/// Only the visible rows are drawn, and the search is applied once per frame however fast the user types.
/// Tab and Shift+Tab move between the mode switch, the search box or the operators and values, and the buttons;
/// Escape closes an open operator drop-down or calendar before the popup.
/// </remarks>
public sealed partial class DrawnFilterPopup : DrawnComponent
{
    private readonly KumikoColumn _column;
    private readonly KumikoSource _dataSource;
    private readonly DrawnTextBox _search;
    private List<FilterItem> _allItems = new();
    private List<int> _visible = new(); // indices into _allItems that match the search
    private string _appliedSearch = string.Empty;
    private bool _searchDirty;

    private float _scrollOffset;
    private int _hoveredItemIndex = -1;
    private int _focusIndex = -1; // the item the keyboard is on (index into _visible), -1: the search box

    // The press in progress
    private Target _pressTarget;
    private float _pressY;
    private float _lastPanY;
    private int _pressItem = -1;
    private bool _isPanning;
    private float _scrollbarGrab;

    // Layout constants
    private float _textScale = 1f; // of the grid's style (#367)
    private float SearchBoxHeight => 30f * _textScale;
    private float ButtonRowHeight => 32f * _textScale;
    private float SortRowHeight => 28f * _textScale;
    private float CheckboxItemHeight => 24f * _textScale;
    private float CheckboxSize => 14f * _textScale;
    private const float MaxListHeight = 250f;
    private const float PopupPadding = 6f;
    private const float SeparatorMargin = 4f;
    private const float ScrollbarHitWidth = 12f;
    private const float MinThumbHeight = 20f;
    private const float DragThreshold = 6f;
    private const int WheelRowsPerNotch = 3;

    private enum Target
    {
        None, FirstSortRow, SecondSortRow, Search, SelectAll, DeselectAll, List, Scrollbar, Ok, Cancel, Clear,
        ValuesTab, ConditionsTab, Operator1, Value1, And, Or, Operator2, Value2, Child, Quick,
    }

    private readonly record struct PopupLayout(
        KumikoRect Popup, KumikoRect FirstSortRow, KumikoRect SecondSortRow, KumikoRect Search,
        KumikoRect SelectAll, KumikoRect DeselectAll, KumikoRect List, KumikoRect Ok, KumikoRect Cancel, KumikoRect Clear,
        float TopSeparatorY, float BottomSeparatorY,
        KumikoRect ValuesTab, KumikoRect ConditionsTab, ConditionsLayout Conditions, KumikoRect Quick);

    // Styling
    /// <summary>Font used for item labels and button text.</summary>
    public KumikoFont Font { get; set; } = new("Default", 12);
    /// <summary>Smaller font used for secondary labels and helper text.</summary>
    public KumikoFont SmallFont { get; set; } = new("Default", 11);
    /// <summary>Primary text color for items and labels.</summary>
    public KumikoColor TextColor { get; set; } = new(30, 30, 30);
    /// <summary>Background fill color of the popup.</summary>
    public KumikoColor BackgroundColor { get; set; } = KumikoColor.White;
    /// <summary>Border color of the popup.</summary>
    public KumikoColor BorderColor { get; set; } = new(180, 180, 180);
    /// <summary>Background color shown when an item is hovered.</summary>
    public KumikoColor HoverColor { get; set; } = new(0, 120, 215, 30);
    /// <summary>Accent color used for links, active controls, and highlights.</summary>
    public KumikoColor AccentColor { get; set; } = new(0, 120, 215);
    /// <summary>Background color of action buttons (OK).</summary>
    public KumikoColor ButtonColor { get; set; } = new(0, 120, 215);
    /// <summary>Text color used on action buttons.</summary>
    public KumikoColor ButtonTextColor { get; set; } = KumikoColor.White;
    /// <summary>Border color of the search text box when not focused.</summary>
    public KumikoColor SearchBorderColor { get; set; } = new(200, 200, 200);
    /// <summary>Border color of the search text box when focused.</summary>
    public KumikoColor SearchFocusBorderColor { get; set; } = new(0, 120, 215);
    /// <summary>Color of placeholder text in the search box.</summary>
    public KumikoColor PlaceholderColor { get; set; } = new(160, 160, 160);
    /// <summary>Color of horizontal separator lines between sections.</summary>
    public KumikoColor SeparatorColor { get; set; } = new(220, 220, 220);
    /// <summary>Color of the checkmark drawn inside checked checkboxes.</summary>
    public KumikoColor CheckmarkColor { get; set; } = new(0, 120, 215);
    /// <summary>Color of the text cursor in the search box.</summary>
    public KumikoColor CursorColor { get; set; } = new(0, 0, 0);
    /// <summary>Background of the search box (the popup background under a theme).</summary>
    public KumikoColor SearchBackgroundColor { get; set; } = KumikoColor.White;
    /// <summary>Outline of the item the keyboard is on (Up/Down).</summary>
    public KumikoColor KeyboardFocusColor { get; set; } = new(0, 120, 215);

    // Events
    /// <summary>Raised when the user confirms the filter selection (OK button).</summary>
    public event EventHandler? FilterApplied;
    /// <summary>Raised when the user clears all filter criteria.</summary>
    public event EventHandler? FilterCleared;
    /// <summary>Raised when the user cancels the filter popup without applying.</summary>
    public event EventHandler? FilterCancelled;
    /// <summary>Raised when the user requests a sort direction from the popup.</summary>
    public event EventHandler<KumikoSortDirection>? SortRequested;

    /// <summary>Raised when the search box is tapped and needs platform keyboard focus.</summary>
    public event EventHandler? KeyboardFocusRequested;

    /// <summary>Initializes a new <see cref="DrawnFilterPopup"/> for the specified column and data source.</summary>
    /// <param name="column">The column whose values will populate the filter list.</param>
    /// <param name="dataSource">The data source used to extract unique column values.</param>
    public DrawnFilterPopup(KumikoColumn column, KumikoSource dataSource)
    {
        _column = column;
        _dataSource = dataSource;
        _kind = FilterConditionTypes.KindOf(column);
        _quick = LoadQuickItems(column);
        _search = new DrawnTextBox
        {
            Font = SmallFont,
            Padding = 6f,
            InitialSelectionMode = Editing.EditTextSelectionMode.CursorAtEnd,
        };
        _search.ValueChanged += (_, _) => { _searchDirty = true; InvalidateVisual(); };
        _search.RedrawRequested += (_, _) => InvalidateVisual();
        LoadUniqueValues();
        InitConditions();
        Bounds = new KumikoRect(0, 0, PopupWidth, ComputePopupHeight());
    }

    /// <summary>Raised when the search box copies or cuts text (Ctrl/Cmd+C, Ctrl/Cmd+X): the host takes the text.</summary>
    public event EventHandler<ClipboardTextEventArgs>? SearchCopyRequested
    {
        add => _search.CopyRequested += value;
        remove => _search.CopyRequested -= value;
    }

    /// <summary>Raised when the search box pastes (Ctrl/Cmd+V): the host supplies the text.</summary>
    public event EventHandler<ClipboardRequestEventArgs>? SearchPasteRequested
    {
        add => _search.PasteRequested += value;
        remove => _search.PasteRequested -= value;
    }

    /// <summary>Pastes <paramref name="text"/> into the search box (see <see cref="ClipboardRequestEventArgs.IsPending"/>).</summary>
    /// <param name="text">The text to paste.</param>
    public void PasteSearchText(string? text) => _search.PasteText(text);

    /// <summary>The search box's text-input surface, for a host's native text-input adapter.</summary>
    public ITextInputSession SearchTextInput => _search;

    /// <summary>The search text.</summary>
    public string SearchText
    {
        get => _search.Text;
        set => _search.Text = value;
    }

    /// <summary>The number of distinct values in the column.</summary>
    public int ValueCount => _allItems.Count;

    /// <summary>The values that match the search, in list order.</summary>
    public IReadOnlyList<string> VisibleValues
    {
        get
        {
            EnsureSearchApplied();
            return _visible.Select(i => _allItems[i].Value).ToList();
        }
    }

    /// <summary>The texts the list shows for the values that match the search, in list order (what a screen reader reads).</summary>
    public IReadOnlyList<string> VisibleDisplayTexts
    {
        get
        {
            EnsureSearchApplied();
            return _visible.Select(i => _allItems[i].DisplayText).ToList();
        }
    }

    /// <summary>The checked values (whether or not they match the search).</summary>
    public IReadOnlyList<string> CheckedValues => _allItems.Where(i => i.IsChecked).Select(i => i.Value).ToList();

    /// <summary>
    /// The state of the Select All box: checked when every value that matches the search is checked, unchecked when
    /// none is, indeterminate when only some are.
    /// </summary>
    internal DrawnCheckState SelectAllState
    {
        get
        {
            EnsureSearchApplied();
            int checkedCount = 0;
            foreach (int i in _visible)
                if (_allItems[i].IsChecked) checkedCount++;
            if (checkedCount == 0) return _visible.Count == 0 ? DrawnCheckState.Checked : DrawnCheckState.Unchecked;
            return checkedCount == _visible.Count ? DrawnCheckState.Checked : DrawnCheckState.Indeterminate;
        }
    }

    /// <summary>The vertical scroll offset of the value list, in pixels.</summary>
    public float ListScrollOffset => _scrollOffset;

    /// <summary>
    /// Applies theme colors from a <see cref="KumikoStyle"/> so the popup
    /// visually matches the current grid theme.
    /// </summary>
    public void ApplyTheme(KumikoStyle style)
    {
        IconProvider = style.IconProvider;
        ApplyTextScale(Math.Min(style.TextScale, MaxTextScale));
        // Derive popup colors from the grid theme
        BackgroundColor = style.BackgroundColor;
        TextColor = style.CellTextColor;
        AccentColor = style.AccentColor;
        ButtonColor = style.AccentColor;
        CheckmarkColor = style.AccentColor;
        CursorColor = style.CellTextColor;
        BorderColor = style.HeaderBorderColor;
        SearchFocusBorderColor = style.AccentColor;
        SearchBackgroundColor = style.BackgroundColor;
        KeyboardFocusColor = style.AccentColor;

        // Derive secondary colors from primary theme colors
        var bg = style.BackgroundColor;
        var txt = style.CellTextColor;

        // Hover: accent with low alpha
        HoverColor = new KumikoColor(style.AccentColor.R, style.AccentColor.G, style.AccentColor.B, 30);

        // Search border: between grid line and border
        SearchBorderColor = style.GridLineColor;

        // Separator: use grid line color
        SeparatorColor = style.GridLineColor;

        // Placeholder: midpoint between text and background
        PlaceholderColor = new KumikoColor(
            (byte)((txt.R + bg.R) / 2),
            (byte)((txt.G + bg.G) / 2),
            (byte)((txt.B + bg.B) / 2));

        // Button text: contrast against accent
        double accentLum = (0.299 * style.AccentColor.R + 0.587 * style.AccentColor.G + 0.114 * style.AccentColor.B) / 255.0;
        ButtonTextColor = accentLum > 0.5 ? new KumikoColor(0, 0, 0) : new KumikoColor(255, 255, 255);

        _search.SelectionHighlightColor = style.AccentColor.WithAlpha(80);
        ApplyThemeToConditions(style);
    }

    // ── Data ─────────────────────────────────────────────────────

    private void LoadUniqueValues()
    {
        // The distinct values, as the app's FilterValuesLoading handler left them (#353)
        ShowValues(LoadValues()); // DrawnFilterPopup.Remote.cs
        _valuesShown = true;
    }

    private void ShowValues(IReadOnlyList<KumikoFilterValue> values)
    {
        // Determine which values are currently selected
        var currentFilter = _column.ActiveFilter;
        // Under the source's text rules, like the filter itself: "oslo" checks "Oslo" when case is ignored.
        HashSet<string>? selectedValues = currentFilter?.SelectedValues is { } selected
            ? new HashSet<string>(selected, _dataSource.Comparer.TextComparer)
            : null;

        _allItems = new List<FilterItem>(values.Count);
        foreach (var v in values)
        {
            _allItems.Add(new FilterItem
            {
                DisplayText = string.IsNullOrEmpty(v.DisplayText) ? _dataSource.Strings.FilterBlanks : v.DisplayText,
                Value = v.Value,
                IsChecked = selectedValues == null || selectedValues.Contains(v.Value)
            });
        }

        _visible = Enumerable.Range(0, _allItems.Count).ToList();
        _appliedSearch = string.Empty;
        _searchDirty = false;
    }

    /// <summary>
    /// Apply the search text if it changed since the last time: once per frame (or per input that needs
    /// the list), however many keystrokes arrived. Text that extends the previous search narrows the
    /// current matches instead of scanning every value again.
    /// </summary>
    private void EnsureSearchApplied()
    {
        if (!_searchDirty) return;
        _searchDirty = false;

        string text = _search.Text;
        if (text == _appliedSearch) return;

        ApplySearch(text);
    }

    // Separate from EnsureSearchApplied: a lambda's closure is allocated when the method that captures into it is
    // entered, so a lambda there would allocate on every frame, not only when the search text changes.
    private void ApplySearch(string text)
    {
        var comparer = _dataSource.Comparer;
        IEnumerable<int> candidates = _appliedSearch.Length > 0 && comparer.TextStartsWith(text, _appliedSearch)
            ? _visible
            : Enumerable.Range(0, _allItems.Count);

        _visible = text.Length == 0
            ? Enumerable.Range(0, _allItems.Count).ToList()
            : candidates.Where(i => comparer.TextContains(_allItems[i].DisplayText, text)).ToList();
        _appliedSearch = text;
        _scrollOffset = 0;
        _focusIndex = -1;
        _hoveredItemIndex = -1;
        Resize();
    }

    /// <summary>The largest text scale the popup takes, so it still fits the grid; set before <see cref="ApplyTheme"/>.</summary>
    internal float MaxTextScale { get; set; } = float.PositiveInfinity;

    /// <summary>Sizes the popup and its two fonts for the grid's text scale.</summary>
    private void ApplyTextScale(float scale)
    {
        if (scale == _textScale) return;
        float change = scale / _textScale;
        _textScale = scale;
        Font = Font with { Size = Font.Size * change };
        SmallFont = SmallFont with { Size = SmallFont.Size * change };
        Resize();
    }

    private float ContentHeight => _visible.Count * CheckboxItemHeight;

    private float ListViewHeight => Math.Min(ContentHeight, MaxListHeight);

    private float MaxScrollOffset => Math.Max(0, ContentHeight - ListViewHeight);

    private float ComputePopupHeight()
    {
        float h = PopupPadding;
        h += SortSectionHeight;           // Sort A-Z / Z-A row
        h += SeparatorMargin * 2 + 1;     // Separator
        if (HasConditionPage)
            h += ModeSwitchHeight + SeparatorMargin; // Values | Conditions
        h += QuickSectionHeight;          // Predefined filters (#409)
        if (_mode == KumikoFilterPopupMode.Values)
        {
            h += SearchBoxHeight;         // Search box
            h += SeparatorMargin;
            h += SelectSectionHeight;     // Select All / Deselect All
            h += ListViewHeight;          // Checkbox list
            h += ValuesNoteHeight;        // "Showing values on this page" (#345)
        }
        else
        {
            h += ConditionsBodyHeight;    // Two conditions joined by And/Or
        }
        h += SeparatorMargin * 2 + 1;     // Separator
        h += ButtonRowHeight;             // OK / Cancel / Clear row
        h += PopupPadding;
        return h;
    }

    private PopupLayout Layout()
    {
        float x = Bounds.X + PopupPadding;
        float y = Bounds.Y + PopupPadding;
        float width = PopupWidth - PopupPadding * 2;
        float half = width / 2;

        var (sortAsc, sortDesc) = Pair(x, y, width, SortRowHeight, StacksSortRows);
        y += SortSectionHeight + SeparatorMargin;
        float topSeparator = y;
        y += 1 + SeparatorMargin;

        KumikoRect valuesTab = default, conditionsTab = default;
        if (HasConditionPage)
        {
            valuesTab = new KumikoRect(x, y, half - 2, ModeSwitchHeight);
            conditionsTab = new KumikoRect(x + half + 2, y, half - 2, ModeSwitchHeight);
            y += ModeSwitchHeight + SeparatorMargin;
        }

        KumikoRect quick = default;
        if (_quick.Length > 0)
        {
            quick = new KumikoRect(x, y, width, _quick.Length * QuickRowHeight);
            y += QuickSectionHeight;
        }

        KumikoRect search = default, selectAll = default, deselectAll = default, list = default;
        ConditionsLayout conditions = default;
        if (_mode == KumikoFilterPopupMode.Values)
        {
            search = new KumikoRect(x, y + 2, width, SearchBoxHeight - 4);
            y += SearchBoxHeight + SeparatorMargin;

            (selectAll, deselectAll) = Pair(x, y, width, ButtonRowHeight, StacksSelectRows);
            y += SelectSectionHeight;

            list = new KumikoRect(x, y, width, ListViewHeight);
            y += list.Height + ValuesNoteHeight + SeparatorMargin;
        }
        else
        {
            conditions = LayoutConditions(x, y, width);
            y += ConditionsBodyHeight + SeparatorMargin;
        }
        float bottomSeparator = y;
        y += 1 + SeparatorMargin;

        float buttonWidth = (width - 8) / 3;
        float buttonHeight = ButtonRowHeight - 6;
        var ok = new KumikoRect(x, y + 3, buttonWidth, buttonHeight);
        var cancel = new KumikoRect(x + buttonWidth + 4, y + 3, buttonWidth, buttonHeight);
        var clear = new KumikoRect(x + (buttonWidth + 4) * 2, y + 3, buttonWidth, buttonHeight);

        return new PopupLayout(new KumikoRect(Bounds.X, Bounds.Y, PopupWidth, ComputePopupHeight()),
            sortAsc, sortDesc, search, selectAll, deselectAll, list, ok, cancel, clear, topSeparator, bottomSeparator,
            valuesTab, conditionsTab, conditions, quick);
    }

    // ── Drawing ──────────────────────────────────────────────────

    /// <inheritdoc />
    public override void OnDraw(IDrawingContext ctx)
    {
        if (!IsVisible) return;

        EnsureSearchApplied();
        MeasureLabels(ctx); // a popup shown without a popup manager; otherwise it is measured already
        var layout = Layout();
        var popupRect = layout.Popup;

        // Background and border (the popup manager draws the shadow)
        ctx.FillRect(popupRect, Paints.Get(color: BackgroundColor));
        ctx.DrawRect(popupRect, Paints.Get(color: BorderColor, strokeWidth: 1));

        float x = layout.FirstSortRow.X;
        float contentWidth = PopupWidth - PopupPadding * 2;
        var separatorPaint = Paints.Get(color: SeparatorColor, strokeWidth: 1);

        DrawSortRow(ctx, layout);
        ctx.DrawLine(x, layout.TopSeparatorY, x + contentWidth, layout.TopSeparatorY, separatorPaint);
        if (HasConditionPage) DrawModeSwitch(ctx, layout);
        if (_quick.Length > 0) DrawQuick(ctx, layout);
        if (_mode == KumikoFilterPopupMode.Values)
        {
            DrawSearchBox(ctx, layout.Search);
            DrawSelectAllRow(ctx, layout);
            DrawCheckboxList(ctx, layout.List);
            DrawValuesNote(ctx, layout.List);
        }
        else
        {
            PlaceConditionEditors(layout);
            DrawConditions(ctx, layout);
        }
        ctx.DrawLine(x, layout.BottomSeparatorY, x + contentWidth, layout.BottomSeparatorY, separatorPaint);
        DrawActionButtons(ctx, layout);

        // An open operator drop-down or calendar goes over everything else
        OpenChild?.OnDraw(ctx);
    }

    private void DrawSortRow(IDrawingContext ctx, PopupLayout layout)
    {
        var textPaint = Paints.Get(color: AccentColor, font: SmallFont, isAntiAlias: true);
        var iconPaint = Paints.Get(color: AccentColor, isAntiAlias: true);

        // The first row sorts in the column's first header-tap direction, the second row in the opposite one.
        var firstDir = _column.FirstSortDirection;
        var secondDir = KumikoColumn.Opposite(firstDir);

        var firstRect = layout.FirstSortRow;
        if (_hoveredItemIndex == -1000)
            ctx.FillRect(firstRect, Paints.Get(color: HoverColor));
        DrawSortArrow(ctx, firstRect.X + 8, firstRect.Y + SortRowHeight / 2, firstDir, iconPaint);
        ctx.DrawTextInRect(_dataSource.Strings.SortLabel(_column.ColumnType, firstDir), new KumikoRect(firstRect.X + SortLabelX, firstRect.Y, firstRect.Width - SortLabelX, SortRowHeight),
            textPaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);

        var secondRect = layout.SecondSortRow;
        if (_hoveredItemIndex == -1001)
            ctx.FillRect(secondRect, Paints.Get(color: HoverColor));
        DrawSortArrow(ctx, secondRect.X + 8, secondRect.Y + SortRowHeight / 2, secondDir, iconPaint);
        ctx.DrawTextInRect(_dataSource.Strings.SortLabel(_column.ColumnType, secondDir), new KumikoRect(secondRect.X + SortLabelX, secondRect.Y, secondRect.Width - SortLabelX, SortRowHeight),
            textPaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
    }

    private void DrawSortArrow(IDrawingContext ctx, float x, float centerY, KumikoSortDirection direction, KumikoPaint paint)
    {
        // A 12 px square centered on the 8 px arrow slot at x
        IconProvider.DrawIcon(ctx,
            direction == KumikoSortDirection.Descending ? KumikoIcon.SortDescending : KumikoIcon.SortAscending,
            new KumikoRect(x - 2, centerY - 6, 12, 12), paint);
    }

    private void DrawSearchBox(IDrawingContext ctx, KumikoRect searchRect)
    {
        // The search box is a DrawnTextBox styled from this popup's (themed) colors
        _search.Bounds = searchRect;
        _search.Font = SmallFont;
        _search.TextColor = TextColor;
        _search.CursorColor = CursorColor;
        _search.BackgroundColor = SearchBackgroundColor;
        _search.EditingBackgroundColor = SearchBackgroundColor;
        _search.BorderColor = SearchBorderColor;
        _search.FocusedBorderColor = SearchFocusBorderColor;
        _search.BorderWidth = 1f;
        _search.OnDraw(ctx);

        if (_search.Text.Length == 0)
        {
            ctx.DrawTextInRect(_dataSource.Strings.FilterSearchPlaceholder, new KumikoRect(searchRect.X + 8, searchRect.Y, searchRect.Width - 12, searchRect.Height),
                Paints.Get(color: PlaceholderColor, font: SmallFont, isAntiAlias: true),
                KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
        }
    }

    private void DrawSelectAllRow(IDrawingContext ctx, PopupLayout layout)
    {
        var textPaint = Paints.Get(color: AccentColor, font: SmallFont, isAntiAlias: true);

        // Select All
        var selectAllRect = layout.SelectAll;
        if (_hoveredItemIndex == -2000)
            ctx.FillRect(selectAllRect, Paints.Get(color: HoverColor));
        // The box shows the state of the values on offer: checked, unchecked or mixed
        float cbIX = selectAllRect.X + 8;
        float cbIY = selectAllRect.Y + (ButtonRowHeight - 12) / 2;
        var allState = SelectAllState;
        var allBox = new KumikoRect(cbIX, cbIY, 12, 12);
        ctx.DrawRect(allBox, Paints.Get(color: AccentColor, strokeWidth: 1.5f, isAntiAlias: true));
        if (allState == DrawnCheckState.Checked)
        {
            ctx.FillRect(new KumikoRect(cbIX + 2, cbIY + 2, 8, 8), Paints.Get(color: AccentColor));
            IconProvider.DrawIcon(ctx, KumikoIcon.Check, allBox,
                Paints.Get(color: ButtonTextColor, strokeWidth: 1.5f, isAntiAlias: true));
        }
        else if (allState == DrawnCheckState.Indeterminate)
        {
            IconProvider.DrawIcon(ctx, KumikoIcon.Indeterminate, allBox,
                Paints.Get(color: AccentColor, strokeWidth: 1.5f, isAntiAlias: true));
        }
        ctx.DrawTextInRect(_dataSource.Strings.FilterSelectAll, new KumikoRect(selectAllRect.X + SelectLabelX, selectAllRect.Y, selectAllRect.Width - SelectLabelX, ButtonRowHeight),
            textPaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);

        // Deselect All
        var deselectAllRect = layout.DeselectAll;
        if (_hoveredItemIndex == -2001)
            ctx.FillRect(deselectAllRect, Paints.Get(color: HoverColor));
        // Draw empty checkbox icon
        float cbIX2 = deselectAllRect.X + 8;
        float cbIY2 = deselectAllRect.Y + (ButtonRowHeight - 12) / 2;
        ctx.DrawRect(new KumikoRect(cbIX2, cbIY2, 12, 12), Paints.Get(color: AccentColor, strokeWidth: 1.5f, isAntiAlias: true));
        ctx.DrawTextInRect(_dataSource.Strings.FilterDeselectAll, new KumikoRect(deselectAllRect.X + SelectLabelX, deselectAllRect.Y, deselectAllRect.Width - SelectLabelX, ButtonRowHeight),
            textPaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
    }

    private void DrawCheckboxList(IDrawingContext ctx, KumikoRect list)
    {
        if (list.Height <= 0) return;

        ctx.Save();
        ctx.ClipRect(new KumikoRect(list.X - 1, list.Y, list.Width + 2, list.Height));

        var textPaint = Paints.Get(color: TextColor, font: SmallFont, isAntiAlias: true);
        var checkPaint = Paints.Get(color: ButtonTextColor, strokeWidth: 2f, isAntiAlias: true);
        bool scrollable = MaxScrollOffset > 0;
        float textRight = scrollable ? ScrollbarHitWidth : 0;

        // Only the rows in view
        int first = Math.Max(0, (int)(_scrollOffset / CheckboxItemHeight));
        int last = Math.Min(_visible.Count - 1, (int)((_scrollOffset + list.Height) / CheckboxItemHeight));
        for (int i = first; i <= last; i++)
        {
            float itemY = list.Y + i * CheckboxItemHeight - _scrollOffset;
            var item = _allItems[_visible[i]];
            var itemRect = new KumikoRect(list.X, itemY, list.Width, CheckboxItemHeight);

            if (_hoveredItemIndex == i)
                ctx.FillRect(itemRect, Paints.Get(color: HoverColor));
            if (_focusIndex == i)
                ctx.DrawRect(new KumikoRect(itemRect.X + 0.5f, itemRect.Y + 0.5f, itemRect.Width - 1, itemRect.Height - 1),
                    Paints.Get(color: KeyboardFocusColor, strokeWidth: 1));

            // Checkbox
            float cbX = list.X + 4;
            float cbY = itemY + (CheckboxItemHeight - CheckboxSize) / 2;
            var boxPaint = Paints.Get(color: item.IsChecked ? CheckmarkColor : BorderColor, strokeWidth: 1.5f, isAntiAlias: true);
            ctx.DrawRect(new KumikoRect(cbX, cbY, CheckboxSize, CheckboxSize), boxPaint);

            if (item.IsChecked)
            {
                var fillPaint = Paints.Get(color: CheckmarkColor);
                ctx.FillRect(new KumikoRect(cbX + 2, cbY + 2, CheckboxSize - 4, CheckboxSize - 4), fillPaint);
                IconProvider.DrawIcon(ctx, KumikoIcon.Check, new KumikoRect(cbX, cbY, CheckboxSize, CheckboxSize), checkPaint);
            }

            // Text
            var textRect = new KumikoRect(cbX + CheckboxSize + 6, itemY, list.Width - CheckboxSize - 14 - textRight, CheckboxItemHeight);
            ctx.DrawTextInRect(item.DisplayText, textRect, textPaint,
                KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
        }

        // Scrollbar
        if (scrollable)
        {
            var thumb = ScrollbarThumb(list);
            ScrollThumb.Fill(ctx, new KumikoRect(list.Right - 5, thumb.Y, 4, thumb.Height),
                Paints.Get(color: PlaceholderColor.WithAlpha(_pressTarget == Target.Scrollbar ? (byte)220 : (byte)150)));
        }

        ctx.Restore();
    }

    private KumikoRect ScrollbarThumb(KumikoRect list)
    {
        float thumbHeight = ScrollThumb.Length(list.Height, list.Height, ContentHeight, MinThumbHeight);
        float thumbY = ScrollThumb.Start(list.Y, list.Height, thumbHeight, _scrollOffset, MaxScrollOffset);
        return new KumikoRect(list.Right - ScrollbarHitWidth, thumbY, ScrollbarHitWidth, thumbHeight);
    }

    private void DrawActionButtons(IDrawingContext ctx, PopupLayout layout)
    {
        // OK button
        ctx.FillRoundRect(layout.Ok, 3, Paints.Get(color: ButtonColor));
        ctx.DrawTextInRect(_dataSource.Strings.FilterOk, layout.Ok,
            Paints.Get(color: ButtonTextColor, font: SmallFont, isAntiAlias: true),
            KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);

        // Cancel button
        ctx.DrawRoundRect(layout.Cancel, 3, Paints.Get(color: BorderColor, strokeWidth: 1));
        ctx.DrawTextInRect(_dataSource.Strings.FilterCancel, layout.Cancel,
            Paints.Get(color: TextColor, font: SmallFont, isAntiAlias: true),
            KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);

        // Clear button
        ctx.DrawRoundRect(layout.Clear, 3, Paints.Get(color: BorderColor, strokeWidth: 1));
        ctx.DrawTextInRect(_dataSource.Strings.FilterClear, layout.Clear,
            Paints.Get(color: AccentColor, font: SmallFont, isAntiAlias: true),
            KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);

        // The keyboard is on a button (Tab)
        if (IsFocused)
        {
            switch (_stop)
            {
                case FocusStop.Ok: DrawFocusRing(ctx, layout.Ok); break;
                case FocusStop.Cancel: DrawFocusRing(ctx, layout.Cancel); break;
                case FocusStop.Clear: DrawFocusRing(ctx, layout.Clear); break;
            }
        }
    }

    // ── Hit testing ──────────────────────────────────────────────

    /// <inheritdoc />
    public override bool HitTest(float x, float y)
    {
        if (!IsVisible || !IsEnabled) return false;
        EnsureSearchApplied();
        if (OpenChild is { } open && open.HitTest(x, y)) return true; // a drop-down or calendar may reach outside the popup
        return new KumikoRect(Bounds.X, Bounds.Y, PopupWidth, ComputePopupHeight()).Contains(x, y);
    }

    private Target TargetAt(PopupLayout layout, float x, float y)
    {
        if (layout.FirstSortRow.Contains(x, y)) return Target.FirstSortRow;
        if (layout.SecondSortRow.Contains(x, y)) return Target.SecondSortRow;
        if (layout.ValuesTab.Contains(x, y)) return Target.ValuesTab;
        if (layout.ConditionsTab.Contains(x, y)) return Target.ConditionsTab;
        if (_mode == KumikoFilterPopupMode.Conditions)
        {
            var c = layout.Conditions;
            if (c.Operator1.Contains(x, y)) return Target.Operator1;
            if (c.Value1.Contains(x, y) && ShowsValue(0)) return Target.Value1;
            if (c.And.Contains(x, y)) return Target.And;
            if (c.Or.Contains(x, y)) return Target.Or;
            if (c.Operator2.Contains(x, y)) return Target.Operator2;
            if (c.Value2.Contains(x, y) && ShowsValue(1)) return Target.Value2;
        }
        if (_quick.Length > 0 && layout.Quick.Contains(x, y)) return Target.Quick;
        if (layout.Search.Contains(x, y)) return Target.Search;
        if (layout.SelectAll.Contains(x, y)) return Target.SelectAll;
        if (layout.DeselectAll.Contains(x, y)) return Target.DeselectAll;
        if (layout.List.Contains(x, y))
            return MaxScrollOffset > 0 && x >= layout.List.Right - ScrollbarHitWidth ? Target.Scrollbar : Target.List;
        if (layout.Ok.Contains(x, y)) return Target.Ok;
        if (layout.Cancel.Contains(x, y)) return Target.Cancel;
        if (layout.Clear.Contains(x, y)) return Target.Clear;
        return Target.None;
    }

    /// <summary>The index (into the visible values) of the row at a viewport y, or -1.</summary>
    private int ItemAt(KumikoRect list, float y)
    {
        if (y < list.Y || y >= list.Bottom) return -1;
        int index = (int)((y - list.Y + _scrollOffset) / CheckboxItemHeight);
        return index >= 0 && index < _visible.Count ? index : -1;
    }

    // ── Pointer input ────────────────────────────────────────────

    /// <summary>
    /// A press starts a gesture on what it lands on: buttons act on release over the same button, the
    /// list toggles an item on release unless the pointer moved (then it scrolls), the scrollbar drags,
    /// and the search box places its caret.
    /// </summary>
    public override bool OnPointerDown(KumikoPointerEventArgs e)
    {
        if (!IsEnabled) return false;
        EnsureSearchApplied();
        var layout = Layout();
        PlaceConditionEditors(layout);
        _pressY = _lastPanY = e.Y;
        _isPanning = false;
        _pressItem = -1;
        _pressChild = null;

        // An open drop-down or calendar is on top: a press elsewhere only closes it
        if (OpenChild is { } open)
        {
            PressWithOpenChild(open, e);
            InvalidateVisual();
            return true;
        }

        _pressTarget = TargetAt(layout, e.X, e.Y);

        if (IsChildTarget(_pressTarget))
        {
            PressConditionEditor(_pressTarget, e);
            InvalidateVisual();
            return true;
        }

        switch (_pressTarget)
        {
            case Target.Search:
                _focusIndex = -1;
                SetStop(FocusStop.Search, announce: false);
                _search.OnPointerDown(e);
                KeyboardFocusRequested?.Invoke(this, EventArgs.Empty);
                break;

            case Target.List:
                _pressItem = ItemAt(layout.List, e.Y);
                break;

            case Target.Quick:
                _pressQuick = QuickAt(layout.Quick, e.Y);
                break;

            case Target.Scrollbar:
                var thumb = ScrollbarThumb(layout.List);
                if (e.Y < thumb.Y || e.Y > thumb.Bottom)
                    ScrollThumbTo(layout.List, e.Y - thumb.Height / 2); // jump: center the thumb on the press
                _scrollbarGrab = e.Y - ScrollbarThumb(layout.List).Y;
                break;
        }

        InvalidateVisual();
        return true; // Consume all presses inside the popup
    }

    /// <summary>Drag to scroll the list or the scrollbar, select in the search box, or show hover.</summary>
    public override bool OnPointerMove(KumikoPointerEventArgs e)
    {
        if (!IsEnabled) return false;
        EnsureSearchApplied();
        var layout = Layout();

        if (_pressTarget == Target.Child && _pressChild != null)
        {
            _pressChild.OnPointerMove(e);
            return true;
        }
        if (_pressTarget == Target.None && OpenChild is { } open)
        {
            open.OnPointerMove(e); // hover over the drop-down's items
            return true;
        }

        switch (_pressTarget)
        {
            case Target.List:
                if (!_isPanning && Math.Abs(e.Y - _pressY) > DragThreshold)
                {
                    _isPanning = true;
                    _lastPanY = PanStart.Origin(_pressY, e.Y, DragThreshold);
                }
                if (_isPanning)
                {
                    ScrollTo(_scrollOffset + (_lastPanY - e.Y));
                    _lastPanY = e.Y;
                }
                break;

            case Target.Scrollbar:
                ScrollThumbTo(layout.List, e.Y - _scrollbarGrab);
                break;

            case Target.Search:
                _search.OnPointerMove(e);
                break;
        }

        UpdateHover(layout, e.X, e.Y);
        return true;
    }

    /// <inheritdoc />
    public override bool OnPointerUp(KumikoPointerEventArgs e)
    {
        if (!IsEnabled) return false;
        var layout = Layout();
        var pressed = _pressTarget;
        _pressTarget = Target.None;
        bool sameTarget = TargetAt(layout, e.X, e.Y) == pressed;

        if (pressed == Target.Child)
        {
            var child = _pressChild;
            _pressChild = null;
            child?.OnPointerUp(e);
            InvalidateVisual();
            return true;
        }

        switch (pressed)
        {
            case Target.Search:
                _search.OnPointerUp(e);
                break;
            case Target.List when !_isPanning:
                int item = ItemAt(layout.List, e.Y);
                if (item >= 0 && item == _pressItem)
                {
                    var filterItem = _allItems[_visible[item]];
                    filterItem.IsChecked = !filterItem.IsChecked;
                }
                break;
            case Target.Quick when sameTarget:
                int quickRow = QuickAt(layout.Quick, e.Y);
                if (quickRow >= 0 && quickRow == _pressQuick)
                {
                    _quickFocus = quickRow;
                    SetStop(FocusStop.Quick, announce: false);
                    ToggleQuick(quickRow);
                }
                break;
            case Target.FirstSortRow when sameTarget:
                SortRequested?.Invoke(this, _column.FirstSortDirection);
                break;
            case Target.SecondSortRow when sameTarget:
                SortRequested?.Invoke(this, KumikoColumn.Opposite(_column.FirstSortDirection));
                break;
            case Target.SelectAll when sameTarget:
                SelectAll();
                break;
            case Target.DeselectAll when sameTarget:
                DeselectAll();
                break;
            case Target.Ok when sameTarget:
                ApplyFilter();
                break;
            case Target.Cancel when sameTarget:
                Cancel();
                break;
            case Target.Clear when sameTarget:
                ClearFilter();
                break;
            case Target.ValuesTab when sameTarget:
                SetStop(FocusStop.Search, announce: false);
                SetMode(KumikoFilterPopupMode.Values, announce: true);
                break;
            case Target.ConditionsTab when sameTarget:
                SetStop(FocusStop.Operator1, announce: false);
                SetMode(KumikoFilterPopupMode.Conditions, announce: true);
                break;
            case Target.And when sameTarget:
                SetStop(FocusStop.Combination, announce: false);
                SetCombination(FilterCombination.And);
                break;
            case Target.Or when sameTarget:
                SetStop(FocusStop.Combination, announce: false);
                SetCombination(FilterCombination.Or);
                break;
        }

        _isPanning = false;
        _pressItem = -1;
        _pressQuick = -1;
        InvalidateVisual();
        return true;
    }

    /// <summary>The mouse wheel or a trackpad scrolls the value list.</summary>
    public override bool OnScroll(KumikoPointerEventArgs e)
    {
        EnsureSearchApplied();
        if (OpenChild is { } open)
        {
            open.OnScroll(e); // the operator list or the calendar's months
            return true;
        }
        if (_mode == KumikoFilterPopupMode.Conditions) return true;
        ScrollTo(_scrollOffset - e.GetScrollPixelsY(CheckboxItemHeight * WheelRowsPerNotch));
        UpdateHover(Layout(), e.X, e.Y);
        return true;
    }

    private void UpdateHover(PopupLayout layout, float x, float y)
    {
        int old = _hoveredItemIndex;
        _hoveredItemIndex = TargetAt(layout, x, y) switch
        {
            Target.FirstSortRow => -1000,
            Target.SecondSortRow => -1001,
            Target.SelectAll => -2000,
            Target.DeselectAll => -2001,
            Target.Quick => QuickAt(layout.Quick, y) is var quickRow and >= 0 ? -3000 - quickRow : -1,
            Target.List when !_isPanning => ItemAt(layout.List, y),
            _ => -1,
        };
        if (_hoveredItemIndex != old)
            InvalidateVisual();
    }

    private void ScrollTo(float offset)
    {
        float clamped = Math.Clamp(offset, 0, MaxScrollOffset);
        if (Math.Abs(clamped - _scrollOffset) < 0.01f) return;
        _scrollOffset = clamped;
        InvalidateVisual();
    }

    private void ScrollThumbTo(KumikoRect list, float thumbTop)
    {
        float offset = ScrollThumb.OffsetAt(thumbTop, list.Y, list.Height, ScrollbarThumb(list).Height, MaxScrollOffset);
        if (float.IsNaN(offset)) return;
        ScrollTo(offset);
    }

    private void EnsureItemVisible(int index)
    {
        float top = index * CheckboxItemHeight;
        if (top < _scrollOffset)
            ScrollTo(top);
        else if (top + CheckboxItemHeight > _scrollOffset + ListViewHeight)
            ScrollTo(top + CheckboxItemHeight - ListViewHeight);
    }

    // ── Keyboard input ───────────────────────────────────────────

    /// <summary>
    /// Up/Down and PageUp/PageDown move through the values, Space toggles the current one (or types a
    /// space in the search), Enter applies, Escape cancels; everything else edits the search text.
    /// Tab and Shift+Tab move between the mode switch, the search box or the conditions, and the buttons; on the
    /// Conditions page the keys go to the operator drop-down or value editor the keyboard is on, an open drop-down or
    /// calendar takes them first, and Escape closes it.
    /// </summary>
    public override bool OnKeyDown(KumikoKeyEventArgs e)
    {
        EnsureSearchApplied();

        // An open drop-down or calendar takes the keys; Escape and Tab close it
        if (OpenChild is { } open)
        {
            if (e.Key == KumikoKey.Tab)
            {
                CloseNestedPopup();
                MoveStop(e.HasShift ? -1 : 1);
                return true;
            }
            if (!open.OnKeyDown(e) && e.Key == KumikoKey.Escape) CloseNestedPopup();
            InvalidateVisual();
            return true;
        }

        // An input method composing in a text box gets Enter and Escape first
        if (FocusedTextBox is { Composition: not null } composing && e.Key is KumikoKey.Enter or KumikoKey.Escape)
            return composing.OnKeyDown(e);

        switch (e.Key)
        {
            case KumikoKey.Tab:
                MoveStop(e.HasShift ? -1 : 1);
                return true;

            case KumikoKey.Escape:
                Cancel();
                return true;

            case KumikoKey.Enter:
                Activate(_stop);
                return true;
        }

        if (HandleStopKey(e) is { } handled)
            return handled;
        if (_mode == KumikoFilterPopupMode.Conditions)
            return HandleConditionEditorKey(e);

        // On Values every other key is the list's or the search box's
        if (_stop != FocusStop.Search) SetStop(FocusStop.Search, announce: false);

        switch (e.Key)
        {
            case KumikoKey.Down:
                MoveFocus(_focusIndex < 0 ? 0 : _focusIndex + 1);
                return true;

            case KumikoKey.Up:
                if (_focusIndex <= 0) { _focusIndex = -1; InvalidateVisual(); } // back to the search box
                else MoveFocus(_focusIndex - 1);
                return true;

            case KumikoKey.PageDown:
                MoveFocus(Math.Max(0, _focusIndex) + PageSize);
                return true;

            case KumikoKey.PageUp:
                MoveFocus(Math.Max(0, _focusIndex - PageSize));
                return true;

            case KumikoKey.Space when _focusIndex >= 0:
                ToggleFocused();
                return true;

            case KumikoKey.Character when e.Character == ' ' && _focusIndex >= 0 && string.IsNullOrEmpty(e.Text):
                ToggleFocused();
                return true;

            case KumikoKey.Space:
                // Space arrives as KumikoKey.Space (not Character) on Apple platforms
                // because PressesBegan intercepts the spacebar before InsertText is called.
                _search.InsertText(" ");
                return true;
        }

        // Everything else edits the search text, which takes the keyboard back from the list
        _focusIndex = -1;
        return _search.OnKeyDown(e) || e.Key == KumikoKey.Character;
    }

    private int PageSize => Math.Max(1, (int)(ListViewHeight / CheckboxItemHeight) - 1);

    private void MoveFocus(int index)
    {
        if (_visible.Count == 0) return;
        _focusIndex = Math.Clamp(index, 0, _visible.Count - 1);
        EnsureItemVisible(_focusIndex);
        InvalidateVisual();
    }

    private void ToggleFocused()
    {
        var item = _allItems[_visible[_focusIndex]];
        item.IsChecked = !item.IsChecked;
        InvalidateVisual();
    }

    // ── Focus ────────────────────────────────────────────────────

    /// <inheritdoc />
    protected override void OnGotFocus() => ApplyFocus();

    /// <inheritdoc />
    protected override void OnLostFocus() => ApplyFocus();

    // ── Actions ──────────────────────────────────────────────────

    private void SelectAll()
    {
        foreach (int i in _visible)
            _allItems[i].IsChecked = true;
        InvalidateVisual();
    }

    private void DeselectAll()
    {
        foreach (int i in _visible)
            _allItems[i].IsChecked = false;
        InvalidateVisual();
    }

    private void ApplyFilter()
    {
        if (_loadingValues && _mode == KumikoFilterPopupMode.Values) return; // there is nothing to choose from yet
        _search.CommitComposition();
        _texts[0].CommitComposition();
        _texts[1].CommitComposition();
        EnsureSearchApplied();

        // The conditions: as the Conditions page shows them once the user changed it, else as the filter had them. A
        // value that does not parse keeps the popup open with its message.
        var existing = _column.ActiveFilter;
        FilterCondition? condition1, condition2;
        var combination = existing?.Combination ?? FilterCombination.And;
        if (_conditionsEdited)
        {
            if (!TryReadConditions(out condition1, out condition2)) return;
            combination = _combination;
        }
        else
        {
            condition1 = existing?.Condition1?.Clone();
            condition2 = existing?.Condition2?.Clone();
        }

        // Collect selected values. With a search, OK filters to the checked values that match it (like Excel):
        // the values the search hid are not part of the choice.
        var selectedValues = new HashSet<string>();
        bool allSelected = true;

        if (_appliedSearch.Length > 0)
        {
            foreach (int i in _visible)
                if (_allItems[i].IsChecked)
                    selectedValues.Add(_allItems[i].Value);
            allSelected = selectedValues.Count == _allItems.Count;
        }
        else
        {
            foreach (var item in _allItems)
            {
                if (item.IsChecked)
                    selectedValues.Add(item.Value);
                else
                    allSelected = false;
            }
        }

        // OK applies the values and the conditions; a page the user did not change keeps what the filter had.
        // The result is a new description, so FilterChanging sees the change like any other.
        bool hasConditions = condition1 != null;
        var predefinedNames = CheckedQuickNames();

        if (allSelected && !hasConditions && predefinedNames == null)
        {
            // All selected and nothing else active = no filter needed
            _dataSource.SetColumnFilter(_column, null);
        }
        else
        {
            var filter = new FilterDescription(_column)
            {
                // All selected means no value-list filter; the conditions (if any) keep filtering.
                SelectedValues = allSelected ? null : selectedValues,
                Condition1 = condition1,
                Condition2 = condition1 != null ? condition2 : null,
                Combination = combination,
                PredefinedFilterNames = predefinedNames,
            };
            _dataSource.SetColumnFilter(_column, filter);
        }

        FilterApplied?.Invoke(this, EventArgs.Empty);
    }

    private void Cancel()
    {
        FilterCancelled?.Invoke(this, EventArgs.Empty);
    }

    private void ClearFilter()
    {
        _dataSource.SetColumnFilter(_column, null);

        // Reset all items to checked
        foreach (var item in _allItems)
            item.IsChecked = true;
        UncheckQuick();

        FilterCleared?.Invoke(this, EventArgs.Empty);
    }

    // ── Internal types ───────────────────────────────────────────

    private sealed class FilterItem
    {
        public string DisplayText { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public bool IsChecked { get; set; } = true;
    }
}
