using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// The undo history of a grid's committed cell edits (<see cref="EditSession.UndoStack"/>). Off by default
/// (<see cref="IsEnabled"/>).
/// </summary>
/// <remarks>
/// <para>
/// One step is one committed cell, Boolean toggle, saved edit form or, in <see cref="KumikoEditCommitUnit.Row"/> mode, one
/// committed row; <see cref="BeginGroup"/> joins several, and <see cref="Record"/> adds changes the app made. Cells are
/// remembered by item and column, so sorting, filtering and grouping do not matter. Adding and deleting rows is not
/// recorded, and neither is the content of an item added by the new-item row or by a form for a new record.
/// </para>
/// <para>
/// The stack refers to the items it recorded, removed ones included, until their steps drop out
/// (<see cref="MaxDepth"/>) or it is cleared. It clears itself when the grid gets other items (also when a remote
/// source delivers a new result), when the collection raises a reset, and when the source is detached or disposed.
/// </para>
/// <para>Like the grid's other objects it is used on the UI thread only.</para>
/// </remarks>
public sealed class KumikoUndoStack
{
    private readonly EditSession _session;
    private readonly List<Step> _undo = new();
    private readonly List<Step> _redo = new();
    private KumikoSource? _source;
    private List<KumikoCellChange>? _group;
    private string? _groupName;
    private int _groupDepth;
    private int _generation;      // counts the Clear calls
    private int _groupGeneration; // a group that began before a Clear records nothing
    private bool _applying;
    private bool _couldUndo, _couldRedo;

    /// <summary>One step: the changes in the order they were made, each cell once.</summary>
    internal sealed record Step(string? Name, KumikoCellChange[] Changes);

    internal KumikoUndoStack(EditSession session) => _session = session;

    /// <summary>
    /// Whether committed edits are recorded and can be undone, also with Ctrl/Cmd+Z, Ctrl/Cmd+Y and Ctrl/Cmd+Shift+Z.
    /// Turning it off clears the history. Default: false.
    /// </summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value) return;
            _isEnabled = value;
            if (!value) Clear();
        }
    }
    private bool _isEnabled;

    /// <summary>The number of steps kept; the oldest ones drop out. Default: 100.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int MaxDepth
    {
        get => _maxDepth;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxDepth = value;
            Trim(_undo);
            Trim(_redo);
        }
    }
    private int _maxDepth = 100;

    /// <summary>Whether there is a step to undo.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Whether there is an undone step to redo. Any new edit drops the undone steps.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Raised when <see cref="CanUndo"/> or <see cref="CanRedo"/> changed.</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Raised after an undo or redo, when every <see cref="EditSession.CellValueChanged"/> was raised, with the changed
    /// cells and the skipped ones.
    /// </summary>
    public event EventHandler<KumikoUndoAppliedEventArgs>? Applied;

    /// <summary>
    /// Takes the last step back: writes the old values as one change of the view, raises
    /// <see cref="EditSession.CellValueChanged"/> for each cell, so an app that saves on that event saves them, and
    /// makes the first one current, expanding the groups that hide it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An open cell editor and an open row edit commit first, and so are what is undone. Nothing happens while an item is
    /// being added, in a read-only grid, inside a <see cref="BeginGroup"/> and from a handler of the undo's own events.
    /// </para>
    /// <para>
    /// Cells whose item or column is gone, that are read-only now or that something else changed since are left alone and
    /// reported (<see cref="KumikoUndoAppliedEventArgs.Skipped"/>). The old values are not validated again, and no
    /// <see cref="EditSession.RowEditEnded"/> is raised.
    /// </para>
    /// </remarks>
    /// <returns>Whether a cell changed.</returns>
    public bool Undo() => Apply(redo: false);

    /// <summary>
    /// Makes the last undone step again, as <see cref="Undo"/> does, except that each value is validated
    /// (<see cref="EditSession.CellValidator"/>, the validation attributes and the item's own errors) and left out when it
    /// is refused.
    /// </summary>
    /// <returns>Whether a cell changed.</returns>
    public bool Redo() => Apply(redo: true);

    /// <summary>Forgets every step, and what an open <see cref="BeginGroup"/> recorded.</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _group = null;
        _generation++;
        RaiseStateChanged();
    }

    /// <summary>
    /// Starts a group: everything recorded until it is disposed is one step. A cell changed more than once counts once,
    /// from its first value to its last. Groups can be nested; the outermost one makes the step.
    /// </summary>
    /// <param name="name">A name for the step, for the app's own use (<see cref="KumikoUndoAppliedEventArgs.Name"/>). The
    /// outermost group's counts.</param>
    /// <returns>An object to dispose when the step is complete.</returns>
    public IDisposable BeginGroup(string? name = null)
    {
        if (_groupDepth++ == 0) (_groupName, _groupGeneration) = (name, _generation);
        return new Group(this);
    }

    /// <summary>
    /// Records changes the app has made to items of the grid as one step, so they undo with the user's edits. The values
    /// must already be in the items. Does nothing while <see cref="IsEnabled"/> is false or an undo or redo runs.
    /// </summary>
    /// <param name="step">The changed cells. <see cref="KumikoCellChange.NewValue"/> must be what the cell holds now:
    /// an undo leaves a cell alone that holds something else.</param>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> is null.</exception>
    /// <exception cref="ArgumentException">A change has no item or no column.</exception>
    public void Record(IReadOnlyList<KumikoCellChange> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        foreach (var change in step)
        {
            if (change.DataItem == null || change.Column == null)
                throw new ArgumentException("Every change needs an item and a column.", nameof(step));
        }
        Add(step);
    }

    // ── Recording ───────────────────────────────────────────────

    /// <summary>The source the steps are applied to; another one clears the history.</summary>
    internal void Attach(KumikoSource source)
    {
        if (ReferenceEquals(_source, source)) return;
        if (_source != null)
        {
            _source.ItemsForgotten -= Clear;
            Clear();
        }
        _source = source;
        source.ItemsForgotten += Clear;
    }

    /// <summary>Records one committed cell, with the value the item holds now: a setter may have rounded it.</summary>
    internal void RecordCell(KumikoSource source, object item, KumikoColumn column, object? oldValue)
    {
        if (!_isEnabled || _applying) return;
        Attach(source);
        Add(new[] { new KumikoCellChange(item, column) { OldValue = oldValue, NewValue = KumikoSource.ReadItemValue(item, column) } });
    }

    /// <summary>Records the changes of a committed row or form as one step, with the values the item holds now.</summary>
    internal void RecordRow(KumikoSource source, IReadOnlyList<KumikoCellChange> changes)
    {
        if (!_isEnabled || _applying || changes.Count == 0) return;
        Attach(source);
        Add(changes.Select(c => c with { NewValue = KumikoSource.ReadItemValue(c.DataItem, c.Column) }).ToArray());
    }

    private void Add(IReadOnlyList<KumikoCellChange> changes)
    {
        if (!_isEnabled || _applying) return;
        if (_groupDepth > 0) (_group ??= new()).AddRange(changes);
        else Push(null, changes);
    }

    private void Push(string? name, IReadOnlyList<KumikoCellChange> changes)
    {
        var merged = Merge(changes);
        if (merged.Length == 0) return;
        _undo.Add(new Step(name, merged));
        Trim(_undo);
        _redo.Clear();
        RaiseStateChanged();
    }

    /// <summary>Each cell once, from its first old value to its last new one, without those that end as they began.</summary>
    private static KumikoCellChange[] Merge(IReadOnlyList<KumikoCellChange> changes)
    {
        var merged = new List<KumikoCellChange>(changes.Count);
        Dictionary<(ItemKey, KumikoColumn), int>? places = changes.Count > 1 ? new(changes.Count) : null;
        foreach (var change in changes)
        {
            if (places != null && !places.TryAdd((new ItemKey(change.DataItem), change.Column), merged.Count))
            {
                int place = places[(new ItemKey(change.DataItem), change.Column)];
                merged[place] = merged[place] with { NewValue = change.NewValue };
            }
            else
            {
                merged.Add(change);
            }
        }
        merged.RemoveAll(change => Equals(change.OldValue, change.NewValue));
        return merged.ToArray();
    }

    /// <summary>An item by reference: two records with the same values are two rows.</summary>
    private readonly struct ItemKey(object item) : IEquatable<ItemKey>
    {
        private readonly object _item = item;
        public bool Equals(ItemKey other) => ReferenceEquals(_item, other._item);
        public override bool Equals(object? obj) => obj is ItemKey other && Equals(other);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_item);
    }

    private void Trim(List<Step> steps)
    {
        if (steps.Count > _maxDepth) steps.RemoveRange(0, steps.Count - _maxDepth);
    }

    private void RaiseStateChanged()
    {
        if (_couldUndo == CanUndo && _couldRedo == CanRedo) return;
        (_couldUndo, _couldRedo) = (CanUndo, CanRedo);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EndGroup()
    {
        if (--_groupDepth > 0) return;
        var changes = _group;
        string? name = _groupName;
        _group = null;
        _groupName = null;
        if (changes != null && _generation == _groupGeneration && _isEnabled) Push(name, changes);
    }

    private sealed class Group(KumikoUndoStack stack) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            stack.EndGroup();
        }
    }

    // ── Applying ────────────────────────────────────────────────

    private bool Apply(bool redo)
    {
        if (!_isEnabled || _applying || _groupDepth > 0 || _source is not { } source) return false;
        if (!_session.TryCloseBeforeUndo(source)) return false;
        var from = redo ? _redo : _undo;
        if (from.Count == 0) return false;

        var step = from[^1];
        int generation = _generation;
        _applying = true;
        try
        {
            var (changes, skipped) = _session.ApplyStep(source, step, redo);
            bool cleared = generation != _generation; // a setter of an item made the app replace them
            if (!cleared) from.RemoveAt(from.Count - 1);
            if (changes.Length > 0 && !cleared)
            {
                // The step as it can be taken back again, in the order the cells were first changed
                var done = redo ? changes : changes.Select(c => c with { OldValue = c.NewValue, NewValue = c.OldValue }).ToArray();
                var to = redo ? _undo : _redo;
                to.Add(new Step(step.Name, done));
                Trim(to);
            }
            _session.ReportStep(source, changes, skipped.Length, redo);
            Applied?.Invoke(this, new KumikoUndoAppliedEventArgs(redo, step.Name, changes, skipped));
            return changes.Length > 0;
        }
        finally
        {
            _applying = false;
            RaiseStateChanged();
        }
    }
}
