using System.Collections;
using System.ComponentModel;

namespace KumikoUI.Core.Models;

// Cross-thread changes (#410). In Marshal mode a collection change or an item PropertyChanged raised on another thread
// is not processed where it arrives: the handler only sets a flag (with Interlocked) and, if no update is pending,
// schedules one on the source's thread after CrossThreadUpdateInterval. The update copies the items (holding
// CollectionSyncRoot when set), subscribes to the items of that copy and rebuilds the view over it, so every read
// (the renderer, the hit tester, selection) answers from the copy and never from the collection being changed. Only
// the flag, the interval and the scheduling are touched off the source's thread; the subscriptions and the view are
// changed on it.
//
// Every handler of a change notification (collection, item, or another list notification such as
// IBindingList.ListChanged) starts with `if (IsForeignThreadChange()) return;`, so the three modes compose.
public partial class KumikoSource
{
    private volatile KumikoCrossThreadChanges _crossThreadChanges = KumikoCrossThreadChanges.Reject;
    private long _crossThreadIntervalTicks = TimeSpan.FromMilliseconds(100).Ticks; // read off-thread: Volatile
    private object? _collectionSyncRoot;
    private int _crossThreadPending;          // 1: a cross-thread change arrived that the view does not include yet
    private ItemBuffer? _crossThreadCopy;     // the copy an update took, for the rebuild it requests to build over
    private volatile SynchronizationContext? _hostContext;

    /// <summary>
    /// What the source does with a collection change or an item <c>PropertyChanged</c> raised on another thread.
    /// <see cref="KumikoCrossThreadChanges.Reject"/> (the default) throws to the code that made the change, as
    /// described on <see cref="KumikoSource"/>. <see cref="KumikoCrossThreadChanges.Marshal"/> accepts it and applies
    /// it on the source's thread at most once per <see cref="CrossThreadUpdateInterval"/>.
    /// <para>
    /// In <see cref="KumikoCrossThreadChanges.Marshal"/> mode every change from another thread becomes one full
    /// rebuild per interval (no incremental insert or removal); selection, the current cell and an open edit follow
    /// their items as for any rebuild, and a large source rebuilds in the background
    /// (<see cref="BackgroundRebuildThreshold"/>). The view is always built over a copy of the items, which the update
    /// takes while holding <see cref="CollectionSyncRoot"/>, so the grid never reads the collection while another
    /// thread changes it. An item added from another thread is observed for <c>PropertyChanged</c> from the next
    /// update on. Item property values are read on the UI thread while another thread may write them: a value wider
    /// than a machine word (a <see cref="decimal"/>, a large struct) can be read half written, which the grid cannot
    /// prevent. Changes made on the source's own thread are handled as usual.
    /// </para>
    /// <para>
    /// The update is posted to the <see cref="SynchronizationContext"/> of the source's thread (the MAUI and Uno grids
    /// supply their dispatcher when the thread has none). Without either, as in a headless test, pending changes
    /// apply on the next <see cref="Refresh"/>. Switching to <see cref="KumikoCrossThreadChanges.Marshal"/> rebuilds
    /// the view over a copy of the items; switching back keeps an update that is already pending.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">Set from a thread other than the source's.</exception>
    public KumikoCrossThreadChanges CrossThreadChanges
    {
        get => _crossThreadChanges;
        set
        {
            VerifyAccess();
            if (_crossThreadChanges == value) return;
            _crossThreadChanges = value;
            if (value == KumikoCrossThreadChanges.Marshal && !_view.ItemsAreCopy && !_disposed)
            {
                // The view reads the bound collection: rebuild it over a copy before another thread changes it.
                _collectionVersion++;
                _view.SourceIndexByItem = null;
                RequestRebuild();
            }
        }
    }

    /// <summary>
    /// In <see cref="KumikoCrossThreadChanges.Marshal"/> mode, how long after the first change from another thread
    /// the source applies the changes on its own thread (100 ms by default). Every change made meanwhile is applied
    /// by the same update and the same rebuild. <see cref="TimeSpan.Zero"/> posts the update at once.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    /// <exception cref="InvalidOperationException">Set from a thread other than the source's.</exception>
    public TimeSpan CrossThreadUpdateInterval
    {
        get => TimeSpan.FromTicks(Volatile.Read(ref _crossThreadIntervalTicks));
        set
        {
            VerifyAccess();
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Volatile.Write(ref _crossThreadIntervalTicks, value.Ticks);
        }
    }

    /// <summary>
    /// In <see cref="KumikoCrossThreadChanges.Marshal"/> mode, the lock the app holds (with <c>lock</c> or
    /// <see cref="Monitor"/>) while it changes the bound collection from another thread. The source holds it while it
    /// copies the collection, and while the grid itself removes or moves items in it (row deletion, row drag). It is
    /// required for collections that are not thread-safe, such as <see cref="List{T}"/> and
    /// <see cref="System.Collections.ObjectModel.ObservableCollection{T}"/>: without it a copy taken during a change
    /// may miss or repeat items (the source then tries again at the next update). Null (the default) takes no lock.
    /// </summary>
    /// <exception cref="InvalidOperationException">Set from a thread other than the source's.</exception>
    public object? CollectionSyncRoot
    {
        get => _collectionSyncRoot;
        set
        {
            VerifyAccess();
            _collectionSyncRoot = value;
        }
    }

    /// <summary>
    /// The context the grid host supplies for posting cross-thread updates to the UI thread when that thread has no
    /// <see cref="SynchronizationContext"/> of its own (a dispatcher). Used only for those updates.
    /// </summary>
    internal SynchronizationContext? HostContext
    {
        get => _hostContext;
        set => _hostContext = value;
    }

    /// <summary>The clock the update interval is measured on (tests substitute a manual one).</summary>
    internal TimeProvider CrossThreadTimeProvider { get; set; } = TimeProvider.System;

    /// <summary>The number of cross-thread updates applied (tests).</summary>
    internal int CrossThreadUpdatesApplied { get; private set; }

    /// <summary>Whether a change from another thread is waiting for its update.</summary>
    internal bool IsCrossThreadUpdatePending => Volatile.Read(ref _crossThreadPending) != 0;

    /// <summary>Whether changes from other threads are marshaled, so views read a copy and the collection lock applies.</summary>
    private bool MarshalsCrossThreadChanges => _crossThreadChanges == KumikoCrossThreadChanges.Marshal && _tree == null;

    /// <summary>The lock to hold while reading or changing the bound collection on the source's thread, if any.</summary>
    private object? CrossThreadLock => MarshalsCrossThreadChanges ? _collectionSyncRoot : null;

    /// <summary>
    /// The items that reads of the whole collection (<see cref="ItemCount"/>, filter value lists, an export of all
    /// items) see: in <see cref="KumikoCrossThreadChanges.Marshal"/> mode the view's copy, otherwise the collection.
    /// </summary>
    private IList ReadItems => IsVirtualActive ? _virtual!.LoadedItems() // #360: all there is here
        : MarshalsCrossThreadChanges && _view.ItemsAreCopy ? _view.Items : _sourceItems;

    /// <summary>
    /// Call first in every change-notification handler. Returns false when the notification arrived on the source's
    /// thread (handle it). On another thread it throws <see cref="WrongThreadMessage"/> in
    /// <see cref="KumikoCrossThreadChanges.Reject"/> mode, and in <see cref="KumikoCrossThreadChanges.Marshal"/> mode
    /// schedules an update and returns true (the handler must return without touching any state).
    /// </summary>
    private bool IsForeignThreadChange()
    {
        if (CheckAccess()) return false;
        if (!MarshalsCrossThreadChanges) RejectForeignThreadChange(); // throws
        MarkCrossThreadChange();
        return true;
    }

    /// <summary>
    /// Note a change the view does not include yet (on any thread) and, unless an update is pending already, schedule
    /// one on the source's thread after <see cref="CrossThreadUpdateInterval"/>.
    /// </summary>
    private void MarkCrossThreadChange()
    {
        if (Interlocked.Exchange(ref _crossThreadPending, 1) != 0) return;
        var context = _ownerContext ?? _hostContext;
        if (context == null || _disposed) return; // applied by the next Refresh
        long ticks = Volatile.Read(ref _crossThreadIntervalTicks);
        if (ticks <= 0)
        {
            PostCrossThreadUpdate(context);
            return;
        }
        Task.Delay(TimeSpan.FromTicks(ticks), CrossThreadTimeProvider).ContinueWith(
            static (_, state) =>
            {
                var (source, ctx) = ((KumikoSource, SynchronizationContext))state!;
                source.PostCrossThreadUpdate(ctx);
            },
            (this, context), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void PostCrossThreadUpdate(SynchronizationContext context) =>
        context.Post(static state => ((KumikoSource)state!).ApplyCrossThreadChanges(), this);

    /// <summary>
    /// Apply the changes made on other threads (on the source's thread): copy the items under
    /// <see cref="CollectionSyncRoot"/>, observe the items of the copy and rebuild the view over it.
    /// </summary>
    private void ApplyCrossThreadChanges()
    {
        if (Volatile.Read(ref _crossThreadPending) == 0) return;
        if (_disposed || _detached)
        {
            Interlocked.Exchange(ref _crossThreadPending, 0); // Attach re-reads everything anyway
            return;
        }
        // Changes from now on schedule the next update.
        Interlocked.Exchange(ref _crossThreadPending, 0);
        if (!TryCopyLiveItems(_spareItems, out var copy))
        {
            MarkCrossThreadChange(); // copied while the collection changed: try again at the next update
            return;
        }
        _spareItems = null;
        CrossThreadUpdatesApplied++;

        UnsubscribeFromItemPropertyChanged();
        SubscribeToItemPropertyChanged(copy);
        _collectionVersion++;
        ContentVersion++;
        if (!_view.ItemsAreCopy) _view.SourceIndexByItem = null;
        InvalidateCellText();
        _rowLayout?.InvalidateAll();

        object[]? unpinned = DropMissingPins(copy); // #356
        _crossThreadCopy = copy;
        try
        {
            RequestRebuild();
        }
        finally
        {
            // Not built over (a batch is open, or a background build copies again when it starts).
            if (_crossThreadCopy != null) ReturnItemBuffer(_crossThreadCopy);
            _crossThreadCopy = null;
        }
        if (unpinned != null) RaisePinnedItemsChanged(Array.Empty<object>(), unpinned);
    }

    /// <summary>
    /// Copy the bound collection, holding <see cref="CollectionSyncRoot"/> in
    /// <see cref="KumikoCrossThreadChanges.Marshal"/> mode. Without a lock in that mode a copy that another thread's
    /// change broke (an exception from the collection) is retried a few times; false when it still fails.
    /// </summary>
    private bool TryCopyLiveItems(ItemBuffer? reuse, out ItemBuffer copy)
    {
        var root = CrossThreadLock;
        if (root != null)
        {
            lock (root) copy = ItemBuffer.CopyOf(_sourceItems, reuse);
            return true;
        }
        if (!MarshalsCrossThreadChanges)
        {
            copy = ItemBuffer.CopyOf(_sourceItems, reuse);
            return true;
        }
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                copy = ItemBuffer.CopyOf(_sourceItems, reuse);
                return true;
            }
            catch (Exception ex) when (IsTornRead(ex))
            {
                reuse = null;
            }
        }
        copy = null!;
        return false;
    }

    /// <summary>An exception a collection that is not thread-safe throws when read during another thread's change.</summary>
    private static bool IsTornRead(Exception ex) =>
        ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NullReferenceException;

    /// <summary>
    /// Observe the items of the bound collection, holding <see cref="CollectionSyncRoot"/> in
    /// <see cref="KumikoCrossThreadChanges.Marshal"/> mode. A read that another thread's change broke schedules an
    /// update, which observes the items again.
    /// </summary>
    private void SubscribeToItemPropertyChanged()
    {
        var root = CrossThreadLock;
        if (root != null)
        {
            lock (root) SubscribeToItemPropertyChanged(_sourceItems);
            return;
        }
        if (!MarshalsCrossThreadChanges)
        {
            SubscribeToItemPropertyChanged(_sourceItems);
            return;
        }
        try
        {
            SubscribeToItemPropertyChanged(_sourceItems);
        }
        catch (Exception ex) when (IsTornRead(ex))
        {
            MarkCrossThreadChange();
        }
    }

    /// <summary>Observe <c>PropertyChanged</c> of every item of <paramref name="items"/>.</summary>
    private void SubscribeToItemPropertyChanged(IList items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is INotifyPropertyChanged inpc)
                TrackItem(inpc);
        }
    }

    /// <summary>
    /// A scope that holds <see cref="CollectionSyncRoot"/> (in <see cref="KumikoCrossThreadChanges.Marshal"/> mode)
    /// while the source itself reads or changes the bound collection.
    /// </summary>
    private CollectionLockScope LockCollection() => new(CrossThreadLock);

    private readonly struct CollectionLockScope : IDisposable
    {
        private readonly object? _root;

        public CollectionLockScope(object? root)
        {
            _root = root;
            if (root != null) Monitor.Enter(root);
        }

        public void Dispose()
        {
            if (_root != null) Monitor.Exit(_root);
        }
    }
}
