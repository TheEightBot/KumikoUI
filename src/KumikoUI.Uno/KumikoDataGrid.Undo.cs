using System.Windows.Input;
using KumikoUI.Core.Editing;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Undo and redo of committed edits (#363): the dependency-property surface of <see cref="KumikoUndoStack"/>.
/// </summary>
public partial class KumikoDataGrid
{
    private void InitializeUndo() => _editSession.UndoStack.StateChanged += (_, _) =>
    {
        SetValue(CanUndoProperty, _editSession.UndoStack.CanUndo);
        SetValue(CanRedoProperty, _editSession.UndoStack.CanRedo);
    };

    /// <summary>Identifies the <see cref="IsUndoEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsUndoEnabledProperty =
        DependencyProperty.Register(
            nameof(IsUndoEnabled), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(false, (d, e) =>
                ((KumikoDataGrid)d)._editSession.UndoStack.IsEnabled = (bool)e.NewValue));

    /// <summary>
    /// Whether committed cell edits can be undone: with Ctrl/Cmd+Z, redone with Ctrl/Cmd+Y or Ctrl/Cmd+Shift+Z, and
    /// with <see cref="Undo"/>, <see cref="Redo"/> and their commands. Turning it off clears the history. The
    /// history is <see cref="EditSession.UndoStack"/>, which also groups several edits into one step and records
    /// changes the app made. Default: false.
    /// </summary>
    public bool IsUndoEnabled
    {
        get => (bool)GetValue(IsUndoEnabledProperty);
        set => SetValue(IsUndoEnabledProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxUndoDepth"/> dependency property.</summary>
    public static readonly DependencyProperty MaxUndoDepthProperty =
        DependencyProperty.Register(
            nameof(MaxUndoDepth), typeof(int), typeof(KumikoDataGrid),
            new PropertyMetadata(100, (d, e) =>
                ((KumikoDataGrid)d)._editSession.UndoStack.MaxDepth = (int)e.NewValue));

    /// <summary>
    /// The number of undo steps kept (<see cref="KumikoUndoStack.MaxDepth"/>); at least 1. Default: 100.
    /// </summary>
    public int MaxUndoDepth
    {
        get => (int)GetValue(MaxUndoDepthProperty);
        set => SetValue(MaxUndoDepthProperty, value);
    }

    /// <summary>Identifies the <see cref="CanUndo"/> dependency property, which the grid sets.</summary>
    public static readonly DependencyProperty CanUndoProperty =
        DependencyProperty.Register(
            nameof(CanUndo), typeof(bool), typeof(KumikoDataGrid), new PropertyMetadata(false));

    /// <summary>Whether there is a step to undo, for the state of a toolbar button. Read-only.</summary>
    public bool CanUndo => (bool)GetValue(CanUndoProperty);

    /// <summary>Identifies the <see cref="CanRedo"/> dependency property, which the grid sets.</summary>
    public static readonly DependencyProperty CanRedoProperty =
        DependencyProperty.Register(
            nameof(CanRedo), typeof(bool), typeof(KumikoDataGrid), new PropertyMetadata(false));

    /// <summary>Whether there is a step to redo, for the state of a toolbar button. Read-only.</summary>
    public bool CanRedo => (bool)GetValue(CanRedoProperty);

    /// <summary>Runs <see cref="Undo"/>; it can execute while <see cref="CanUndo"/> is true.</summary>
    public ICommand UndoCommand => _undoCommand ??= new KumikoUndoCommand(_editSession.UndoStack, isRedo: false, () => Undo());
    private ICommand? _undoCommand;

    /// <summary>Runs <see cref="Redo"/>; it can execute while <see cref="CanRedo"/> is true.</summary>
    public ICommand RedoCommand => _redoCommand ??= new KumikoUndoCommand(_editSession.UndoStack, isRedo: true, () => Redo());
    private ICommand? _redoCommand;

    /// <summary>
    /// Takes the last committed edit back, as Ctrl/Cmd+Z does, and scrolls to it (<see cref="KumikoUndoStack.Undo"/>).
    /// <see cref="CellValueChanged"/> is raised for each restored cell.
    /// </summary>
    /// <returns>Whether a cell changed.</returns>
    public bool Undo()
    {
        bool changed = _inputController.Undo(_scroll, _selection, _style, _dataSource);
        Invalidate();
        return changed;
    }

    /// <summary>Makes the last undone edit again, as Ctrl/Cmd+Y does, and scrolls to it (<see cref="KumikoUndoStack.Redo"/>).</summary>
    /// <returns>Whether a cell changed.</returns>
    public bool Redo()
    {
        bool changed = _inputController.Redo(_scroll, _selection, _style, _dataSource);
        Invalidate();
        return changed;
    }
}
