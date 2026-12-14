using System.Diagnostics;

namespace KumikoUI.Core.Models;

/// <summary>
/// Saves and restores a grid's layout through an <see cref="IKumikoLayoutStore"/> by itself (#411): the logic behind the
/// hosts' <c>LayoutStateKey</c>. It restores once when the grid is attached and the key is set, and after that saves
/// the layout a short while after the last change, so a resize drag or a scroll writes once.
/// </summary>
/// <remarks>
/// Changes are noticed from the events the source, the selection and the scroll state already raise (sort, filter,
/// grouping, column order, visibility, freeze mode and width, expanded groups, selection, scroll); the hosts add the
/// summary rows. Only the parts that <see cref="Options"/> asks for count. Everything runs on the UI thread; the store is
/// called but never waited for. The timer and the way back onto the UI thread are injected, so the logic has no thread
/// or time of its own.
/// </remarks>
internal sealed class KumikoLayoutAutoSave : IDisposable
{
    private readonly KumikoSource _source;
    private readonly KumikoSelectionModel _selection;
    private readonly ScrollState _scroll;
    private readonly Func<TimeSpan, Action, Action> _startTimer;
    private readonly Action<Action> _post;
    private readonly Func<KumikoLayoutCaptureOptions?, KumikoLayoutState> _capture;
    private readonly Action<KumikoLayoutState, KumikoLayoutCaptureOptions?> _apply;
    private readonly Func<IKumikoLayoutStore?> _defaultStore;

    private string? _key;
    private bool _attached;
    private bool _disposed;

    // Restore: a load is running (or waiting for columns), and the grid's own state is not the user's until it ends
    private int _loadGeneration;
    private CancellationTokenSource? _loadCancellation;
    private bool _loading;
    private bool _restoredKey;
    private KumikoLayoutState? _waitingForColumns;

    // Save: after a restore, changes make the layout dirty and arm one timer
    private bool _tracking;
    private bool _dirty;
    private int _suppress;
    private bool _changedSinceArmed;
    private Action? _stopTimer;
    private bool _saving;
    private (string Key, IKumikoLayoutStore Store, string Json, CancellationToken Cancellation)? _queuedSave;
    private TaskCompletionSource? _idle;

    /// <summary>Wires the change events of <paramref name="source"/>, <paramref name="selection"/> and <paramref name="scroll"/>.</summary>
    /// <param name="source">The grid's data source.</param>
    /// <param name="selection">The grid's selection model.</param>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="startTimer">Starts a one-shot timer on the UI thread and returns the action that stops it.</param>
    /// <param name="post">Runs an action on the UI thread (from any thread).</param>
    /// <param name="capture">The host's <c>GetLayoutState(options)</c>.</param>
    /// <param name="apply">The host's <c>ApplyLayoutState(state, options)</c>.</param>
    /// <param name="defaultStore">The host's default store, used while <see cref="Store"/> is null; may return null.</param>
    public KumikoLayoutAutoSave(
        KumikoSource source, KumikoSelectionModel selection, ScrollState scroll,
        Func<TimeSpan, Action, Action> startTimer, Action<Action> post,
        Func<KumikoLayoutCaptureOptions?, KumikoLayoutState> capture,
        Action<KumikoLayoutState, KumikoLayoutCaptureOptions?> apply,
        Func<IKumikoLayoutStore?> defaultStore)
    {
        _source = source;
        _selection = selection;
        _scroll = scroll;
        _startTimer = startTimer;
        _post = post;
        _capture = capture;
        _apply = apply;
        _defaultStore = defaultStore;

        source.SortColumnsChanged += OnLayoutEvent;
        source.FilterChanged += OnLayoutEvent;
        source.ColumnsChanged += OnLayoutEvent;
        source.ColumnOrderChanged += OnLayoutEvent;
        source.ColumnWidthChanged += OnLayoutEvent;
        source.GroupDescriptionsChanged += OnLayoutEvent;
        source.GroupExpandedChanged += OnExpansionChanged;
        source.TreeExpansionChanged += OnExpansionChanged;
        selection.SelectionChanged += OnSelectionChanged;
        selection.CurrentCellChanged += OnSelectionChanged;
        scroll.ScrollChanged += OnScrollChanged;
    }

    /// <summary>What the grid asks for: the parts to save and the item key selector.</summary>
    public KumikoLayoutCaptureOptions? Options { get; set; }

    /// <summary>The time a change waits for a further one before the layout is saved.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The store to use; null falls back to the host's default store.</summary>
    public IKumikoLayoutStore? Store { get; set; }

    /// <summary>Raised on the UI thread for a failure that was caught.</summary>
    public event EventHandler<KumikoLayoutStateErrorEventArgs>? Error;

    /// <summary>True from the end of the restore on: changes are being noticed.</summary>
    public bool IsTracking => _tracking;

    /// <summary>True while a change waits for its save.</summary>
    public bool IsDirty => _dirty;

    /// <summary>The storage key; null turns the feature off. Setting it saves what is dirty under the old key, then loads the new one.</summary>
    public string? Key
    {
        get => _key;
        set
        {
            if (string.IsNullOrEmpty(value)) value = null;
            if (value == _key) return;
            if (_attached && _tracking && _dirty) SaveNow();
            ResetRestore();
            _key = value;
            if (_attached && !_disposed) BeginRestore();
        }
    }

    /// <summary>The grid is attached to a surface (loaded): restore once if a key is set; after an unload, flush what is dirty.</summary>
    public void Attach()
    {
        if (_attached || _disposed) return;
        _attached = true;
        if (_key != null && !_restoredKey && !_loading) BeginRestore();
    }

    /// <summary>The grid unloads: flush what is dirty (without waiting for it) and stop a restore that is still running.</summary>
    public void Detach()
    {
        if (!_attached) return;
        if (_tracking && _dirty) SaveNow();
        _attached = false;
        StopTimer();
        if (_loading)
        {
            // A restore interrupted: the next Attach starts it again
            CancelLoad();
            _loading = false;
            _waitingForColumns = null;
        }
    }

    /// <summary>
    /// A change that has no event of its own (the summary rows of the hosts). Ignored until the restore has finished, and
    /// while it applies.
    /// </summary>
    public void NotifyChanged()
    {
        if (!_attached || !_tracking || _suppress > 0 || _key == null || _disposed) return;
        _dirty = true;
        // One timer per quiet period: a change only marks the window as busy, so a scroll or a drag allocates nothing
        // per event; the timer arms itself again when it finds the window was busy
        _changedSinceArmed = true;
        if (_stopTimer == null) Arm();
    }

    /// <summary>A change of one part that has no event of its own; ignored unless <see cref="Options"/> asks for that part.</summary>
    /// <param name="part">The part that changed.</param>
    public void NotifyChanged(KumikoLayoutParts part)
    {
        if ((Parts & part) != 0) NotifyChanged();
    }

    /// <summary>
    /// Columns were added or generated. A restore that found the grid without columns applies now (one UI turn later, so a
    /// burst of additions completes first).
    /// </summary>
    public void ColumnsAvailable()
    {
        if (_waitingForColumns != null) _post(ApplyWaiting);
    }

    /// <summary>
    /// Saves the current layout now. The task completes when the store has written it. Does nothing (a completed task)
    /// when there is no key, the grid is not attached or the restore has not finished, so a layout that was never read
    /// cannot overwrite the saved one with the defaults. <paramref name="cancellationToken"/> goes to the store and ends the
    /// wait; a layout whose write it stopped counts as changed, so the next automatic save writes it.
    /// </summary>
    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
        if (_key == null || !_attached || !_tracking) return Task.CompletedTask;
        SaveNow(cancellationToken);
        return cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : IdleTask().WaitAsync(cancellationToken);
    }

    /// <summary>Stops everything and unsubscribes.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_attached && _tracking && _dirty) SaveNow();
        _disposed = true;
        _attached = false;
        StopTimer();
        CancelLoad();
        _source.SortColumnsChanged -= OnLayoutEvent;
        _source.FilterChanged -= OnLayoutEvent;
        _source.ColumnsChanged -= OnLayoutEvent;
        _source.ColumnOrderChanged -= OnLayoutEvent;
        _source.ColumnWidthChanged -= OnLayoutEvent;
        _source.GroupDescriptionsChanged -= OnLayoutEvent;
        _source.GroupExpandedChanged -= OnExpansionChanged;
        _source.TreeExpansionChanged -= OnExpansionChanged;
        _selection.SelectionChanged -= OnSelectionChanged;
        _selection.CurrentCellChanged -= OnSelectionChanged;
        _scroll.ScrollChanged -= OnScrollChanged;
    }

    // ── Change events ────────────────────────────────────────────

    private KumikoLayoutParts Parts => Options?.Parts ?? KumikoLayoutParts.Default;

    private void OnLayoutEvent(object? sender, EventArgs e) => NotifyChanged();

    private void OnExpansionChanged(object? sender, EventArgs e)
    {
        if ((Parts & KumikoLayoutParts.GroupExpansion) != 0) NotifyChanged();
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if ((Parts & KumikoLayoutParts.Selection) != 0) NotifyChanged();
    }

    private void OnScrollChanged(object? sender, KumikoScrollChangedEventArgs e)
    {
        if ((Parts & KumikoLayoutParts.Scroll) != 0) NotifyChanged();
    }

    // ── Save ─────────────────────────────────────────────────────

    private void OnTimer()
    {
        _stopTimer = null;
        if (!_dirty || !_attached || !_tracking) return;
        if (_changedSinceArmed)
        {
            // Still changing: wait for a whole delay without a change
            Arm();
            return;
        }
        SaveNow();
    }

    private void Arm()
    {
        _changedSinceArmed = false;
        _stopTimer = _startTimer(Delay, OnTimer);
    }

    private void StopTimer()
    {
        _stopTimer?.Invoke();
        _stopTimer = null;
    }

    private IKumikoLayoutStore? ResolveStore()
    {
        try
        {
            return Store ?? _defaultStore();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            Report(KumikoLayoutStateOperation.Save, ex);
            return null;
        }
    }

    // Capture and serialize on the UI thread (cheap, and the source belongs to it), then hand the text to the store
    private void SaveNow(CancellationToken cancellationToken = default)
    {
        StopTimer();
        _dirty = false;
        _changedSinceArmed = false;
        string? key = _key;
        if (key == null) return;
        var store = ResolveStore();
        if (store == null) return;

        string json;
        try
        {
            json = _capture(Options).ToJson();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            Report(KumikoLayoutStateOperation.Save, ex);
            return;
        }

        // Writes never overlap and never reorder: the newest waits for the one in flight
        if (_saving) _queuedSave = (key, store, json, cancellationToken);
        else StartWrite(key, store, json, cancellationToken);
    }

    private void StartWrite(string key, IKumikoLayoutStore store, string json, CancellationToken cancellationToken)
    {
        _saving = true;
        ValueTask write;
        try
        {
            cancellationToken.ThrowIfCancellationRequested(); // canceled while it waited for the write before it
            write = store.SaveAsync(key, json, cancellationToken);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            WriteFailed(ex, key, cancellationToken);
            WriteFinished();
            return;
        }

        if (write.IsCompleted)
        {
            try
            {
                write.GetAwaiter().GetResult(); // completed: does not wait
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                WriteFailed(ex, key, cancellationToken);
            }
            WriteFinished();
            return;
        }

        write.AsTask().ContinueWith(
            task => _post(() =>
            {
                if (task.IsFaulted) WriteFailed(task.Exception!.GetBaseException(), key, cancellationToken);
                else if (task.IsCanceled) WriteFailed(new OperationCanceledException(), key, cancellationToken);
                WriteFinished();
            }),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>A write the caller canceled is no error, but the layout is not saved.</summary>
    private void WriteFailed(Exception error, string key, CancellationToken cancellationToken)
    {
        if (error is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            if (key == _key) NotifyChanged();
        }
        else
        {
            Report(KumikoLayoutStateOperation.Save, error, key);
        }
    }

    private void WriteFinished()
    {
        _saving = false;
        if (_queuedSave is { } next)
        {
            _queuedSave = null;
            StartWrite(next.Key, next.Store, next.Json, next.Cancellation);
            return;
        }
        var idle = _idle;
        _idle = null;
        idle?.TrySetResult();
    }

    private Task IdleTask()
    {
        if (!_saving) return Task.CompletedTask;
        _idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return _idle.Task;
    }

    // ── Restore ──────────────────────────────────────────────────

    private void ResetRestore()
    {
        StopTimer();
        CancelLoad();
        _loading = false;
        _tracking = false;
        _dirty = false;
        _restoredKey = false;
        _waitingForColumns = null;
    }

    private void CancelLoad()
    {
        _loadGeneration++;
        var cancellation = _loadCancellation;
        _loadCancellation = null;
        if (cancellation == null) return;
        try
        {
            cancellation.Cancel();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            // A callback registered by the store threw; the load is abandoned anyway
            Debug.WriteLine($"KumikoUI: canceling the layout load failed: {ex.Message}");
        }
        cancellation.Dispose();
    }

    private void BeginRestore()
    {
        string? key = _key;
        if (key == null) return;
        var store = ResolveStore();
        if (store == null)
        {
            // Nowhere to read from: nothing is restored, and nothing can be saved either
            return;
        }

        _loading = true;
        int generation = ++_loadGeneration;
        var cancellation = _loadCancellation = new CancellationTokenSource();
        ValueTask<string?> load;
        try
        {
            load = store.LoadAsync(key, cancellation.Token);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            Report(KumikoLayoutStateOperation.Load, ex, key);
            FinishRestore(generation);
            return;
        }

        if (load.IsCompleted)
        {
            // A synchronous store (the defaults): the layout is back before the first frame is drawn
            string? json = null;
            try
            {
                json = load.GetAwaiter().GetResult(); // completed: does not wait
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                Report(KumikoLayoutStateOperation.Load, ex, key);
                FinishRestore(generation);
                return;
            }
            ApplyLoaded(generation, key, json);
            return;
        }

        load.AsTask().ContinueWith(
            task => _post(() =>
            {
                if (generation != _loadGeneration) return; // superseded: the key changed or the grid unloaded
                if (task.IsFaulted)
                {
                    Report(KumikoLayoutStateOperation.Load, task.Exception!.GetBaseException(), key);
                    FinishRestore(generation);
                }
                else if (task.IsCanceled)
                {
                    FinishRestore(generation);
                }
                else
                {
                    ApplyLoaded(generation, key, task.Result);
                }
            }),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void ApplyLoaded(int generation, string key, string? json)
    {
        if (generation != _loadGeneration || !_attached) return;
        if (string.IsNullOrWhiteSpace(json))
        {
            FinishRestore(generation);
            return;
        }

        KumikoLayoutState state;
        try
        {
            state = KumikoLayoutState.FromJson(json);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            // Corrupt or foreign: keep the defaults; the next change overwrites it
            Report(KumikoLayoutStateOperation.Restore, ex, key);
            FinishRestore(generation);
            return;
        }

        if (_source.Columns.Count == 0)
        {
            // Columns that are generated from the items are not there yet: wait for them
            _waitingForColumns = state;
            return;
        }
        ApplyState(generation, key, state);
    }

    private void ApplyWaiting()
    {
        var state = _waitingForColumns;
        if (state == null || _source.Columns.Count == 0 || !_attached || _key == null) return;
        _waitingForColumns = null;
        ApplyState(_loadGeneration, _key, state);
    }

    private void ApplyState(int generation, string key, KumikoLayoutState state)
    {
        _suppress++;
        try
        {
            _apply(state, Options);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            Report(KumikoLayoutStateOperation.Restore, ex, key);
        }
        finally
        {
            _suppress--;
        }
        FinishRestore(generation);
    }

    // The restore is over (applied, empty, corrupt or failed): from now on the grid's state is the user's
    private void FinishRestore(int generation)
    {
        if (generation != _loadGeneration) return;
        _loading = false;
        _restoredKey = true;
        _tracking = true;
        _dirty = false;
        StopTimer();
        var cancellation = _loadCancellation;
        _loadCancellation = null;
        cancellation?.Dispose();
    }

    // ── Errors ───────────────────────────────────────────────────

    private void Report(KumikoLayoutStateOperation operation, Exception exception, string? key = null)
    {
        Debug.WriteLine($"KumikoUI: automatic layout {operation} failed: {exception.Message}");
        var handler = Error;
        if (handler == null) return;
        try
        {
            handler(this, new KumikoLayoutStateErrorEventArgs(operation, key ?? _key ?? string.Empty, exception));
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            // A handler that throws must not take the UI loop down either
            Debug.WriteLine($"KumikoUI: a LayoutStateError handler threw: {ex.Message}");
        }
    }

    private static bool IsRecoverable(Exception ex) => ex is not OutOfMemoryException;
}
