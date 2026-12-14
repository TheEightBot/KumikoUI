using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Form edit mode (#364): <see cref="EditMode"/> turns the edit triggers into a form for the row's record,
/// <see cref="ShowEditForm"/> and <see cref="ShowNewItemForm"/> open one from code, <see cref="EditFormTemplate"/> replaces
/// the built-in fields, and <see cref="EditFormOpening"/> lets an app show its own UI. The form model and its rules live
/// in Core (<see cref="KumikoEditForm"/>); this file is the bindable surface and the modal page.
/// </summary>
public partial class KumikoDataGrid
{
    private KumikoEditForm? _activeEditForm;
    private KumikoEditFormPage? _activeEditFormPage;

    /// <summary>Opens the form when an edit trigger fires in form mode.</summary>
    private void InitializeEditForm() => _editSession.EditFormRequested += OnEditFormRequested;

    /// <summary>
    /// Shows the built-in form page. Replaced by tests; by default it pushes the page modally with the grid's
    /// <see cref="NavigableElement.Navigation"/>.
    /// </summary>
    internal Func<Page, Task>? PresentEditFormPage { get; set; }

    /// <summary>Closes the built-in form page. Replaced by tests; by default it pops the modal page.</summary>
    internal Func<Page, Task>? DismissEditFormPage { get; set; }

    private Task PushEditFormPage(Page page) => Navigation.PushModalAsync(page);

    private Task PopEditFormPage(Page page)
    {
        var stack = Navigation.ModalStack;
        return stack.Count > 0 && ReferenceEquals(stack[^1], page) ? Navigation.PopModalAsync() : Task.CompletedTask;
    }

    // ── EditMode ──

    /// <summary>Identifies the <see cref="EditMode"/> bindable property.</summary>
    public static readonly BindableProperty EditModeProperty = BindableProperty.Create(
        nameof(EditMode), typeof(KumikoEditMode), typeof(KumikoDataGrid), KumikoEditMode.InCell,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._editSession.EditMode = (KumikoEditMode)n);

    /// <summary>
    /// How an edit trigger (a double tap, Enter, F2, typing, the row menu's Edit) edits: in the cell
    /// (<see cref="KumikoEditMode.InCell"/>, the default), or in a form for the current row's record
    /// (<see cref="KumikoEditMode.Form"/>), shown like <see cref="ShowEditForm"/>. Boolean cells still toggle in place, and
    /// a trigger on a read-only column opens nothing. <see cref="ShowEditForm"/> and <see cref="ShowNewItemForm"/> work in
    /// either mode.
    /// </summary>
    public KumikoEditMode EditMode
    {
        get => (KumikoEditMode)GetValue(EditModeProperty);
        set => SetValue(EditModeProperty, value);
    }

    // ── EditFormTemplate ──

    /// <summary>Identifies the <see cref="EditFormTemplate"/> bindable property.</summary>
    public static readonly BindableProperty EditFormTemplateProperty = BindableProperty.Create(
        nameof(EditFormTemplate), typeof(DataTemplate), typeof(KumikoDataGrid));

    /// <summary>
    /// The content of the built-in form page in place of its generated fields, or null for the generated fields. Its
    /// <c>BindingContext</c> is the <see cref="KumikoEditForm"/>: bind to <c>Fields</c>, to a field by property name
    /// (<c>{Binding [Name].Text}</c>), and to <c>SaveCommand</c> and <c>CancelCommand</c>. The page keeps its title, the
    /// form's message and its Cancel and Save buttons. A <see cref="DataTemplateSelector"/> is asked with the form.
    /// </summary>
    public DataTemplate? EditFormTemplate
    {
        get => (DataTemplate?)GetValue(EditFormTemplateProperty);
        set => SetValue(EditFormTemplateProperty, value);
    }

    // ── Events ──

    /// <summary>
    /// Raised before a form is shown, by an edit trigger in form mode, <see cref="ShowEditForm"/> or
    /// <see cref="ShowNewItemForm"/>. Set <see cref="KumikoEditFormOpeningEventArgs.Cancel"/> to show nothing, or
    /// <see cref="KumikoEditFormOpeningEventArgs.Handled"/> to show your own UI for
    /// <see cref="KumikoEditFormOpeningEventArgs.Form"/> (a side panel, a Shell route): it commits or cancels the form,
    /// and <see cref="EditFormClosed"/> follows.
    /// </summary>
    public event EventHandler<KumikoEditFormOpeningEventArgs>? EditFormOpening;

    /// <summary>
    /// Raised when the form closes, saved (<see cref="KumikoEditFormClosedEventArgs.Committed"/>) or canceled. Saved
    /// values have already raised <see cref="CellValueChanged"/>, once per changed field.
    /// </summary>
    public event EventHandler<KumikoEditFormClosedEventArgs>? EditFormClosed;

    /// <summary>The form that is open, or null.</summary>
    public KumikoEditForm? ActiveEditForm => _activeEditForm;

    // ── Showing a form ──

    /// <summary>
    /// Opens a form that edits <paramref name="item"/>, in either <see cref="EditMode"/>: an open cell edit is committed
    /// first, <see cref="EditFormOpening"/> is raised, and unless a handler cancels or handles it the built-in form page
    /// is pushed modally with the grid's <c>Navigation</c>, so the grid must be in a page of a window. Save writes every
    /// changed field as one change; Cancel writes nothing.
    /// </summary>
    /// <param name="item">The record to edit, normally an item of <c>ItemsSource</c>.</param>
    /// <returns>Whether a form opened: false in a read-only grid, while another form is open, when the open cell edit
    /// was refused, or when <see cref="EditFormOpening"/> canceled it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public bool ShowEditForm(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ShowForm(item, isNewItem: false);
    }

    /// <summary>
    /// Opens a form that adds <paramref name="newItem"/>, like <see cref="ShowEditForm"/>: the item starts with the values
    /// you gave it, and is added to the end of <c>ItemsSource</c> only when the form saves. <c>ItemsSource</c> must be a
    /// writable, resizable list (an <c>ObservableCollection</c>); otherwise the form reports that the record cannot be
    /// added.
    /// </summary>
    /// <param name="newItem">The new record, not yet in <c>ItemsSource</c>.</param>
    /// <returns>Whether a form opened (see <see cref="ShowEditForm"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="newItem"/> is null.</exception>
    public bool ShowNewItemForm(object newItem)
    {
        ArgumentNullException.ThrowIfNull(newItem);
        return ShowForm(newItem, isNewItem: true);
    }

    private void OnEditFormRequested(object? sender, KumikoEditFormRequestedEventArgs e) => ShowForm(e.Item, isNewItem: false);

    private bool ShowForm(object item, bool isNewItem)
    {
        if (_activeEditForm != null || IsReadOnly) return false;
        if (_editSession.IsEditing && !_editSession.CommitEdit(_dataSource)) return false;
        if (!_editSession.CommitRowEdit(_dataSource)) return false; // the form is a row edit of its own (#351)

        var form = _editSession.CreateEditForm(_dataSource, item, isNewItem);
        var args = new KumikoEditFormOpeningEventArgs(form);
        EditFormOpening?.Invoke(this, args);
        if (args.Cancel)
        {
            form.Cancel();
            return false;
        }

        _activeEditForm = form;
        form.Closed += OnEditFormClosed;
        if (args.Handled) return true;

        var page = new KumikoEditFormPage(form, _style, EditFormTemplate);
        page.SaveRefused += (_, message) => Announce(message);
        _activeEditFormPage = page;
        _ = PresentFormPageAsync(page);
        return true;
    }

    private async Task PresentFormPageAsync(KumikoEditFormPage page)
    {
        try
        {
            await (PresentEditFormPage ?? PushEditFormPage)(page);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NullReferenceException)
        {
            // No navigation host (the grid is not in a page of a window): nothing to show the form in
            page.Form.Cancel();
        }
    }

    private void OnEditFormClosed(object? sender, KumikoEditFormClosedEventArgs e)
    {
        e.Form.Closed -= OnEditFormClosed;
        if (ReferenceEquals(_activeEditForm, e.Form)) _activeEditForm = null;
        if (_activeEditFormPage is { } page && ReferenceEquals(page.Form, e.Form))
        {
            _activeEditFormPage = null;
            _ = DismissFormPageAsync(page);
        }
        InvalidateSurface();
        EditFormClosed?.Invoke(this, e);
        if (e.Committed) Announce(_dataSource.Strings.AnnounceEditFormSaved);
        Focus(); // back to the grid
    }

    private async Task DismissFormPageAsync(Page page)
    {
        try
        {
            await (DismissEditFormPage ?? PopEditFormPage)(page);
        }
        catch (InvalidOperationException)
        {
            // The page is already gone
        }
    }
}
