using System.Windows.Input;

namespace KumikoUI.Core.Editing;

/// <summary>The hosts' UndoCommand and RedoCommand (#363).</summary>
internal sealed class KumikoUndoCommand : ICommand
{
    private readonly KumikoUndoStack _stack;
    private readonly bool _isRedo;
    private readonly Action _execute;

    public KumikoUndoCommand(KumikoUndoStack stack, bool isRedo, Action execute)
    {
        (_stack, _isRedo, _execute) = (stack, isRedo, execute);
        stack.StateChanged += (_, _) => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _isRedo ? _stack.CanRedo : _stack.CanUndo;

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter)) _execute();
    }
}
