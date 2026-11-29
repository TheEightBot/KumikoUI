using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// Input masks, validators, formatters and maximum lengths on the Text and Numeric columns' editors (#376),
/// from the column to the committed value.
/// </summary>
public class MaskedEditorTests
{
    private static readonly KumikoRect Bounds = new(0, 0, 200, 30);

    private sealed class Row
    {
        public string? Phone { get; set; }
        public long Code { get; set; }
        public string? Part { get; set; }
    }

    private sealed class Fixture
    {
        public Row Item { get; } = new();
        public KumikoSource Source { get; } = new() { Culture = CultureInfo.InvariantCulture };
        public EditSession Session { get; } = new();
        public KumikoColumn Phone { get; } = new()
        {
            Header = "Phone", PropertyName = nameof(Row.Phone), ColumnType = KumikoColumnType.Text, EditorMask = "(###) ###-####",
        };
        public KumikoColumn Code { get; } = new()
        {
            Header = "Code", PropertyName = nameof(Row.Code), ColumnType = KumikoColumnType.Numeric, EditorMask = "###-###",
        };
        public KumikoColumn Part { get; } = new()
        {
            Header = "Part", PropertyName = nameof(Row.Part), ColumnType = KumikoColumnType.Text,
        };

        public Fixture()
        {
            Source.SetColumns(new[] { Phone, Code, Part });
            Source.SetItems(new[] { Item });
        }

        public bool Begin(KumikoColumn column, char? initial = null) =>
            Session.BeginEdit(0, Source.Columns.ToList().IndexOf(column), column, Source, Bounds, initial);

        public DrawnTextBox Box => (DrawnTextBox)Session.ActiveEditor!;

        public void Type(string text)
        {
            foreach (char c in text)
                Session.HandleKeyEvent(new KumikoKeyEventArgs { Key = KumikoKey.Character, Character = c });
        }
    }

    [Theory]
    [InlineData("_", '_')]
    [InlineData("", '_')]
    [InlineData("*", '*')]
    [InlineData("ab", 'a')]
    public void ThePromptCharIsTheFirstCharacterOfTheString_OrTheDefault(string prompt, char expected)
    {
        var f = new Fixture();
        f.Phone.EditorMaskPromptChar = prompt;

        f.Begin(f.Phone);

        Assert.Equal(expected, f.Box.MaskPromptChar);
    }

    [Fact]
    public void TheColumnSettings_ReachTheTextBox_OfTextAndNumericColumns()
    {
        var f = new Fixture();
        f.Phone.EditorMaskPromptChar = ".";
        f.Phone.EditorMaxLength = 20;
        f.Phone.EditorMaskIncludesLiterals = true;
        Func<string, bool> validator = _ => true;
        Func<string, string> formatter = s => s;
        f.Phone.EditorInputValidator = validator;
        f.Phone.EditorOutputFormatter = formatter;

        f.Begin(f.Phone);
        var box = f.Box;
        Assert.Equal("(###) ###-####", box.InputMask);
        Assert.Equal('.', box.MaskPromptChar);
        Assert.Equal(20, box.MaxLength);
        Assert.True(box.InputMaskIncludesLiterals);
        Assert.Same(validator, box.InputValidator);
        Assert.Same(formatter, box.OutputFormatter);
        f.Session.CancelEdit();

        f.Begin(f.Code);
        Assert.Equal("###-###", f.Box.InputMask);
        Assert.True(f.Box.NumericOnly);
    }

    [Fact]
    public void ATypedMaskedValue_IsCommittedWithoutItsLiterals_ByDefault()
    {
        var f = new Fixture();
        f.Begin(f.Phone);

        f.Type("5551234567");
        Assert.Equal("(555) 123-4567", f.Box.Text);

        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.Equal("5551234567", f.Item.Phone);
    }

    [Fact]
    public void ATypedMaskedValue_KeepsItsLiterals_WhenAsked()
    {
        var f = new Fixture();
        f.Phone.EditorMaskIncludesLiterals = true;
        f.Begin(f.Phone);

        f.Type("5551234567");
        f.Session.CommitEdit(f.Source);

        Assert.Equal("(555) 123-4567", f.Item.Phone);
    }

    [Fact]
    public void ANumericColumnWithAMask_GetsItsDigits()
    {
        var f = new Fixture();
        f.Begin(f.Code);

        f.Type("123456");
        Assert.Equal("123-456", f.Box.Text);
        Assert.True(f.Session.CommitEdit(f.Source));

        Assert.Equal(123456L, f.Item.Code);
    }

    [Fact]
    public void AnIncompleteMaskedValue_IsRefused_WithTheLocalizedMessage()
    {
        var f = new Fixture();
        f.Source.Strings = new KumikoStrings { EnterCompleteValue = "Bitte vollständig." };
        f.Begin(f.Phone);
        KumikoStrings? shown = null;
        string? message = null;
        f.Session.ValidationFailed += (_, e) => { message = e.Result.ErrorMessage; shown = f.Source.Strings; };

        f.Type("555");
        bool committed = f.Session.CommitEdit(f.Source);

        Assert.False(committed);
        Assert.True(f.Session.IsEditing);
        Assert.Null(f.Item.Phone);
        Assert.Equal("Bitte vollständig.", message);
        Assert.False(f.Session.CurrentValidation!.IsValid);
        Assert.NotNull(shown);
    }

    [Fact]
    public void TheDefaultMessage_IsEnterACompleteValue()
    {
        var f = new Fixture();
        f.Begin(f.Phone);
        f.Type("555");

        f.Session.CommitEdit(f.Source);

        Assert.Equal("Enter a complete value.", f.Session.CurrentValidation!.ErrorMessage);
    }

    [Fact]
    public void ACompleteValue_AfterARefusal_Commits()
    {
        var f = new Fixture();
        f.Begin(f.Phone);
        f.Type("555");
        Assert.False(f.Session.CommitEdit(f.Source));

        f.Type("1234567");

        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.Equal("5551234567", f.Item.Phone);
    }

    [Fact]
    public void ClearingAMaskedValue_IsNotIncomplete()
    {
        var f = new Fixture();
        f.Item.Phone = "5551234567";
        f.Begin(f.Phone);
        Assert.Equal("(555) 123-4567", f.Box.Text);

        f.Box.SelectAll();
        f.Session.HandleKeyEvent(new KumikoKeyEventArgs { Key = KumikoKey.Backspace });

        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.True(string.IsNullOrEmpty(f.Item.Phone));
    }

    [Fact]
    public void AStoredValue_OpensLaidOutByTheMask_AndAnUntouchedEditCommitsNothing()
    {
        var f = new Fixture();
        f.Item.Phone = "5551234567";
        f.Item.Code = 123456;
        int changes = 0;
        f.Session.CellValueChanged += (_, _) => changes++;

        f.Begin(f.Phone);
        Assert.Equal("(555) 123-4567", f.Box.Text);
        Assert.True(f.Session.CommitEdit(f.Source));

        f.Begin(f.Code);
        Assert.Equal("123-456", f.Box.Text);
        Assert.True(f.Session.CommitEdit(f.Source));

        Assert.Equal(0, changes);
        Assert.Equal("5551234567", f.Item.Phone);
    }

    [Fact]
    public void ATypingTriggerCharacter_PassesThroughTheMask()
    {
        var f = new Fixture();
        f.Item.Phone = "5551234567";

        f.Begin(f.Phone, '7');
        Assert.Equal("(7", f.Box.Text);
        f.Session.CancelEdit();

        f.Begin(f.Phone, 'x'); // does not fit: the value stays, the edit is untouched
        Assert.Equal("(555) 123-4567", f.Box.Text);
        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.Equal("5551234567", f.Item.Phone);
    }

    [Fact]
    public void ATypingTriggerCharacter_PassesThroughTheValidator_OnAColumnWithoutAMask()
    {
        var f = new Fixture();
        f.Part.EditorInputValidator = text => !text.StartsWith('x');
        f.Item.Part = "abc";

        f.Begin(f.Part, 'x');
        Assert.Equal("abc", f.Box.Text);
        f.Session.CancelEdit();

        f.Begin(f.Part, 'q');
        Assert.Equal("q", f.Box.Text);
    }

    [Fact]
    public void MaxLengthAndTheOutputFormatter_ApplyToAColumnWithoutAMask()
    {
        var f = new Fixture();
        f.Part.EditorMaxLength = 4;
        f.Part.EditorOutputFormatter = s => s.ToUpperInvariant();
        f.Begin(f.Part);

        f.Type("abcdef");
        Assert.Equal("abcd", f.Box.Text);

        f.Box.IsFocused = false;
        f.Session.CommitEdit(f.Source);
        Assert.Equal("ABCD", f.Item.Part);
    }

    [Fact]
    public void TextEditorDescriptor_ExposesMaskAndMaxLength()
    {
        var descriptor = new TextEditorDescriptor { Mask = "AA-##", MaxLength = 5 };
        var editor = (DrawnTextBox)descriptor.CreateEditor(new CellEditorContext("ab12", Bounds, null, CultureInfo.InvariantCulture))!;

        Assert.Equal("AA-##", editor.InputMask);
        Assert.Equal(5, editor.MaxLength);
        Assert.Equal("ab-12", editor.Text);
    }

    [Fact]
    public void TextEditorDescriptor_TypingTrigger_PassesThroughTheMask()
    {
        var descriptor = new TextEditorDescriptor { Mask = "###" };
        var editor = (DrawnTextBox)descriptor.CreateEditor(new CellEditorContext("123", Bounds, 'z', CultureInfo.InvariantCulture))!;
        Assert.Equal("123", editor.Text);

        editor = (DrawnTextBox)descriptor.CreateEditor(new CellEditorContext("123", Bounds, '9', CultureInfo.InvariantCulture))!;
        Assert.Equal("9", editor.Text);
    }

    [Fact]
    public void ATemplateColumnWithADescriptorMask_IsCheckedForCompleteness()
    {
        var f = new Fixture();
        f.Phone.ColumnType = KumikoColumnType.Template;
        f.Phone.EditorMask = null;
        f.Phone.EditorDescriptor = new TextEditorDescriptor { Mask = "###-####" };
        f.Begin(f.Phone);

        f.Type("555");
        Assert.False(f.Session.CommitEdit(f.Source));

        f.Type("1234");
        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.Equal("5551234", f.Item.Phone);
    }
}
