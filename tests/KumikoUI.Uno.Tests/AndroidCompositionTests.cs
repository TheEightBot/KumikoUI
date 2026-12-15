using KumikoUI.Core.Components;
using KumikoUI.Core.Rendering;
using KumikoUI.Uno.Input;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Composition the way Uno's Android head reports it: the input method edits the platform's own copy of the text, the
/// text box raises its composition event while it still holds the text and caret from before, and takes both after it.
/// </summary>
public class AndroidCompositionTests
{
    /// <summary>The hidden text box and the Android input connection behind it, in the order Uno 7 does things.</summary>
    private sealed class AndroidTextBox : IKumikoTextInputProxy
    {
        private string _platformText = "";
        private int _platformStart, _platformLength;
        private (int Start, int Length)? _marked; // the composed text in the platform's copy
        private bool _applying;

        public KumikoTextInputAdapter Adapter { get; set; } = null!;
        public string Text { get; private set; } = "";
        public int SelectionStart { get; private set; }
        public int SelectionLength { get; private set; }
        public bool IsChangingText { get; private set; }

        public void SetTextAndSelection(string text, int selectionStart, int selectionLength)
        {
            Assert.False(IsChangingText, "The proxy was written while it was raising its own text change.");
            bool changed = Text != text;
            Text = text;
            SelectionStart = selectionStart;
            SelectionLength = selectionLength;
            if (changed) Adapter.OnProxyTextChanged();
            if (_applying) return;
            // The text box tells the platform, which drops what the input method has just done
            if (_platformText != text) _marked = null;
            (_platformText, _platformStart, _platformLength) = (text, selectionStart, selectionLength);
        }

        /// <summary><c>setComposingText</c>.</summary>
        public void Compose(string text)
        {
            bool started = _marked == null;
            int start = Replace(text);
            _marked = (start, text.Length);
            if (started) Adapter.OnCompositionStarted(SelectionStart, SelectionLength);
            Adapter.OnCompositionChanged(start, text.Length);
            Apply();
        }

        /// <summary><c>commitText</c>.</summary>
        public void Commit(string text)
        {
            bool composing = _marked != null;
            Replace(text);
            _marked = null;
            if (composing) Adapter.OnCompositionEnded();
            Apply();
        }

        private int Replace(string text)
        {
            var (start, length) = _marked ?? (_platformStart, _platformLength);
            _platformText = _platformText.Remove(start, length).Insert(start, text);
            (_platformStart, _platformLength) = (start + text.Length, 0);
            return start;
        }

        private void Apply()
        {
            _applying = true;
            if (Text != _platformText)
            {
                Text = _platformText;
                IsChangingText = true;
                Adapter.OnProxyTextChanged();
                IsChangingText = false;
            }
            (SelectionStart, SelectionLength) = (_platformStart, _platformLength);
            _applying = false;
            Adapter.Sync(); // queued by the host
        }
    }

    private static (DrawnTextBox Box, AndroidTextBox Proxy) Editor(string text)
    {
        var box = new DrawnTextBox { Text = text, Bounds = new KumikoRect(0, 0, 200, 24) };
        var proxy = new AndroidTextBox();
        proxy.Adapter = new KumikoTextInputAdapter(proxy, new TextBoxTarget(box));
        box.SetSelection(text.Length, text.Length);
        proxy.Adapter.Sync();
        return (box, proxy);
    }

    [Fact]
    public void Japanese_ASecondWord_GoesBehindTheFirst()
    {
        var (box, proxy) = Editor("");

        foreach (string text in new[] { "に", "にほ", "にほん", "日本" })
        {
            proxy.Compose(text);
            Assert.Equal(text, box.Text);
        }
        proxy.Commit("日本");
        proxy.Compose("ご");
        proxy.Commit("語");

        Assert.Equal("日本語", box.Text);
        Assert.Equal("日本語", proxy.Text);
        Assert.Equal(3, box.CursorPosition);
    }

    [Theory]
    [InlineData("", "one two")]
    [InlineData("a ", "a one two")]
    public void LatinWords_ComposedLetterByLetter_StayInOrder(string before, string expected)
    {
        var (box, proxy) = Editor(before);

        foreach (string text in new[] { "o", "on", "one" }) proxy.Compose(text);
        proxy.Commit("one");
        proxy.Commit(" ");
        foreach (string text in new[] { "t", "tw", "two" }) proxy.Compose(text);
        proxy.Commit("two");

        Assert.Equal(expected, box.Text);
        Assert.Equal(expected.Length, box.CursorPosition);
    }

    [Fact]
    public void ACorrectionThatShortensTheWord_LeavesTheCaretBehindIt()
    {
        var (box, proxy) = Editor("");

        foreach (string text in new[] { "t", "th", "thh", "thhe", "the" }) proxy.Compose(text);
        proxy.Commit("the");
        proxy.Commit(" ");
        proxy.Compose("e");
        proxy.Commit("end");

        Assert.Equal("the end", box.Text);
        Assert.Equal(7, box.CursorPosition);
    }

    [Fact]
    public void TheEditorsCaret_FollowsWhatIsComposed()
    {
        var (box, proxy) = Editor("ab");

        for (int i = 1; i <= 3; i++)
        {
            proxy.Compose("にほん"[..i]);
            Assert.Equal(2 + i, box.CursorPosition);
        }
    }
}
