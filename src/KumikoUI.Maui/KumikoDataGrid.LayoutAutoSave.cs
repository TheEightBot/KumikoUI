using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Automatic save and restore of the layout (#411): set <see cref="LayoutStateKey"/> and the grid restores the layout
/// saved under it when it is attached, and saves it again a moment after the user changes it. The logic lives in
/// Core (<c>KumikoLayoutAutoSave</c>); this file supplies the properties, the default store and the dispatcher.
/// </summary>
public partial class KumikoDataGrid
{
    private KumikoLayoutAutoSave _layoutAutoSave = null!; // created by InitializeLayoutAutoSave from the constructor

    private void InitializeLayoutAutoSave()
    {
        _layoutAutoSave = new KumikoLayoutAutoSave(
            _dataSource, _selection, _scroll, StartLayoutSaveTimer, PostToUiThread,
            options => GetLayoutState(options),
            RestoreLayoutSilently,
            () => _defaultLayoutStore ??= new MauiLayoutStore());
        _layoutAutoSave.Error += (_, e) => LayoutStateError?.Invoke(this, e);
    }

    private IKumikoLayoutStore? _defaultLayoutStore;

    // True while a saved layout is applied: the sort, current cell and similar events it raises are not announced
    private bool _restoringLayoutState;

    private void RestoreLayoutSilently(KumikoLayoutState state, KumikoLayoutCaptureOptions? options)
    {
        _restoringLayoutState = true;
        try
        {
            ApplyLayoutState(state, options);
        }
        finally
        {
            _restoringLayoutState = false;
        }
    }

    /// <summary>Identifies the <see cref="LayoutStateKey"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateKeyProperty = BindableProperty.Create(
        nameof(LayoutStateKey), typeof(string), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._layoutAutoSave.Key = (string?)n);

    /// <summary>
    /// The name the grid saves its layout under. Null (default) turns the automatic save and restore off. With a key,
    /// the grid restores the layout saved under it once, when the grid is attached and before it first draws (with the
    /// default store or any store that answers at once; otherwise as soon as the store answers), and saves it again
    /// <see cref="LayoutSaveDelay"/> after the last change, and when the grid is removed from the page. What is saved
    /// is <see cref="GetLayoutState(KumikoLayoutCaptureOptions?)"/> with <see cref="LayoutStateOptions"/>: by default
    /// the columns (order, width, visibility, freeze mode, sort, filters) and the grouping. Changing the key saves a
    /// pending change under the old key, then loads the new one. Give each grid its own key.
    /// </summary>
    /// <remarks>
    /// Add the columns before the grid is attached (or let them generate): a restore that finds no columns waits for
    /// them. Selection, scroll position and expanded groups (<see cref="LayoutStateOptions"/>) need the items to be
    /// bound by then. Applying the layout makes no screen reader announcement and does not count as a change.
    /// </remarks>
    public string? LayoutStateKey
    {
        get => (string?)GetValue(LayoutStateKeyProperty);
        set => SetValue(LayoutStateKeyProperty, value);
    }

    /// <summary>Identifies the <see cref="LayoutStateStore"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateStoreProperty = BindableProperty.Create(
        nameof(LayoutStateStore), typeof(IKumikoLayoutStore), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._layoutAutoSave.Store = (IKumikoLayoutStore?)n);

    /// <summary>
    /// Where the layout is kept. Null (default) uses the platform store: <c>Preferences</c> on Android, iOS and Mac
    /// Catalyst, and a file in <c>FileSystem.AppDataDirectory</c> on Windows (a settings value there is limited to a few
    /// kilobytes). Set a store to keep the layout in a database or on a server. The store is called on the UI thread and
    /// never waited for; see <see cref="IKumikoLayoutStore"/>.
    /// </summary>
    public IKumikoLayoutStore? LayoutStateStore
    {
        get => (IKumikoLayoutStore?)GetValue(LayoutStateStoreProperty);
        set => SetValue(LayoutStateStoreProperty, value);
    }

    /// <summary>Identifies the <see cref="LayoutSaveDelay"/> bindable property.</summary>
    public static readonly BindableProperty LayoutSaveDelayProperty = BindableProperty.Create(
        nameof(LayoutSaveDelay), typeof(TimeSpan), typeof(KumikoDataGrid), TimeSpan.FromMilliseconds(500),
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._layoutAutoSave.Delay = (TimeSpan)n);

    /// <summary>
    /// How long the grid waits after a change before it saves the layout, so a column resize drag or a scroll writes
    /// once, after it. Default 500 ms; zero or less saves on the next turn of the UI thread.
    /// </summary>
    public TimeSpan LayoutSaveDelay
    {
        get => (TimeSpan)GetValue(LayoutSaveDelayProperty);
        set => SetValue(LayoutSaveDelayProperty, value);
    }

    /// <summary>Identifies the <see cref="LayoutStateOptions"/> bindable property.</summary>
    public static readonly BindableProperty LayoutStateOptionsProperty = BindableProperty.Create(
        nameof(LayoutStateOptions), typeof(KumikoLayoutCaptureOptions), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._layoutAutoSave.Options = (KumikoLayoutCaptureOptions?)n);

    /// <summary>
    /// Which parts of the layout are saved and restored by <see cref="LayoutStateKey"/>, and how items are named for
    /// the selection and the scroll anchor. Null (default) saves the columns and the grouping
    /// (<see cref="KumikoLayoutParts.Default"/>). Only changes to the parts that are asked for cause a save.
    /// </summary>
    public KumikoLayoutCaptureOptions? LayoutStateOptions
    {
        get => (KumikoLayoutCaptureOptions?)GetValue(LayoutStateOptionsProperty);
        set => SetValue(LayoutStateOptionsProperty, value);
    }

    /// <summary>
    /// Raised on the UI thread when the automatic save or restore failed: the store threw or faulted, or the saved
    /// text is not a layout. The grid keeps its own layout and carries on; a later change saves again. Nothing is thrown
    /// into the UI loop.
    /// </summary>
    public event EventHandler<KumikoLayoutStateErrorEventArgs>? LayoutStateError;

    /// <summary>
    /// Saves the layout now instead of after <see cref="LayoutSaveDelay"/>, for example before the app suspends. The
    /// returned task completes when the store has written it. Does nothing when <see cref="LayoutStateKey"/> is not set,
    /// when the grid is not attached, or while the restore has not finished (so a layout that was never read cannot
    /// replace the saved one with the defaults).
    /// </summary>
    /// <param name="cancellationToken">
    /// Goes to the store and ends the wait. A layout whose write it stopped stays unsaved until the next automatic save.
    /// </param>
    /// <returns>A task that completes when the layout has been written.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task SaveLayoutStateAsync(CancellationToken cancellationToken = default) => _layoutAutoSave.FlushAsync(cancellationToken);

    // The handler connected: restore once. Called before the surface draws its first frame.
    internal void AttachLayoutAutoSave() => _layoutAutoSave.Attach();

    // The handler disconnects (the page goes away): save what is pending, without waiting for it.
    internal void DetachLayoutAutoSave() => _layoutAutoSave.Detach();

    // A one-shot timer on the UI thread; the action stops it
    private Action StartLayoutSaveTimer(TimeSpan delay, Action elapsed)
    {
        var timer = Dispatcher.CreateTimer();
        timer.IsRepeating = false;
        timer.Interval = delay;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            elapsed();
        };
        timer.Start();
        return timer.Stop;
    }

    private void PostToUiThread(Action action) => Dispatcher.Dispatch(action);

    // The summary rows have no event of their own; a layout that holds them follows the bound collections
    private void NotifyLayoutSummariesChanged() => _layoutAutoSave?.NotifyChanged(KumikoLayoutParts.Summaries);

    // Columns were added or generated: a restore that waited for them continues
    private void NotifyLayoutColumnsAvailable() => _layoutAutoSave?.ColumnsAvailable();
}
