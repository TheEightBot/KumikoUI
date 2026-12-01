using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Components;

/// <summary>Input masks on the drawn text box (#376): literal auto-insertion, Backspace over literals, paste, composition, the prompt and the stored value.</summary>
public class DrawnTextBoxMaskTests
{
    private static DrawnTextBox Box(string mask, string text = "", Action<DrawnTextBox>? configure = null)
    {
        var box = new DrawnTextBox
        {
            Bounds = new KumikoRect(0, 0, 400, 30),
            Padding = 0,
            InitialSelectionMode = EditTextSelectionMode.CursorAtEnd,
            InputMask = mask,
        };
        configure?.Invoke(box);
        box.Text = box.ApplyInputMask(text);
        box.SetMeasureContext(new RecordingDrawingContext());
        var focus = new DrawnFocusManager();
        focus.Register(box);
        focus.SetFocus(box);
        return box;
    }

    private static void Type(DrawnTextBox box, string text)
    {
        foreach (char c in text)
            box.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Character, Character = c });
    }

    private static void Backspace(DrawnTextBox box) => box.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Backspace });

    [Fact]
    public void TypingDigits_InsertsTheLiteralsBeforeTheNextCharacter()
    {
        var box = Box("###-####");

        Type(box, "555");
        Assert.Equal("555", box.Text); // no dangling literal
        Type(box, "1");
        Assert.Equal("555-1", box.Text);
        Type(box, "234");
        Assert.Equal("555-1234", box.Text);
        Assert.Equal(8, box.CursorPosition);
    }

    [Fact]
    public void TypingACharacterThatDoesNotFit_ChangesNothing()
    {
        var box = Box("###-####");
        Type(box, "5a5");
        Assert.Equal("55", box.Text);

        Type(box, "5-5");           // the literal itself is skipped, not doubled
        Assert.Equal("555-5", box.Text);
    }

    [Fact]
    public void TheMaskIsFull_FurtherInputIsIgnored()
    {
        var box = Box("##", "12");
        Type(box, "3");
        Assert.Equal("12", box.Text);
    }

    [Fact]
    public void LetterAndAnyPositions_AndEscapedLiterals()
    {
        var box = Box(@"AA\#-*");
        Type(box, "a1b");
        Assert.Equal("ab", box.Text);
        Type(box, "x");
        Assert.Equal("ab#-x", box.Text);
    }

    [Fact]
    public void Backspace_OverALiteral_DeletesThePrecedingInputCharacter()
    {
        var box = Box("###-####", "5551234");
        Assert.Equal("555-1234", box.Text);
        box.SetSelection(4, 4); // right after the dash

        Backspace(box);

        Assert.Equal("551-234", box.Text);
        Assert.Equal(2, box.CursorPosition);
    }

    [Fact]
    public void Backspace_AtTheEnd_RemovesTheLiteralWithItsCharacter()
    {
        var box = Box("###-####", "5551");
        Assert.Equal("555-1", box.Text);

        Backspace(box);
        Assert.Equal("555", box.Text);
        Backspace(box);
        Assert.Equal("55", box.Text);
    }

    [Fact]
    public void Backspace_AtTheStart_OrWithOnlyLiteralsBefore_DoesNothing()
    {
        var box = Box("(###", "123");
        Assert.Equal("(123", box.Text);
        box.SetSelection(1, 1);
        Backspace(box);
        Assert.Equal("(123", box.Text);
        box.SetSelection(0, 0);
        Backspace(box);
        Assert.Equal("(123", box.Text);
    }

    [Fact]
    public void Delete_OverALiteral_DeletesTheNextInputCharacter()
    {
        var box = Box("###-####", "5551234");
        box.SetSelection(3, 3);

        box.OnKeyDown(new KumikoKeyEventArgs { Key = KumikoKey.Delete });

        Assert.Equal("555-234", box.Text);
        Assert.Equal(3, box.CursorPosition);
    }

    [Fact]
    public void TypingInTheMiddle_ShiftsTheRest_UntilTheMaskIsFull()
    {
        var box = Box("###-####", "555123");
        Assert.Equal("555-123", box.Text);
        box.SetSelection(3, 3);

        Type(box, "9");
        Assert.Equal("555-9123", box.Text);
        Assert.Equal(5, box.CursorPosition);

        Type(box, "8");   // would push a digit out of the mask
        Assert.Equal("555-9123", box.Text);
    }

    [Fact]
    public void Paste_RunsTheSamePass_AndDropsWhatDoesNotFit()
    {
        var box = Box("(###) ###-####");

        box.PasteText("(555) 123-4567 ext 9");

        Assert.Equal("(555) 123-4567", box.Text);
        Assert.True(box.IsMaskComplete);
    }

    [Fact]
    public void Paste_OverASelection_ReplacesIt()
    {
        var box = Box("###-####", "5551234");
        box.SelectAll();

        box.PasteText("9990000");

        Assert.Equal("999-0000", box.Text);
    }

    [Fact]
    public void ACommittedComposition_GoesThroughTheMask()
    {
        var box = Box("###-####");

        ((ITextInputSession)box).SetComposition("5551", 4);
        ((ITextInputSession)box).CommitComposition();

        Assert.Equal("555-1", box.Text);
        Assert.Equal(5, box.CursorPosition);
    }

    [Fact]
    public void ACommittedComposition_DropsCharactersThatDoNotFit()
    {
        var box = Box("###");

        ((ITextInputSession)box).SetComposition("1あ2", 3);
        ((ITextInputSession)box).CommitComposition();

        Assert.Equal("12", box.Text);
    }

    [Fact]
    public void Undo_RestoresTheTextBeforeTheMaskedPaste()
    {
        var box = Box("###-####");
        box.PasteText("5551234");
        Assert.Equal("555-1234", box.Text);

        box.Undo();

        Assert.Equal(string.Empty, box.Text);
    }

    [Fact]
    public void TheInputValidator_SeesTheMaskedCandidate()
    {
        var seen = new List<string>();
        var box = Box("###-####", configure: b => b.InputValidator = text => { seen.Add(text); return !text.EndsWith('9'); });

        Type(box, "5559");

        Assert.Equal("555", box.Text);
        Assert.Equal(new[] { "5", "55", "555", "555-9" }, seen);
    }

    [Fact]
    public void MaxLength_AppliesToTheMaskedText()
    {
        var box = Box("######", configure: b => b.MaxLength = 3);
        Type(box, "12345");
        Assert.Equal("123", box.Text);
    }

    [Fact]
    public void NumericOnly_StillFiltersBeforeTheMask()
    {
        var box = Box("**-**", configure: b => b.NumericOnly = true);
        Type(box, "a1b2");
        Assert.Equal("12", box.Text);
    }

    [Fact]
    public void TheValue_IsTheTypedCharacters_UnlessTheLiteralsAreKept()
    {
        var box = Box("(###) ###-####", "5551234567");
        Assert.Equal("(555) 123-4567", box.Text);
        Assert.Equal("5551234567", box.MaskValue);
        Assert.Equal("5551234567", ((IValueEditor)box).Value);

        box.InputMaskIncludesLiterals = true;
        Assert.Equal("(555) 123-4567", ((IValueEditor)box).Value);
    }

    [Fact]
    public void IsMaskComplete_NeedsEveryInputPosition()
    {
        var box = Box("###-####", "555123");
        Assert.False(box.IsMaskComplete);
        Type(box, "4");
        Assert.True(box.IsMaskComplete);
        Assert.True(Box(string.Empty).IsMaskComplete); // an empty mask is no mask
    }

    [Theory]
    [InlineData("###-####", true)]
    [InlineData("(###) ###", true)]
    [InlineData("AA-###", false)]
    [InlineData("###*", false)]
    [InlineData("---", false)]
    public void PrefersNumericKeyboard_ForADigitOnlyMask(string mask, bool expected)
    {
        Assert.Equal(expected, Box(mask).PrefersNumericKeyboard);
    }

    [Fact]
    public void PrefersNumericKeyboard_ForNumericOnlyToo()
    {
        Assert.True(new DrawnTextBox { NumericOnly = true }.PrefersNumericKeyboard);
        Assert.False(new DrawnTextBox().PrefersNumericKeyboard);
    }

    [Fact]
    public void TheUnfilledPositions_AreDrawnWithThePromptCharacter()
    {
        var box = Box("(###) ##", "55", b => b.MaskPromptChar = '*');
        var ctx = new RecordingDrawingContext();

        box.OnDraw(ctx);

        Assert.Single(ctx.TextsEqual("(55"));
        Assert.Single(ctx.TextsEqual("*) **"));
    }

    [Fact]
    public void ThePrompt_IsNotDrawnWhenFull_OrWhileComposing()
    {
        var full = Box("##", "12");
        var ctx = new RecordingDrawingContext();
        full.OnDraw(ctx);
        Assert.Single(ctx.Texts);

        var composing = Box("###");
        ((ITextInputSession)composing).SetComposition("1", 1);
        ctx = new RecordingDrawingContext();
        composing.OnDraw(ctx);
        Assert.DoesNotContain(ctx.Texts, t => t.Text!.Contains('_'));
    }

    [Fact]
    public void WithoutAMask_BehaviorIsUnchanged()
    {
        var box = Box(string.Empty);
        box.InputMask = null;
        Type(box, "a-b");
        Assert.Equal("a-b", box.Text);
        Assert.Equal("a-b", ((IValueEditor)box).Value);
    }
}
