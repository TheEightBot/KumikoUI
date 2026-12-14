using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Creates appropriate drawn editor components for each column type.
/// </summary>
public static class CellEditorFactory
{
    /// <summary>
    /// Create an editor component for the given column type,
    /// positioned at the cell bounds.
    /// </summary>
    /// <param name="column">The edited column.</param>
    /// <param name="currentValue">The cell's value.</param>
    /// <param name="cellBounds">Where the editor goes.</param>
    /// <param name="initialCharacter">A typed character that opened the edit, which replaces the text.</param>
    /// <param name="selectionMode">How the text is selected when editing starts.</param>
    /// <param name="culture">The culture text editors show numbers and dates in (the grid's
    /// <see cref="KumikoSource.Culture"/>), so the text parses back to the same value; the current culture
    /// when null.</param>
    public static DrawnComponent? CreateEditor(
        KumikoColumn column, object? currentValue,
        KumikoRect cellBounds, char? initialCharacter = null,
        EditTextSelectionMode selectionMode = EditTextSelectionMode.SelectAll,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var editor = column.ColumnType switch
        {
            KumikoColumnType.Text => CreateTextEditor(column, currentValue, cellBounds, initialCharacter, selectionMode, culture),
            KumikoColumnType.Numeric => CreateNumericEditor(column, currentValue, cellBounds, initialCharacter, selectionMode, culture),
            KumikoColumnType.Date or KumikoColumnType.DateTime => CreateDateEditor(column, currentValue, cellBounds, initialCharacter, culture),
            KumikoColumnType.Time => CreateTimeEditor(column, currentValue, cellBounds, initialCharacter, culture),
            KumikoColumnType.Boolean => null, // Toggled directly, no overlay editor
            KumikoColumnType.ComboBox => CreateComboBoxEditor(column, currentValue, cellBounds, initialCharacter, culture),
            KumikoColumnType.Picker => CreatePickerEditor(column, currentValue, cellBounds),
            KumikoColumnType.Image => null, // Not editable
            KumikoColumnType.ProgressBar => null, // Read-only display
            KumikoColumnType.Template => CreateTemplateEditor(column, currentValue, cellBounds, initialCharacter, culture),
            _ => null
        };

        // From here on, a value change is the user's: it makes the editor dirty (IValueEditor.IsDirty)
        if (editor is { IsTrackingChanges: false })
            editor.StartTrackingChanges();
        return editor;
    }

    /// <summary>
    /// Extract the current value from an active editor, as the editor holds it: the text of a text box,
    /// the number of a numeric up/down, the date of a date picker, the selected value of a combo box or
    /// picker. <see cref="EditSession.CommitEdit"/> converts it to the property type with
    /// <see cref="Data.KumikoValueConverter"/>.
    /// </summary>
    public static object? GetEditorValue(DrawnComponent editor, KumikoColumn column) =>
        editor is IValueEditor valueEditor ? valueEditor.Value : null;

    /// <summary>
    /// Applies theme colors from a <see cref="KumikoStyle"/> to the given editor component.
    /// Dispatches to the component-specific <c>ApplyTheme</c> method; every editor also takes the style's
    /// <see cref="KumikoStyle.IconProvider"/>.
    /// </summary>
    public static void ApplyThemeToEditor(DrawnComponent editor, KumikoStyle style)
    {
        editor.IconProvider = style.IconProvider;
        switch (editor)
        {
            case DrawnTextBox textBox: textBox.ApplyTheme(style); break;
            case DrawnComboBox comboBox: comboBox.ApplyTheme(style); break;
            case DrawnNumericUpDown numeric: numeric.ApplyTheme(style); break;
            case DrawnDatePicker datePicker: datePicker.ApplyTheme(style); break;
            case DrawnTimePicker timePicker: timePicker.ApplyTheme(style); break;
            case DrawnScrollPicker picker: picker.ApplyTheme(style); break;
            case DrawnActionButtons actionButtons: actionButtons.ApplyTheme(style); break;
        }
    }

    /// <summary>
    /// Sets the font of an editor that shows text (text box, combo box, numeric up/down, date picker, scroll
    /// picker), so it draws and measures like the cell it replaces. Other editors are left alone.
    /// </summary>
    /// <param name="editor">The editor component.</param>
    /// <param name="font">The font of the cell: family, size, bold and italic.</param>
    public static void ApplyFontToEditor(DrawnComponent editor, KumikoFont font)
    {
        switch (editor)
        {
            case DrawnTextBox textBox: textBox.ApplyFont(font); break;
            case DrawnComboBox comboBox: comboBox.ApplyFont(font); break;
            case DrawnNumericUpDown numeric: numeric.ApplyFont(font); break;
            case DrawnDatePicker datePicker: datePicker.ApplyFont(font); break;
            case DrawnTimePicker timePicker: timePicker.ApplyFont(font); break;
            case DrawnScrollPicker picker: picker.ApplyFont(font); break;
        }
    }

    /// <summary>
    /// Tells an editor the visible area its popups must stay inside (<see cref="DrawnComponent.PopupViewport"/>),
    /// and slides a scroll picker, which is drawn over the cell instead of beside it, into that area.
    /// </summary>
    /// <param name="editor">The editor component.</param>
    /// <param name="viewport">The grid's visible area; empty for no limit.</param>
    public static void ApplyViewportToEditor(DrawnComponent editor, KumikoRect viewport)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0) return;
        editor.PopupViewport = viewport;
        if (editor is DrawnScrollPicker picker)
            picker.Bounds = PopupLayout.Clamp(picker.Bounds, viewport);
    }

    // ── Editor creation ─────────────────────────────────────────

    /// <summary>A value as editable text: no display format, in the grid's culture, so it parses back.</summary>
    internal static string FormatForEditing(object? value, CultureInfo culture) => value switch
    {
        null => string.Empty,
        IFormattable formattable => formattable.ToString(null, culture),
        _ => value.ToString() ?? string.Empty,
    };

    private static DrawnTextBox CreateTextEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter,
        EditTextSelectionMode selectionMode, CultureInfo culture)
    {
        var textBox = new DrawnTextBox
        {
            Bounds = cellBounds,
            Font = new KumikoFont("Default", 13),
            IsVisible = true,
            Padding = 4f,
            InitialSelectionMode = initialCharacter.HasValue
                ? EditTextSelectionMode.CursorAtEnd  // Typing trigger → cursor at end
                : selectionMode
        };

        ApplyInputRules(textBox, column);
        textBox.Text = FormatForEditing(value, culture, textBox);
        if (initialCharacter.HasValue)
        {
            // The typed character replaces the value: a change by the user
            if (HasInputRules(textBox))
                ReplaceWithTyped(textBox, initialCharacter.Value);
            else
            {
                textBox.StartTrackingChanges();
                textBox.Text = initialCharacter.Value.ToString();
            }
        }

        return textBox;
    }

    /// <summary>The column's input mask, maximum length, input validator and output formatter on a text box.</summary>
    private static void ApplyInputRules(DrawnTextBox textBox, KumikoColumn column)
    {
        textBox.InputMask = column.EditorMask;
        textBox.InputMaskIncludesLiterals = column.EditorMaskIncludesLiterals;
        textBox.MaskPromptChar = column.EditorMaskPromptChar is { Length: > 0 } prompt ? prompt[0] : '_';
        textBox.MaxLength = column.EditorMaxLength;
        textBox.InputValidator = column.EditorInputValidator;
        textBox.OutputFormatter = column.EditorOutputFormatter;
    }

    /// <summary>Whether a character typed to open the edit must go through the box's input rules.</summary>
    private static bool HasInputRules(DrawnTextBox textBox) =>
        !string.IsNullOrEmpty(textBox.InputMask) || textBox.MaxLength > 0 || textBox.InputValidator != null;

    /// <summary>
    /// The typed character replaces the text, through the input rules: one the mask, the validator or the length refuses
    /// leaves the value as it was and the edit unchanged.
    /// </summary>
    internal static void ReplaceWithTyped(DrawnTextBox textBox, char typed)
    {
        textBox.StartTrackingChanges();
        textBox.SetSelection(0, textBox.Text.Length);
        textBox.InsertText(typed.ToString());
    }

    /// <summary>The text of a value in an editor: as <see cref="FormatForEditing(object?, CultureInfo)"/>, laid out by the editor's mask.</summary>
    private static string FormatForEditing(object? value, CultureInfo culture, DrawnTextBox textBox)
    {
        string text = FormatForEditing(value, culture);
        return string.IsNullOrEmpty(textBox.InputMask) ? text : textBox.ApplyInputMask(text);
    }

    private static DrawnTextBox CreateNumericEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter,
        EditTextSelectionMode selectionMode, CultureInfo culture)
    {
        var textBox = new DrawnTextBox
        {
            Bounds = cellBounds,
            Font = new KumikoFont("Default", 13),
            IsVisible = true,
            NumericOnly = true,
            Padding = 4f,
            InitialSelectionMode = initialCharacter.HasValue
                ? EditTextSelectionMode.CursorAtEnd  // Typing trigger → cursor at end
                : selectionMode
        };

        ApplyInputRules(textBox, column);
        var number = culture.NumberFormat;
        textBox.Text = FormatForEditing(value, culture, textBox);
        if (initialCharacter.HasValue &&
            (char.IsDigit(initialCharacter.Value) ||
             initialCharacter.Value == '-' ||
             initialCharacter.Value == '.' ||
             number.NumberDecimalSeparator.Contains(initialCharacter.Value) ||
             number.NegativeSign.Contains(initialCharacter.Value)))
        {
            // The typed character replaces the value: a change by the user
            if (HasInputRules(textBox))
                ReplaceWithTyped(textBox, initialCharacter.Value);
            else
            {
                textBox.StartTrackingChanges();
                textBox.Text = initialCharacter.Value.ToString();
            }
        }

        return textBox;
    }

    private static DrawnDatePicker CreateDateEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter, CultureInfo culture)
    {
        var picker = new DrawnDatePicker
        {
            Bounds = cellBounds,
            IsVisible = true,
            Culture = culture,
            // A date and time column shows its time in the picker's time row, so the date takes the date part of the format
            DateFormat = column.ColumnType == KumikoColumnType.DateTime ? DatePartOfFormat(column.Format) : column.Format,
            MinDate = column.EditorMinDate,
            MaxDate = column.EditorMaxDate,
        };

        DateTime? initial = value switch
        {
            DateTime dt => dt,
            DateTimeOffset dto => dto.DateTime,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue),
            string text when DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed) => parsed,
            _ => null,
        };

        // An empty cell opens with nothing selected; a date keeps its time of day through the edit
        picker.SelectedDate = initial;
        picker.TimeOfDay = initial?.TimeOfDay ?? TimeSpan.Zero;
        if (column.ColumnType == KumikoColumnType.DateTime)
        {
            // Hours and minutes are editable; the seconds of the value survive an edit that leaves the time alone
            picker.ShowTimePicker = true;
            picker.Use24HourFormat = column.UsesTwentyFourHourTime(culture);
            picker.SetTimeOfDay(initial?.TimeOfDay ?? TimeSpan.Zero);
        }

        // Auto-open the calendar when the editor is created
        picker.OpenCalendar();

        // The typed character that opened the edit starts typing a date: a change by the user
        if (initialCharacter is { } typed && !char.IsControl(typed) && !char.IsWhiteSpace(typed))
        {
            picker.StartTrackingChanges();
            picker.OnKeyDown(new Input.KumikoKeyEventArgs { Key = Input.KumikoKey.Character, Character = typed });
        }

        return picker;
    }

    /// <summary>
    /// The format to show a date with in a date and time picker: the column's format when it shows no time, else null
    /// (the culture's short date pattern), since the picker adds the time itself.
    /// </summary>
    private static string? DatePartOfFormat(string? format)
    {
        if (string.IsNullOrEmpty(format)) return null;
        if (format.Length == 1) return "dDmMyY".Contains(format[0]) ? format : null;

        for (int i = 0; i < format.Length; i++)
        {
            char c = format[i];
            if (c is '\\') { i++; continue; }
            if (c is '\'' or '"')
            {
                int end = format.IndexOf(c, i + 1);
                if (end < 0) break;
                i = end;
                continue;
            }
            if (c is 'h' or 'H' or 'm' or 's' or 't' or 'f' or 'F' or 'K' or 'z') return null;
        }
        return format;
    }

    private static DrawnTimePicker? CreateTimeEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter, CultureInfo culture)
    {
        TimeSpan? initial;
        DateTime? baseDate = null;
        switch (value)
        {
            case null: initial = null; break;
            case TimeOnly time: initial = time.ToTimeSpan(); break;
            case TimeSpan span when span >= TimeSpan.Zero && span < TimeSpan.FromDays(1): initial = span; break;
            case TimeSpan: return null; // a duration of a day or more, or a negative one, is not a time of day: read-only
            case DateTime dt: initial = dt.TimeOfDay; baseDate = dt; break;
            case DateTimeOffset dto: initial = dto.TimeOfDay; baseDate = dto.DateTime; break;
            case string text when TimeOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed): initial = parsed.ToTimeSpan(); break;
            default: initial = null; break;
        }

        var picker = new DrawnTimePicker
        {
            Bounds = cellBounds,
            IsVisible = true,
            Culture = culture,
            MinuteStep = column.TimeMinuteStep,
            BaseDate = baseDate,
        };
        picker.Use24HourFormat = column.UsesTwentyFourHourTime(culture);
        if (initial is { } start) picker.TimeOfDay = start;

        // The typed character that opened the edit starts typing a time: a change by the user
        if (initialCharacter is { } typed && !char.IsControl(typed) && !char.IsWhiteSpace(typed))
        {
            picker.StartTrackingChanges();
            picker.OnKeyDown(new Input.KumikoKeyEventArgs { Key = Input.KumikoKey.Character, Character = typed });
        }

        return picker;
    }

    private static DrawnComboBox CreateComboBoxEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter, CultureInfo culture)
    {
        var comboBox = new DrawnComboBox
        {
            Bounds = cellBounds,
            IsVisible = true,
            IsFilterable = column.EditorIsFilterable,
            AllowsFreeText = column.EditorAllowsFreeText,
            MinimumSearchLength = column.EditorMinimumSearchLength,
            SearchDelay = column.EditorSearchDelay,
            Comparer = new KumikoComparer(culture),
        };

        // Paths, selectors and columns first: the items (and an items provider's results) are read with them.
        comboBox.DisplayMemberPath = column.EditorDisplayMemberPath;
        comboBox.ValueMemberPath = column.EditorValueMemberPath;
        comboBox.DisplaySelector = column.EditorDisplaySelector;
        comboBox.ValueSelector = column.EditorValueSelector;
        foreach (var dropdownColumn in column.EditorDropdownColumns)
            comboBox.DropdownColumns.Add(dropdownColumn);

        if (column.EditorItems != null)
            comboBox.SetItemsFromSource(column.EditorItems);

        comboBox.ItemsProvider = column.EditorItemsProvider;

        // An auto-complete or free-text editor keeps the cell's value even when no item has it (the items come from a
        // search, or the value was typed): it commits unchanged unless the user picks or types something else.
        if (value != null && (column.EditorItemsProvider != null || column.EditorAllowsFreeText))
            comboBox.SetSelectedValue(value, FormatForEditing(value, culture));
        else if (value != null)
            comboBox.SetSelectedValue(value);

        // Auto-open the dropdown when the editor is created (like DatePicker.OpenCalendar)
        comboBox.OpenDropdown();

        // The typed character that opened the edit jumps to its item (or starts the filter): a change by the user
        if (initialCharacter is { } typed && !char.IsControl(typed))
        {
            comboBox.StartTrackingChanges();
            comboBox.OnKeyDown(new Input.KumikoKeyEventArgs { Key = Input.KumikoKey.Character, Character = typed });
        }

        return comboBox;
    }

    private static DrawnScrollPicker CreatePickerEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds)
    {
        var picker = new DrawnScrollPicker
        {
            IsVisible = true
        };

        if (column.EditorItems != null)
        {
            // Each item is shown as its display text and committed as its value, with the same selectors and
            // member paths as the combo box; without them, as its text and itself (an enum, a number, an object)
            var texts = new List<string>();
            var values = new List<object?>();
            foreach (var item in column.EditorItems)
            {
                texts.Add(item == null ? string.Empty
                    : column.EditorDisplaySelector != null ? column.EditorDisplaySelector(item) ?? string.Empty
                    : column.EditorDisplayMemberPath != null ? GetPathValue(item, column.EditorDisplayMemberPath)?.ToString() ?? string.Empty
                    : item.ToString() ?? string.Empty);
                values.Add(item == null ? null
                    : column.EditorValueSelector != null ? column.EditorValueSelector(item)
                    : column.EditorValueMemberPath != null ? GetPathValue(item, column.EditorValueMemberPath)
                    : item);
            }
            picker.SetItems(texts, values);
        }

        // Expand the picker to popup-size below the cell so items are visible.
        // The picker needs height = VisibleItemCount * ItemHeight to display its scroll-wheel.
        float pickerHeight = picker.VisibleItemCount * picker.ItemHeight;
        picker.Bounds = new KumikoRect(
            cellBounds.X,
            cellBounds.Y,
            cellBounds.Width,
            pickerHeight);

        // Select the cell's value, or nothing when it isn't one of the items
        if (!picker.SelectValue(value))
            picker.ClearSelection();

        return picker;
    }

    private static object? GetPathValue(object item, string path) =>
        Data.KumikoAccessorRegistry.GetPath(item.GetType(), path).GetValue(item);

    private static DrawnComponent? CreateTemplateEditor(
        KumikoColumn column, object? value, KumikoRect cellBounds, char? initialCharacter, CultureInfo culture)
    {
        // Priority: EditorFactory → EditorDescriptor → renderer self-creates → text fallback.
        // Every custom path gets the same context, typing-trigger character included.
        var context = new CellEditorContext(value, cellBounds, initialCharacter, culture);

        if (column.EditorFactory != null)
            return column.EditorFactory(context);

        if (column.EditorDescriptor != null)
            return column.EditorDescriptor.CreateEditor(context);

        if (column.CustomCellRenderer is ICellEditorProvider editorProvider)
            return editorProvider.CreateEditor(context);

        // Fallback to text editor
        return CreateTextEditor(column, value, cellBounds, initialCharacter, EditTextSelectionMode.SelectAll, culture);
    }
}
