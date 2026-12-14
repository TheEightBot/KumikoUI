using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KumikoUI.Uno;

/// <summary>
/// Form edit mode (#364): <see cref="EditMode"/> turns the edit triggers into a form for the row's record,
/// <see cref="ShowEditForm"/> and <see cref="ShowNewItemForm"/> open one from code, <see cref="EditFormTemplate"/> replaces
/// the built-in fields, and <see cref="EditFormOpening"/> lets an app show its own UI. The form model and its rules live
/// in Core (<see cref="KumikoEditForm"/>); this file is the dependency-property surface and the dialog.
/// </summary>
public partial class KumikoDataGrid
{
    private KumikoEditForm? _activeEditForm;
    private KumikoEditFormDialog? _activeEditFormDialog;

    /// <summary>Opens the form when an edit trigger fires in form mode.</summary>
    private void InitializeEditForm() => _editSession.EditFormRequested += OnEditFormRequested;

    /// <summary>
    /// Shows the built-in form dialog. Replaced by tests; by default it shows the dialog in the grid's
    /// <see cref="UIElement.XamlRoot"/>.
    /// </summary>
    internal Func<ContentDialog, Task>? PresentEditFormDialog { get; set; }

    /// <summary>Closes the built-in form dialog. Replaced by tests; by default it hides the dialog.</summary>
    internal Action<ContentDialog>? DismissEditFormDialog { get; set; }

    private async Task ShowEditFormDialogAsync(ContentDialog dialog)
    {
        dialog.XamlRoot = XamlRoot;
        await dialog.ShowAsync();
    }

    // ── EditMode ──

    /// <summary>Identifies the <see cref="EditMode"/> dependency property.</summary>
    public static readonly DependencyProperty EditModeProperty =
        DependencyProperty.Register(
            nameof(EditMode), typeof(KumikoEditMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoEditMode.InCell, (d, e) => ((KumikoDataGrid)d)._editSession.EditMode = (KumikoEditMode)e.NewValue));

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

    /// <summary>Identifies the <see cref="EditFormTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty EditFormTemplateProperty =
        DependencyProperty.Register(
            nameof(EditFormTemplate), typeof(DataTemplate), typeof(KumikoDataGrid), new PropertyMetadata(null));

    /// <summary>
    /// The content of the built-in form dialog in place of its generated fields, or null for the generated fields. Its
    /// <c>DataContext</c> is the <see cref="KumikoEditForm"/>: bind to <c>Fields</c> (<c>{Binding Fields[0].Text,
    /// Mode=TwoWay}</c>), and to <c>SaveCommand</c> and <c>CancelCommand</c>. The dialog keeps its title, the form's
    /// message and its Save and Cancel buttons.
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
    /// <see cref="KumikoEditFormOpeningEventArgs.Form"/> (a side panel, a page): it commits or cancels the form, and
    /// <see cref="EditFormClosed"/> follows.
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
    /// first, <see cref="EditFormOpening"/> is raised, and unless a handler cancels or handles it the built-in form is
    /// shown as a <see cref="ContentDialog"/> in the grid's <see cref="UIElement.XamlRoot"/>, so the grid must be loaded.
    /// Save writes every changed field as one change; Cancel writes nothing.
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

        var dialog = new KumikoEditFormDialog(form, _style, EditFormTemplate);
        dialog.SaveRefused += (_, message) => Announce(message, important: true);
        _activeEditFormDialog = dialog;
        _ = PresentFormDialogAsync(dialog);
        return true;
    }

    private async Task PresentFormDialogAsync(KumikoEditFormDialog dialog)
    {
        try
        {
            await (PresentEditFormDialog ?? ShowEditFormDialogAsync)(dialog);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            // No XamlRoot (the grid is not loaded) or another dialog is open: nothing to show the form in
            dialog.Form.Cancel();
        }
    }

    private void OnEditFormClosed(object? sender, KumikoEditFormClosedEventArgs e)
    {
        e.Form.Closed -= OnEditFormClosed;
        if (ReferenceEquals(_activeEditForm, e.Form)) _activeEditForm = null;
        if (_activeEditFormDialog is { } dialog && ReferenceEquals(dialog.Form, e.Form))
        {
            _activeEditFormDialog = null;
            // Saved from the template (SaveCommand) or canceled from code: the dialog is still showing
            if (!dialog.ClosesItself) (DismissEditFormDialog ?? (d => d.Hide()))(dialog);
        }
        Invalidate();
        EditFormClosed?.Invoke(this, e);
        if (e.Committed) Announce(_dataSource.Strings.AnnounceEditFormSaved, important: true);
        Focus(FocusState.Programmatic); // back to the grid
    }
}
