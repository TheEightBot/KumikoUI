using System.Collections;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;
using static KumikoUI.Core.Tests.Components.ComponentInput;

namespace KumikoUI.Core.Tests.Components;

/// <summary>
/// Auto-complete (#377): the <see cref="DrawnComboBox.ItemsProvider"/> is asked for the typed text, its results replace
/// the items, a newer search cancels the older one and stale answers are dropped, the search rows, failures, the
/// debounce on the UI thread, and the current value surviving a search.
/// </summary>
public partial class DrawnComboBoxTests
{
    /// <summary>A provider whose answers the test gives, in any order: each call waits on its own task.</summary>
    private sealed class FakeProvider
    {
        public List<(string Text, CancellationToken Token, TaskCompletionSource<IEnumerable> Answer)> Calls { get; } = new();

        public Task<IEnumerable> Search(string text, CancellationToken token)
        {
            var answer = new TaskCompletionSource<IEnumerable>();
            Calls.Add((text, token, answer));
            return answer.Task;
        }

        public void Answer(int call, params string[] items) => Calls[call].Answer.SetResult(items);
    }

    /// <summary>
    /// Runs the test without a synchronization context (the test runner installs one), so a search starts at once and
    /// its results apply on the thread that completes the provider's task: here, the test's.
    /// </summary>
    private sealed class NoUiContext : IDisposable
    {
        private readonly SynchronizationContext? _previous = SynchronizationContext.Current;

        public NoUiContext() => SynchronizationContext.SetSynchronizationContext(null);

        public void Dispose() => SynchronizationContext.SetSynchronizationContext(_previous);
    }

    private static DrawnComboBox AutoComplete(FakeProvider provider, int minimumLength = 1)
    {
        var combo = new DrawnComboBox
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            ItemsProvider = provider.Search,
            MinimumSearchLength = minimumLength,
            SearchDelay = TimeSpan.FromMilliseconds(250), // no synchronization context in a test: searches at once
        };
        combo.OpenDropdown();
        return combo;
    }

    private static void Type(DrawnComboBox combo, string text)
    {
        foreach (char c in text) combo.Key(KumikoKey.Character, c);
    }

    [Fact]
    public void Typing_AsksTheProvider_AndItsResultsReplaceTheItems()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = AutoComplete(provider);
        combo.AddItem("Before");

        Type(combo, "ac");
        Assert.Equal(new[] { "a", "ac" }, provider.Calls.Select(c => c.Text));
        Assert.True(combo.IsSearching);

        provider.Answer(1, "Acme", "Acorn");

        Assert.False(combo.IsSearching);
        Assert.Equal(new[] { "Acme", "Acorn" }, combo.Items.Select(i => i.DisplayText));
        Assert.Equal(new KumikoRect(0, 30, 200, 2 * ItemH), combo.GetDropdownBounds());
        combo.Key(KumikoKey.Enter); // the first result is highlighted
        Assert.Equal("Acme", combo.SelectedText);
    }

    [Fact]
    public void ANewerSearch_CancelsTheOlderOne_AndAStaleAnswerNeverReplacesTheNewerOne()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = AutoComplete(provider);

        Type(combo, "ab");
        Assert.True(provider.Calls[0].Token.IsCancellationRequested);
        Assert.False(provider.Calls[1].Token.IsCancellationRequested);

        provider.Answer(1, "Abbey");
        provider.Answer(0, "Apple", "Avocado"); // the older search answers last

        Assert.Equal(new[] { "Abbey" }, combo.Items.Select(i => i.DisplayText));
    }

    [Fact]
    public void ClosingTheDropdown_CancelsTheSearch_AndDropsItsResults()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = AutoComplete(provider);
        Type(combo, "x");

        combo.Key(KumikoKey.Escape);
        Assert.True(provider.Calls[0].Token.IsCancellationRequested);
        Assert.False(combo.IsSearching);

        provider.Answer(0, "Xylophone");
        Assert.Empty(combo.Items);
    }

    [Fact]
    public void TextShorterThanTheMinimum_DoesNotSearch_AndZeroSearchesWhenTheDropdownOpens()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = AutoComplete(provider, minimumLength: 3);

        Type(combo, "ab");
        Assert.Empty(provider.Calls);
        Type(combo, "c");
        Assert.Equal("abc", Assert.Single(provider.Calls).Text);

        var onOpen = new FakeProvider();
        AutoComplete(onOpen, minimumLength: 0);
        Assert.Equal("", Assert.Single(onOpen.Calls).Text);
    }

    [Fact]
    public void SearchRows_SearchingWhileItRuns_NoMatchesWhenItFindsNothing()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = AutoComplete(provider);
        combo.Strings = KumikoStrings.Default with { ComboBoxSearching = "Suche...", ComboBoxNoMatches = "Keine Treffer" };
        var heard = new List<string>();
        combo.AnnouncementRequested += heard.Add;

        Type(combo, "q");
        Assert.Single(Draw(combo).TextsEqual("Suche..."));
        Assert.Equal(ItemH, combo.GetDropdownBounds().Height);

        provider.Answer(0);
        var ctx = Draw(combo);
        Assert.Single(ctx.TextsEqual("Keine Treffer"));
        Assert.Empty(ctx.TextsEqual("Suche..."));
        Assert.Equal("Keine Treffer", heard.Last());

        // Enter waits while a search runs, and with nothing found it is an error
        Type(combo, "u");
        Assert.True(combo.Key(KumikoKey.Enter));
        Assert.Equal(ValidationState.None, combo.Validation);
        provider.Answer(1);
        Assert.True(combo.Key(KumikoKey.Enter));
        Assert.Equal(ValidationState.Error, combo.Validation);
        Assert.True(combo.IsDropdownOpen);
    }

    [Fact]
    public void AProviderThatFails_ShowsNoMatches_AndDoesNotThrow()
    {
        using var noContext = new NoUiContext();
        var combo = new DrawnComboBox { Bounds = new KumikoRect(0, 0, 200, 30) };
        combo.ItemsProvider = (text, _) => text == "t"
            ? throw new InvalidOperationException("offline")
            : Task.FromException<IEnumerable>(new TimeoutException());
        combo.OpenDropdown();

        Type(combo, "t");
        Assert.Single(Draw(combo).TextsEqual("No matches"));
        Type(combo, "x");
        Assert.Single(Draw(combo).TextsEqual("No matches"));
        Assert.False(combo.IsSearching);
    }

    [Fact]
    public void AProviderThatCancelsItself_EndsTheSearch()
    {
        using var noContext = new NoUiContext();
        var combo = new DrawnComboBox { Bounds = new KumikoRect(0, 0, 200, 30) };
        combo.ItemsProvider = (_, _) => Task.FromCanceled<IEnumerable>(new CancellationToken(true));
        combo.OpenDropdown();

        Type(combo, "a");

        Assert.False(combo.IsSearching);
    }

    [Fact]
    public void Results_AreReadWithThePathsSelectorsAndColumns()
    {
        using var noContext = new NoUiContext();
        var combo = new DrawnComboBox
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            DisplaySelector = o => ((Customer)o).Name,
            ValueSelector = o => ((Customer)o).Id,
            ItemsProvider = (text, _) => Task.FromResult<IEnumerable>(Customers.Where(c => c.Code.StartsWith(text, StringComparison.OrdinalIgnoreCase))),
        };
        combo.DropdownColumns.Add(new DrawnComboBoxColumn { Header = "Code", MemberPath = "Code" });
        combo.DropdownColumns.Add(new DrawnComboBoxColumn { Header = "Name" });
        var heard = new List<string>();
        combo.AnnouncementRequested += heard.Add;
        combo.OpenDropdown();

        Type(combo, "gl");

        var item = Assert.Single(combo.Items);
        Assert.Equal(2, item.Value);
        Assert.Equal(new[] { "GLOB-002", "Globex" }, item.ColumnTexts);
        Assert.Equal("Code: GLOB-002, Name: Globex", heard.Last());
        Assert.Single(Draw(combo).TextsEqual("GLOB-002"));
    }

    [Fact]
    public void TheCurrentValue_SurvivesTheSearch_UntilTheUserPicksAnItem()
    {
        using var noContext = new NoUiContext();
        var provider = new FakeProvider();
        var combo = new DrawnComboBox { Bounds = new KumikoRect(0, 0, 200, 30), ItemsProvider = provider.Search };
        combo.SetSelectedValue("ACME-001", "Acme Corp");
        combo.StartTrackingChanges();
        var editor = (IValueEditor)combo;

        Assert.Equal(-1, combo.SelectedIndex);
        Assert.Equal("Acme Corp", combo.SelectedText);
        Assert.True(editor.HasValue);

        combo.OpenDropdown();
        Assert.Single(Draw(combo).TextsEqual("Acme Corp")); // the box keeps the value's text until the user types
        Type(combo, "g");
        provider.Answer(0, "GLOB-002");

        // Not among the results: still the value, unchanged
        Assert.Equal("ACME-001", combo.SelectedValue);
        Assert.False(editor.IsDirty);

        // Among the next results: that item, still unchanged
        Type(combo, "x");
        provider.Answer(1, "GLOB-002", "ACME-001");
        Assert.Equal(1, combo.SelectedIndex);
        Assert.False(editor.IsDirty);

        // Escape keeps it; picking another item changes it
        combo.Key(KumikoKey.Escape);
        Assert.Equal("ACME-001", combo.SelectedValue);
        combo.OpenDropdown();
        combo.Key(KumikoKey.Up);
        Assert.Equal("GLOB-002", combo.SelectedValue);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public void SetSelectedValueWithText_SelectsTheItem_WhenOneHasTheValue()
    {
        var combo = Combo();
        combo.SetSelectedValue("C", "ignored");
        Assert.Equal(2, combo.SelectedIndex);

        combo.SetSelectedValue(null, "x");
        Assert.Null(combo.SelectedItem);
    }

    [Fact]
    public async Task Debounce_SearchesOnceTypingPauses_OnTheUiThread_AndAppliesTheResultsThere()
    {
        using var ui = new TestUiThread();
        var providerThreads = new List<int>();
        var texts = new List<string>();
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var combo = ui.Invoke(() =>
        {
            var c = new DrawnComboBox
            {
                Bounds = new KumikoRect(0, 0, 200, 30),
                SearchDelay = TimeSpan.FromMilliseconds(60),
                ItemsProvider = async (text, token) =>
                {
                    providerThreads.Add(Environment.CurrentManagedThreadId);
                    texts.Add(text);
                    await Task.Delay(10, token).ConfigureAwait(false); // the answer comes back on another thread
                    return new[] { text + "-1", text + "-2" };
                },
            };
            c.RedrawRequested += (_, _) =>
            {
                if (c.Items.Count == 2) answered.TrySetResult();
            };
            c.OpenDropdown();
            Type(c, "abc");
            return c;
        });

        await answered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var (items, searching, thread) = ui.Invoke(() => (combo.Items.Select(i => i.DisplayText).ToArray(), combo.IsSearching, Environment.CurrentManagedThreadId));

        Assert.Equal(new[] { "abc" }, texts); // one search, for the text typing paused on
        Assert.All(providerThreads, id => Assert.Equal(ui.ManagedThreadId, id));
        Assert.Equal(new[] { "abc-1", "abc-2" }, items);
        Assert.False(searching);
        Assert.Equal(ui.ManagedThreadId, thread);
    }

    [Fact]
    public void Debounce_TypingWhileItWaits_RestartsIt()
    {
        using var ui = new TestUiThread();
        var texts = new List<string>();
        var combo = ui.Invoke(() =>
        {
            var c = new DrawnComboBox
            {
                Bounds = new KumikoRect(0, 0, 200, 30),
                SearchDelay = TimeSpan.FromMilliseconds(200),
                ItemsProvider = (text, _) => { texts.Add(text); return Task.FromResult<IEnumerable>(new[] { text }); },
            };
            c.OpenDropdown();
            Type(c, "a");
            return c;
        });

        Thread.Sleep(20);
        ui.Invoke(() => Type(combo, "b"));
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (ui.Invoke(() => combo.IsSearching) && DateTime.UtcNow < deadline) Thread.Sleep(10);

        Assert.Equal(new[] { "ab" }, texts);
        Assert.Equal("ab", ui.Invoke(() => combo.Items.Single().DisplayText));
    }
}
