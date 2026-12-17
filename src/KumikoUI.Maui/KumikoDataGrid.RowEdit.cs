using System.Windows.Input;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Row edits (#351): <see cref="EditCommitUnit"/> keeps or discards the edited cells of a row together, with
/// <see cref="RowValidating"/> for rules over several cells. The flow lives in Core
/// (<see cref="EditSession.EditCommitUnit"/>); this file is the bindable surface.
/// </summary>
public partial class KumikoDataGrid
{
    private void InitializeRowEdit() =>
        _editSession.RowEditEnded += (_, e) => KumikoCommands.TryExecute(RowEditEndedCommand, e);

    /// <summary>Identifies the <see cref="EditCommitUnit"/> bindable property.</summary>
    public static readonly BindableProperty EditCommitUnitProperty = BindableProperty.Create(
        nameof(EditCommitUnit), typeof(KumikoEditCommitUnit), typeof(KumikoDataGrid), KumikoEditCommitUnit.Cell,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._editSession.EditCommitUnit = (KumikoEditCommitUnit)n);

    /// <summary>
    /// Whether every cell commits on its own (<see cref="KumikoEditCommitUnit.Cell"/>, the default) or the edited
    /// cells of a row are kept or discarded together (<see cref="KumikoEditCommitUnit.Row"/>): leaving the row commits
    /// it after <see cref="RowValidating"/>, Ctrl/Cmd+Enter commits it in place, and Escape takes all its changes
    /// back. Items that implement <see cref="System.ComponentModel.IEditableObject"/> get one <c>BeginEdit</c> and
    /// one <c>EndEdit</c> or <c>CancelEdit</c> per row. See <see cref="EditSession.EditCommitUnit"/>.
    /// </summary>
    public KumikoEditCommitUnit EditCommitUnit
    {
        get => (KumikoEditCommitUnit)GetValue(EditCommitUnitProperty);
        set => SetValue(EditCommitUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="CommitRowEditOnFocusLoss"/> bindable property.</summary>
    public static readonly BindableProperty CommitRowEditOnFocusLossProperty = BindableProperty.Create(
        nameof(CommitRowEditOnFocusLoss), typeof(bool), typeof(KumikoDataGrid), true);

    /// <summary>
    /// Whether an open row edit commits when the keyboard focus leaves the grid (on Windows and Android; iOS and Mac Catalyst report no focus change to the grid). A refused row stays in
    /// edit. Used in <see cref="KumikoEditCommitUnit.Row"/> and, in either mode, for an item being added
    /// (<see cref="NewRowPosition"/>). Default: true.
    /// </summary>
    public bool CommitRowEditOnFocusLoss
    {
        get => (bool)GetValue(CommitRowEditOnFocusLossProperty);
        set => SetValue(CommitRowEditOnFocusLossProperty, value);
    }

    /// <summary>
    /// Raised before a row edit commits (and before an edit form saves), with the new values in the item. Set
    /// <see cref="KumikoRowValidatingEventArgs.Result"/> to an error to keep the row in edit. It re-surfaces
    /// <see cref="EditSession.RowValidating"/>.
    /// </summary>
    public event EventHandler<KumikoRowValidatingEventArgs>? RowValidating
    {
        add => _editSession.RowValidating += value;
        remove => _editSession.RowValidating -= value;
    }

    /// <summary>
    /// Raised after a row edit was committed or canceled (and after an edit form saved): the place to save the record. It
    /// re-surfaces <see cref="EditSession.RowEditEnded"/>.
    /// </summary>
    public event EventHandler<KumikoRowEditEndedEventArgs>? RowEditEnded
    {
        add => _editSession.RowEditEnded += value;
        remove => _editSession.RowEditEnded -= value;
    }

    /// <summary>Identifies the <see cref="RowEditEndedCommand"/> bindable property.</summary>
    public static readonly BindableProperty RowEditEndedCommandProperty = BindableProperty.Create(
        nameof(RowEditEndedCommand), typeof(ICommand), typeof(KumikoDataGrid));

    /// <summary>
    /// Executed, with the <see cref="KumikoRowEditEndedEventArgs"/> as its parameter, when <see
    /// cref="RowEditEnded"/> is raised. Skipped when its <c>CanExecute</c> says no.
    /// </summary>
    public ICommand? RowEditEndedCommand
    {
        get => (ICommand?)GetValue(RowEditEndedCommandProperty);
        set => SetValue(RowEditEndedCommandProperty, value);
    }

    /// <summary>
    /// Commits the open cell edit and the open row edit (<see cref="EditSession.CommitRowEdit"/>). Returns false when the
    /// cell or the row was refused; true when no row edit is open afterwards.
    /// </summary>
    public bool CommitRowEdit()
    {
        bool committed = _editSession.CommitRowEdit(_dataSource);
        _selection.IsEditing = _editSession.IsEditing;
        InvalidateSurface();
        return committed;
    }

    /// <summary>Takes back every change of the open row edit (<see cref="EditSession.CancelRowEdit"/>).</summary>
    public void CancelRowEdit()
    {
        _editSession.CancelRowEdit(_dataSource);
        _selection.IsEditing = _editSession.IsEditing;
        InvalidateSurface();
    }

    /// <summary>The keyboard focus left the grid.</summary>
    internal void OnKeyboardFocusLeft()
    {
        if (!CommitRowEditOnFocusLoss) return;
        if (_editSession.IsNewItemPending) // the new-item row (#348), in either mode: an untouched item is dropped
        {
            _editSession.LeaveRow();
            _selection.IsEditing = _editSession.IsEditing;
        }
        else if (EditCommitUnit == KumikoEditCommitUnit.Row)
        {
            CommitRowEdit();
        }
    }
}
