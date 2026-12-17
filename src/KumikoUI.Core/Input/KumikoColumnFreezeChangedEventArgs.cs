using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>The user froze or unfroze a column (<see cref="KumikoInputController.ColumnFreezeChanged"/>).</summary>
public sealed class KumikoColumnFreezeChangedEventArgs : EventArgs
{
    /// <summary>Creates the arguments.</summary>
    /// <param name="column">The column.</param>
    /// <param name="oldMode">Its freeze mode before.</param>
    /// <param name="newMode">Its freeze mode now.</param>
    public KumikoColumnFreezeChangedEventArgs(KumikoColumn column, ColumnFreezeMode oldMode, ColumnFreezeMode newMode)
    {
        Column = column ?? throw new ArgumentNullException(nameof(column));
        OldMode = oldMode;
        NewMode = newMode;
    }

    /// <summary>The column.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The column's <see cref="KumikoColumn.FreezeMode"/> before the change.</summary>
    public ColumnFreezeMode OldMode { get; }

    /// <summary>The column's <see cref="KumikoColumn.FreezeMode"/> now.</summary>
    public ColumnFreezeMode NewMode { get; }
}
