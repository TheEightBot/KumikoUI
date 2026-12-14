using System.Windows.Input;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The new-item row (#348): <see cref="NewRowPosition"/> shows a row that adds an item in place. The flow lives in Core
/// (<see cref="EditSession.BeginAddNew"/>); this file is the dependency-property surface.
/// </summary>
public partial class KumikoDataGrid
{
    private void InitializeNewRow() =>
        _editSession.NewItemCommitted += (_, e) => KumikoCommands.TryExecute(NewItemCommittedCommand, e);

    /// <summary>Identifies the <see cref="NewRowPosition"/> dependency property.</summary>
    public static readonly DependencyProperty NewRowPositionProperty =
        DependencyProperty.Register(
            nameof(NewRowPosition), typeof(KumikoNewRowPosition), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoNewRowPosition.None, (d, e) =>
                ((KumikoDataGrid)d)._dataSource.NewRowPosition = (KumikoNewRowPosition)e.NewValue));

    /// <summary>
    /// Where the grid shows a row that adds an item in place: nowhere (the default), fixed above the first row, or
    /// after the last one. A tap, Enter or typing on it starts an item (see <see cref="AddingNewItem"/>), whose
    /// cells are edited in the row; it is added to the end of <c>ItemsSource</c> when the row commits and never
    /// before. The row is hidden while nothing can be added: a read-only grid, or an <c>ItemsSource</c> that is not
    /// a writable, resizable list. See <see cref="KumikoSource.NewRowPosition"/>.
    /// </summary>
    public KumikoNewRowPosition NewRowPosition
    {
        get => (KumikoNewRowPosition)GetValue(NewRowPositionProperty);
        set => SetValue(NewRowPositionProperty, value);
    }

    /// <summary>
    /// Raised when an item is about to be added in the new-item row: supply it, with its initial values, or cancel. Without a
    /// handler the grid uses the parameterless constructor of the collection's item type. It re-surfaces
    /// <see cref="EditSession.AddingNewItem"/>.
    /// </summary>
    public event EventHandler<KumikoAddingNewItemEventArgs>? AddingNewItem
    {
        add => _editSession.AddingNewItem += value;
        remove => _editSession.AddingNewItem -= value;
    }

    /// <summary>
    /// Raised after an item was added to <c>ItemsSource</c> by the new-item row or by a form for a new record
    /// (<see cref="ShowNewItemForm"/>): the place to store it. It re-surfaces <see cref="EditSession.NewItemCommitted"/>.
    /// </summary>
    public event EventHandler<KumikoNewItemCommittedEventArgs>? NewItemCommitted
    {
        add => _editSession.NewItemCommitted += value;
        remove => _editSession.NewItemCommitted -= value;
    }

    /// <summary>Identifies the <see cref="NewItemCommittedCommand"/> dependency property.</summary>
    public static readonly DependencyProperty NewItemCommittedCommandProperty =
        DependencyProperty.Register(
            nameof(NewItemCommittedCommand), typeof(ICommand), typeof(KumikoDataGrid),
            new PropertyMetadata(null));

    /// <summary>
    /// Executed, with the <see cref="KumikoNewItemCommittedEventArgs"/> as its parameter, when <see
    /// cref="NewItemCommitted"/> is raised. Skipped when its <c>CanExecute</c> says no.
    /// </summary>
    public ICommand? NewItemCommittedCommand
    {
        get => (ICommand?)GetValue(NewItemCommittedCommandProperty);
        set => SetValue(NewItemCommittedCommandProperty, value);
    }

    /// <summary>
    /// Starts adding an item in the new-item row, as a tap on it does: the row scrolls into view and the editor of its first
    /// editable column opens. <see cref="CommitRowEdit"/> adds the item and <see cref="CancelRowEdit"/> drops it. In
    /// <see cref="KumikoEditMode.Form"/> mode a form opens instead.
    /// </summary>
    /// <returns>Whether an item is being added in the row now: false when <see cref="NewRowPosition"/> is
    /// <see cref="KumikoNewRowPosition.None"/>, the row is hidden, an open edit was refused, <see cref="AddingNewItem"/>
    /// canceled or supplied no item, or a form opened.</returns>
    public bool BeginAddNew()
    {
        bool started = _inputController.BeginAddNew(_scroll, _selection, _style, _dataSource);
        Invalidate();
        return started;
    }
}
