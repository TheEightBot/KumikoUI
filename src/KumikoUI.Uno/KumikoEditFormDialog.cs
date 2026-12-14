using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KumikoUI.Uno;

/// <summary>
/// The built-in edit form of the Uno grid (#364): a <see cref="ContentDialog"/> titled with the form's title, a scrolling
/// list of labeled native editors built from a <see cref="KumikoEditForm"/> (or the grid's <c>EditFormTemplate</c>), the
/// form's message, and Save (the default button: Enter saves) and Cancel (Escape cancels). Colors come from the grid's
/// <see cref="KumikoStyle"/>.
/// </summary>
internal sealed class KumikoEditFormDialog : ContentDialog
{
    private readonly KumikoEditForm _form;
    private readonly TextBlock _formError;
    private readonly Control? _firstEditor;
    private bool _saving;

    public KumikoEditFormDialog(KumikoEditForm form, KumikoStyle style, DataTemplate? template)
    {
        _form = form;
        var strings = form.DataSource.Strings;
        Title = form.Title;
        PrimaryButtonText = strings.EditFormSave;
        CloseButtonText = strings.EditFormCancel;
        DefaultButton = ContentDialogButton.Primary;
        Background = new SolidColorBrush(ToColor(style.BackgroundColor));
        Foreground = new SolidColorBrush(ToColor(style.CellTextColor));

        var panel = new StackPanel { Spacing = 12, MinWidth = 280 };
        if (template != null)
        {
            if (template.LoadContent() is FrameworkElement content)
            {
                content.DataContext = form;
                panel.Children.Add(content);
            }
        }
        else
        {
            foreach (var field in form.Fields)
            {
                panel.Children.Add(CreateFieldView(field, out var input));
                if (_firstEditor == null && !field.IsReadOnly) _firstEditor = input;
            }
        }
        _formError = new TextBlock { Foreground = new SolidColorBrush(ErrorColor), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        panel.Children.Add(_formError);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        form.PropertyChanged += OnFormPropertyChanged;
        PrimaryButtonClick += OnPrimaryButtonClick;
        Opened += (_, _) => _firstEditor?.Focus(FocusState.Programmatic);
        Closed += (_, _) =>
        {
            ClosesItself = true;
            _form.Cancel(); // Cancel, Escape, or closed from code: nothing is written
        };
    }

    /// <summary>Whether the dialog is closing (or closed) by itself, through its buttons or Escape: the grid need not hide it.</summary>
    internal bool ClosesItself { get; private set; }

    /// <summary>The form the dialog shows.</summary>
    internal KumikoEditForm Form => _form;

    /// <summary>The editor focused when the dialog opens: the first editable field's.</summary>
    internal Control? FirstEditor => _firstEditor;

    /// <summary>The panel of fields (or the template's content) and the form's message.</summary>
    internal StackPanel FieldsPanel => (StackPanel)((ScrollViewer)Content).Content;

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
        _formError.Text = _form.Error ?? string.Empty;
        _formError.Visibility = _form.Error != null ? Visibility.Visible : Visibility.Collapsed;
    }

    // The form's message can change without the Save button: the row it edits went away (#360)
    private void OnFormPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_saving || e.PropertyName != nameof(KumikoEditForm.Error)) return;
        ShowFormError();
        if (_form.Error is { } message) SaveRefused?.Invoke(this, message);
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // A refused save keeps the dialog open with the messages
        ClosesItself = true;
        if (TrySave()) return;
        ClosesItself = false;
        args.Cancel = true;
    }

    // ── Fields ──────────────────────────────────────────────────

    private static readonly Color ErrorColor = Color.FromArgb(255, 220, 50, 50);

    /// <summary>The editor and the error message of one field; the editor carries the label as its header.</summary>
    internal static FrameworkElement CreateFieldView(KumikoEditFormField field, out Control input)
    {
        var editor = CreateEditor(field);
        input = editor is DateTimeEditor dateTime ? dateTime.Date : editor;
        AutomationProperties.SetName(editor, field.Label);
        if (field.IsReadOnly && editor is not TextBox) editor.IsEnabled = false;

        var error = new TextBlock { Foreground = new SolidColorBrush(ErrorColor), FontSize = 12, Visibility = Visibility.Collapsed };
        field.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(KumikoEditFormField.Error)) return;
            error.Text = field.Error ?? string.Empty;
            error.Visibility = field.HasError ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetHelpText(editor, field.Error ?? string.Empty);
        };
        var view = new StackPanel { Spacing = 4 };
        view.Children.Add(editor);
        view.Children.Add(error);
        return view;
    }

    private static Control CreateEditor(KumikoEditFormField field)
    {
        switch (field.Kind)
        {
            case KumikoEditFormFieldKind.Boolean:
            {
                var check = new CheckBox { Content = field.Label, IsThreeState = field.IsThreeState, IsChecked = field.Value as bool? };
                if (!field.IsThreeState) check.IsChecked = field.Value is true;
                void Sync(object sender, RoutedEventArgs e) => field.Value = field.IsThreeState ? check.IsChecked : check.IsChecked == true;
                check.Checked += Sync;
                check.Unchecked += Sync;
                check.Indeterminate += Sync;
                return check;
            }
            case KumikoEditFormFieldKind.Date:
            {
                var picker = CreateDatePicker(field);
                picker.DateChanged += (_, e) => field.Value = FromPickerDate(e.NewDate);
                return picker;
            }
            case KumikoEditFormFieldKind.DateTime:
            {
                // A date and time: the date picker carries the label, the time picker sits beside it
                var date = CreateDatePicker(field);
                var time = new TimePicker
                {
                    SelectedTime = (field.Value as DateTime?)?.TimeOfDay,
                    ClockIdentifier = ClockFor(field.Use24HourTime),
                    IsEnabled = !field.IsReadOnly,
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                AutomationProperties.SetName(time, field.Label);
                date.DateChanged += (_, e) => field.Value = FromPickerDate(e.NewDate) + (time.SelectedTime ?? TimeSpan.Zero);
                time.SelectedTimeChanged += (_, e) => field.Value = (FromPickerDate(date.Date) ?? DateTime.Today) + (e.NewTime ?? TimeSpan.Zero);
                return new DateTimeEditor(date, time);
            }
            case KumikoEditFormFieldKind.Time:
            {
                var time = new TimePicker
                {
                    Header = field.Label,
                    SelectedTime = field.Value as TimeSpan?,
                    ClockIdentifier = ClockFor(field.Use24HourTime),
                };
                time.SelectedTimeChanged += (_, e) => field.Value = e.NewTime;
                return time;
            }
            case KumikoEditFormFieldKind.Choice:
            {
                var items = new List<string>(field.Choices.Count);
                foreach (var choice in field.Choices) items.Add(choice.Label);
                var combo = new ComboBox { Header = field.Label, ItemsSource = items, SelectedIndex = field.SelectedChoiceIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
                combo.SelectionChanged += (_, _) => field.SelectedChoiceIndex = combo.SelectedIndex;
                return combo;
            }
            default:
            {
                var box = new TextBox
                {
                    Header = field.Label,
                    Text = field.Text,
                    IsReadOnly = field.IsReadOnly,
                    IsSpellCheckEnabled = false,
                };
                if (field.Kind == KumikoEditFormFieldKind.Numeric)
                    box.InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };
                box.TextChanged += (_, _) => field.Text = box.Text;
                return box;
            }
        }
    }

    private static CalendarDatePicker CreateDatePicker(KumikoEditFormField field)
    {
        var picker = new CalendarDatePicker
        {
            Header = field.Label,
            Date = ToPickerDate(field.Value as DateTime?),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        if (ToPickerDate(field.MinDate) is { } min) picker.MinDate = min;
        if (ToPickerDate(field.MaxDate) is { } max) picker.MaxDate = max;
        return picker;
    }

    /// <summary>A field's date as a <see cref="CalendarDatePicker"/> date: the same calendar day, in local time.</summary>
    internal static DateTimeOffset? ToPickerDate(DateTime? date) =>
        date is { } d ? new DateTimeOffset(DateTime.SpecifyKind(d.Date, DateTimeKind.Unspecified)) : null;

    /// <summary>A <see cref="CalendarDatePicker"/> date as a field's date: the calendar day, without a time.</summary>
    internal static DateTime? FromPickerDate(DateTimeOffset? date) => date?.DateTime.Date;

    /// <summary>The <see cref="TimePicker.ClockIdentifier"/> for a 24-hour or a 12-hour clock.</summary>
    internal static string ClockFor(bool use24HourTime) => use24HourTime ? "24HourClock" : "12HourClock";

    /// <summary>A date picker and a time picker side by side; the date picker takes the focus.</summary>
    private sealed class DateTimeEditor : ContentControl
    {
        public DateTimeEditor(CalendarDatePicker date, TimePicker time)
        {
            Date = date;
            IsTabStop = false;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(date);
            row.Children.Add(time);
            Content = row;
        }

        public CalendarDatePicker Date { get; }
    }

    internal static Color ToColor(KumikoColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
