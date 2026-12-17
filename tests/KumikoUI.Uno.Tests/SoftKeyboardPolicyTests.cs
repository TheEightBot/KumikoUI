using KumikoUI.Uno.Input;

namespace KumikoUI.Uno.Tests;

/// <summary>The host's soft keyboard rule when Core asks for keyboard focus (#275).</summary>
public class SoftKeyboardPolicyTests
{
    [Fact]
    public void FilterSearchTappedByTouch_WithTheProxyAlreadyFocused_ShowsTheKeyboard()
    {
        // No cell edit, but the search box is Core's active text input: focus did not change, so show explicitly.
        Assert.Equal(SoftKeyboardAction.Show, SoftKeyboardPolicy.Decide(false, true, true, true));
    }

    [Fact]
    public void FilterSearchOpened_WithTheProxyNotFocused_LeavesItToTheFocusChange()
    {
        Assert.Equal(SoftKeyboardAction.None, SoftKeyboardPolicy.Decide(false, true, false, true));
    }

    [Fact]
    public void MouseOrPen_NeverShowsTheKeyboard()
    {
        Assert.Equal(SoftKeyboardAction.None, SoftKeyboardPolicy.Decide(false, true, true, false));
    }

    [Fact]
    public void TextEditor_WithTheProxyFocusedByTouch_ShowsTheKeyboard()
    {
        Assert.Equal(SoftKeyboardAction.Show, SoftKeyboardPolicy.Decide(true, true, true, true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditorWithoutTextInput_HidesTheKeyboard(bool proxyHadFocus)
    {
        Assert.Equal(SoftKeyboardAction.Hide, SoftKeyboardPolicy.Decide(true, false, proxyHadFocus, true));
    }

    [Fact]
    public void EditorWithoutTextInput_OpenedByTouch_KeepsTheFocusOffTheTextBox()
    {
        // Focusing the proxy text box raises the soft keyboard on iOS, and hiding it again afterwards does not work
        // there: a picker, date picker or combo box opened by touch takes the focus on the grid instead.
        Assert.True(SoftKeyboardPolicy.FocusesGridInstead(isEditing: true, hasActiveTextInput: false, lastPointerWasTouch: true));
    }

    [Theory]
    [InlineData(true, true, true)]   // a text editor needs the text box
    [InlineData(true, false, false)] // a mouse or hardware keyboard raises no soft keyboard, and typed entry needs the text box
    [InlineData(false, false, true)] // no edit: the text box takes keys for type-to-edit
    [InlineData(false, true, true)]  // the filter search box
    public void OtherwiseTheTextBoxTakesTheFocus(bool isEditing, bool hasActiveTextInput, bool lastPointerWasTouch)
    {
        Assert.False(SoftKeyboardPolicy.FocusesGridInstead(isEditing, hasActiveTextInput, lastPointerWasTouch));
    }
}
