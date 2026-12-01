using System.Collections;
using System.Diagnostics;

namespace KumikoUI.Core.Components;

// Auto-complete (#377): the items come from an asynchronous provider that is asked for the typed text once typing pauses.
// Each new text cancels the request before it, and a request's results only replace the list while it is the latest one.
public sealed partial class DrawnComboBox
{
    private CancellationTokenSource? _searchCts;
    private int _searchGeneration;
    private bool _isSearching;
    private bool _searchAnswered;
    private bool _searchFailed;

    /// <summary>
    /// Looks up the items for the typed text, for an auto-complete combo box: the list a large or remote lookup cannot load
    /// up front. It is called on the UI thread with the text and a token, once typing pauses for <see cref="SearchDelay"/>
    /// and the text has at least <see cref="MinimumSearchLength"/> characters; its result replaces <see cref="Items"/>,
    /// read with the same paths and selectors as <see cref="SetItemsFromSource"/> (and <see cref="DropdownColumns"/>).
    /// </summary>
    /// <remarks>
    /// <para>Do the slow work asynchronously (an HTTP call, a database query) so the UI thread is not blocked. Typing
    /// again, or closing the drop-down, cancels the token; results of a request that is no longer the latest are dropped,
    /// so an answer that arrives late never replaces a newer one. The results are listed as they are: the provider does
    /// the matching, <see cref="IsFilterable"/> does not narrow them further.</para>
    /// <para>The delay and the results come back to the UI thread through the <see cref="SynchronizationContext"/> of
    /// the thread that typed; without one (a unit test), the search starts at once and its results apply on the thread
    /// that completes the task. While a request runs, an empty list shows <see cref="Models.KumikoStrings.ComboBoxSearching"/>;
    /// no results, or a provider that throws, show <see cref="Models.KumikoStrings.ComboBoxNoMatches"/> (the exception is
    /// written to <see cref="Trace"/>).</para>
    /// <para>The selected value survives a search: when the new items do not include it, it stays selected (see
    /// <see cref="SelectedIndex"/>) until the user picks one. In a grid, set from
    /// <see cref="Models.KumikoColumn.EditorItemsProvider"/>.</para>
    /// </remarks>
    public Func<string, CancellationToken, Task<IEnumerable>>? ItemsProvider
    {
        get => _itemsProvider;
        set
        {
            if (ReferenceEquals(_itemsProvider, value)) return;
            CancelSearch();
            _itemsProvider = value;
            _filteredItems = null;
        }
    }
    private Func<string, CancellationToken, Task<IEnumerable>>? _itemsProvider;

    /// <summary>
    /// The fewest typed characters that start an <see cref="ItemsProvider"/> search; shorter text leaves the list as it
    /// is. Zero also searches for the empty text when the drop-down opens. Default: 1.
    /// </summary>
    public int MinimumSearchLength { get; set; } = 1;

    /// <summary>
    /// How long typing must pause before an <see cref="ItemsProvider"/> search starts; zero or less searches on every
    /// keystroke. Default: 250 milliseconds.
    /// </summary>
    public TimeSpan SearchDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Whether an <see cref="ItemsProvider"/> search is waiting for typing to pause or for its results.</summary>
    public bool IsSearching => _isSearching;

    /// <summary>
    /// The row the drop-down shows instead of an empty list: "Searching..." while a search runs, "No matches" once the
    /// typed text found nothing; null for no row.
    /// </summary>
    private string? StatusText
    {
        get
        {
            if (ItemsProvider != null)
            {
                if (_isSearching) return _strings.ComboBoxSearching;
                return _searchAnswered || _searchFailed ? _strings.ComboBoxNoMatches : null;
            }
            return IsFilterable && _filterText.Length > 0 ? _strings.ComboBoxNoMatches : null;
        }
    }

    /// <summary>Ask the provider for the typed text once typing pauses, canceling the request before it.</summary>
    private void ScheduleSearch()
    {
        CancelSearch();
        var provider = ItemsProvider;
        string text = _filterText;
        if (provider == null || text.Length < MinimumSearchLength) return;

        var cts = new CancellationTokenSource();
        var token = cts.Token;
        int generation = _searchGeneration;
        _searchCts = cts;
        _isSearching = true;

        var context = SynchronizationContext.Current;
        if (SearchDelay <= TimeSpan.Zero || context == null)
        {
            StartSearch(provider, text, generation, context, token);
            return;
        }

        Task.Delay(SearchDelay, token).ContinueWith(
            delay =>
            {
                if (delay.IsCanceled) return;
                context.Post(_ => StartSearch(provider, text, generation, context, token), null);
            },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>Call the provider (on the UI thread), and apply its results there when it answers.</summary>
    private void StartSearch(Func<string, CancellationToken, Task<IEnumerable>> provider, string text, int generation,
        SynchronizationContext? context, CancellationToken token)
    {
        if (generation != _searchGeneration || token.IsCancellationRequested) return;

        Task<IEnumerable>? task;
        try
        {
            task = provider(text, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            CompleteSearch(generation, null, ex);
            return;
        }

        if (task == null)
        {
            CompleteSearch(generation, Array.Empty<object>(), null);
            return;
        }

        if (task.IsCompleted)
        {
            Finish(task);
            return;
        }

        task.ContinueWith(
            t =>
            {
                if (context != null) context.Post(_ => Finish(t), null);
                else Finish(t);
            },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        void Finish(Task<IEnumerable> t)
        {
            if (t.IsCanceled)
            {
                if (generation != _searchGeneration) return;
                _isSearching = false;
                InvalidateVisual();
            }
            else if (t.IsFaulted)
                CompleteSearch(generation, null, t.Exception!.GetBaseException());
            else
                CompleteSearch(generation, t.Result, null);
        }
    }

    /// <summary>
    /// A search answered: when it is still the latest, its results replace the items (keeping the selection) and the
    /// first is highlighted; a failure lists nothing. A screen reader hears the first item, or that nothing matched.
    /// </summary>
    private void CompleteSearch(int generation, IEnumerable? results, Exception? error)
    {
        if (generation != _searchGeneration) return; // stale: a newer search, or the drop-down closed

        _searchCts = null;
        _isSearching = false;
        _searchAnswered = true;
        _searchFailed = error != null;

        var selected = SelectedItem;
        _items.Clear();
        _filteredItems = null;
        if (results != null)
        {
            try
            {
                AddItemsFromSource(results);
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
            {
                _items.Clear();
                _searchFailed = true;
                error = ex;
            }
        }
        if (error != null)
            Trace.TraceWarning("KumikoUI: the combo box items provider failed for \"{0}\": {1}", _filterText, error);

        // The selected value survives: the new item that has it, or the same item kept outside the list
        int index = selected == null ? -1 : IndexOfValue(selected.Value);
        _selectedIndex = index;
        _retainedSelection = index < 0 ? selected : null;

        _highlightedIndex = _items.Count > 0 ? 0 : -1;
        DropdownScrollOffset = 0;
        InvalidateVisual();

        Announce(_items.Count > 0 ? AccessibleText(_items[0]) : _strings.ComboBoxNoMatches);
    }

    /// <summary>Cancel the pending search, if any: its results, when they come, are dropped.</summary>
    private void CancelSearch()
    {
        _searchGeneration++;
        _isSearching = false;
        _searchAnswered = false;
        _searchFailed = false;
        var cts = _searchCts;
        _searchCts = null;
        cts?.Cancel();
    }
}
