using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// The built-in edit form of the MAUI grid (#364): a modal page with a title, a scrolling list of labeled native editors
/// built from a <see cref="KumikoEditForm"/> (or the grid's <c>EditFormTemplate</c>), the form's message, and Cancel and
/// Save. Colors come from the grid's <see cref="KumikoStyle"/>. Return in a text field saves; the Android back button cancels.
/// </summary>
internal sealed class KumikoEditFormPage : ContentPage
{
    private readonly KumikoEditForm _form;
    private readonly Label _formError;
    private readonly View? _firstEditor;
    private bool _saving;

    public KumikoEditFormPage(KumikoEditForm form, KumikoStyle style, DataTemplate? template)
    {
        _form = form;
        var strings = form.DataSource.Strings;
        var text = ToColor(style.CellTextColor);
        Title = form.Title;
        BackgroundColor = ToColor(style.BackgroundColor);

        var title = new Label { Text = form.Title, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = text };
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);

        View body;
        if (template != null)
        {
            if (template is DataTemplateSelector selector) template = selector.SelectTemplate(form, this);
            body = template.CreateContent() as View ?? new ContentView();
            body.BindingContext = form;
        }
        else
        {
            var fields = new VerticalStackLayout { Spacing = 12 };
            foreach (var field in form.Fields)
            {
                var editor = CreateFieldView(field, style, strings, out var input);
                if (_firstEditor == null && !field.IsReadOnly) _firstEditor = input;
                fields.Add(editor);
            }
            body = fields;
        }

        _formError = new Label { TextColor = ErrorColor, IsVisible = false };
        Cancel = new Button { Text = strings.EditFormCancel };
        Save = new Button
        {
            Text = strings.EditFormSave,
            BackgroundColor = ToColor(style.AccentColor),
            TextColor = Colors.White,
        };
        Cancel.Clicked += (_, _) => _form.Cancel();
        Save.Clicked += (_, _) => TrySave();
        var buttons = new HorizontalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.End, Children = { Cancel, Save } };

        var layout = new Grid
        {
            Padding = new Thickness(16),
            RowSpacing = 12,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
        };
        layout.Add(title, 0, 0);
        layout.Add(new ScrollView { Content = body }, 0, 1);
        layout.Add(_formError, 0, 2);
        layout.Add(buttons, 0, 3);
        Content = layout;
        WireEnterToSave();
        form.PropertyChanged += OnFormPropertyChanged;
    }

    /// <summary>The Save button.</summary>
    internal Button Save { get; }

    /// <summary>The Cancel button.</summary>
    internal Button Cancel { get; }

    /// <summary>The editor focused when the page appears: the first editable field's.</summary>
    internal View? FirstEditor => _firstEditor;

    /// <summary>The form the page shows.</summary>
    internal KumikoEditForm Form => _form;

    /// <summary>Raised after a save attempt that was refused, with the message to announce.</summary>
    internal event EventHandler<string>? SaveRefused;

    /// <summary>Commits the form; a refusal shows the messages and is reported through <see cref="SaveRefused"/>.</summary>
    internal bool TrySave()
    {
        _saving = true;
        try
        {
            if (_form.TryCommit(out var invalid)) return true;
            ShowFormError();
            var message = _form.DescribeRefusal(invalid);
            if (message != null) SaveRefused?.Invoke(this, message);
            return false;
        }
        finally
        {
            _saving = false;
        }
    }

    private void ShowFormError()
    {
        _formError.Text = _form.Error;
        _formError.IsVisible = _form.Error != null;
    }

    // The form's message can change without the Save button: the row it edits went away (#360)
    private void OnFormPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_saving || e.PropertyName != nameof(KumikoEditForm.Error)) return;
        ShowFormError();
        if (_form.Error is { } message) SaveRefused?.Invoke(this, message);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _firstEditor?.Focus();
    }

    protected override bool OnBackButtonPressed()
    {
        _form.Cancel(); // the grid closes the page
        return true;
    }

    // ── Fields ──────────────────────────────────────────────────

    private static readonly Color ErrorColor = Color.FromRgb(220, 50, 50);

    /// <summary>The label, the editor and the error message of one field.</summary>
    internal static View CreateFieldView(KumikoEditFormField field, KumikoStyle style, KumikoStrings strings, out View input)
    {
        var text = ToColor(style.CellTextColor);
        var label = new Label { Text = field.Label, TextColor = text, FontAttributes = FontAttributes.Bold };
        var editor = input = CreateEditor(field, text, strings);
        editor.IsEnabled = !field.IsReadOnly || editor is Entry;
        SemanticProperties.SetDescription(editor, field.Label);
        AutomationProperties.SetIsInAccessibleTree(label, false); // the editor carries the label

        var error = new Label { TextColor = ErrorColor, FontSize = 12, IsVisible = false };
        field.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(KumikoEditFormField.Error)) return;
            error.Text = field.Error;
            error.IsVisible = field.HasError;
            SemanticProperties.SetHint(editor, field.Error ?? string.Empty);
        };
        return new VerticalStackLayout { Spacing = 4, Children = { label, editor, error } };
    }

    private static View CreateEditor(KumikoEditFormField field, Color text, KumikoStrings strings)
    {
        switch (field.Kind)
        {
            case KumikoEditFormFieldKind.Boolean when !field.IsThreeState:
            {
                var check = new CheckBox { IsChecked = field.Value is true, HorizontalOptions = LayoutOptions.Start };
                check.CheckedChanged += (_, e) => field.Value = e.Value;
                return check;
            }
            case KumikoEditFormFieldKind.Boolean:
            {
                // A three-state check box: none, checked, unchecked
                var picker = new Picker { TextColor = text, ItemsSource = new[] { strings.EditFormNoValue, strings.EditFormChecked, strings.EditFormUnchecked } };
                picker.SelectedIndex = field.Value switch { true => 1, false => 2, _ => 0 };
                picker.SelectedIndexChanged += (_, _) => field.Value = picker.SelectedIndex switch { 1 => true, 2 => false, _ => null };
                return picker;
            }
            case KumikoEditFormFieldKind.Date:
                return CreateDatePicker(field, text, (date, _) => field.Value = date);
            case KumikoEditFormFieldKind.DateTime:
            {
                var time = new TimePicker { TextColor = text, Time = (field.Value as DateTime?)?.TimeOfDay ?? TimeSpan.Zero, Format = field.Use24HourTime ? "HH:mm" : "t" };
                var date = CreateDatePicker(field, text, (d, _) => field.Value = d?.Date + (time.Time ?? TimeSpan.Zero));
                time.TimeSelected += (_, e) => field.Value = (date.Date ?? DateTime.Today).Date + (e.NewTime ?? TimeSpan.Zero);
                SemanticProperties.SetDescription(time, field.Label);
                time.IsEnabled = !field.IsReadOnly;
                return new HorizontalStackLayout { Spacing = 8, Children = { date, time } };
            }
            case KumikoEditFormFieldKind.Time:
            {
                var time = new TimePicker { TextColor = text, Time = field.Value as TimeSpan?, Format = field.Use24HourTime ? "HH:mm" : "t" };
                time.TimeSelected += (_, e) => field.Value = e.NewTime;
                return time;
            }
            case KumikoEditFormFieldKind.Choice:
            {
                var items = new List<string>(field.Choices.Count);
                foreach (var choice in field.Choices) items.Add(choice.Label);
                var picker = new Picker { TextColor = text, ItemsSource = items, SelectedIndex = field.SelectedChoiceIndex };
                picker.SelectedIndexChanged += (_, _) => field.SelectedChoiceIndex = picker.SelectedIndex;
                return picker;
            }
            default:
            {
                var entry = new Entry
                {
                    Text = field.Text,
                    TextColor = text,
                    IsReadOnly = field.IsReadOnly,
                    Keyboard = field.Kind == KumikoEditFormFieldKind.Numeric ? Keyboard.Numeric : Keyboard.Default,
                    ReturnType = ReturnType.Done,
                };
                entry.TextChanged += (_, e) => field.Text = e.NewTextValue ?? string.Empty;
                return entry;
            }
        }
    }

    private static DatePicker CreateDatePicker(KumikoEditFormField field, Color text, Action<DateTime?, DatePicker> selected)
    {
        var picker = new DatePicker { TextColor = text, Date = field.Value as DateTime? };
        if (field.MinDate is { } min) picker.MinimumDate = min;
        if (field.MaxDate is { } max) picker.MaximumDate = max;
        picker.DateSelected += (_, e) => selected(e.NewDate, picker);
        return picker;
    }

    /// <summary>The page's Entries, so Enter (Return) in any of them saves.</summary>
    private void WireEnterToSave()
    {
        foreach (var entry in Descendants<Entry>(Content))
            entry.Completed += (_, _) => TrySave();
    }

    internal static IEnumerable<T> Descendants<T>(IView? root) where T : class
    {
        if (root is T match) yield return match;
        switch (root)
        {
            case Layout layout:
                foreach (var child in layout.Children)
                    foreach (var found in Descendants<T>(child)) yield return found;
                break;
            case ScrollView scroll:
                foreach (var found in Descendants<T>(scroll.Content)) yield return found;
                break;
            case ContentView content:
                foreach (var found in Descendants<T>(content.Content)) yield return found;
                break;
        }
    }

    internal static Color ToColor(KumikoColor color) => Color.FromRgba(color.R, color.G, color.B, color.A);
}
