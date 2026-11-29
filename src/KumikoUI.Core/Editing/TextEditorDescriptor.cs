using KumikoUI.Core.Components;

namespace KumikoUI.Core.Editing;

/// <summary>
/// XAML-declarable editor descriptor for text box editors.
/// </summary>
public sealed class TextEditorDescriptor : EditorDescriptor
{
    /// <summary>Restrict to numeric characters only.</summary>
    public bool NumericOnly { get; set; }

    /// <summary>
    /// An input mask (see <see cref="KumikoUI.Core.Models.KumikoColumn.EditorMask"/> for the syntax), or null for none. The
    /// edited value is handed over without the mask's literals.
    /// </summary>
    public string? Mask { get; set; }

    /// <summary>The most characters the editor takes; 0 (the default) for no limit.</summary>
    public int MaxLength { get; set; }

    /// <summary>Creates the text box; a character typed to open the edit replaces the text.</summary>
    /// <param name="context">The cell's value, bounds and the character that opened the edit.</param>
    public override DrawnComponent? CreateEditor(CellEditorContext context)
    {
        var textBox = new DrawnTextBox
        {
            Bounds = context.Bounds,
            NumericOnly = NumericOnly,
            InputMask = Mask,
            MaxLength = MaxLength,
            IsVisible = true,
            Padding = 4f
        };
        textBox.Text = textBox.ApplyInputMask(context.Value?.ToString() ?? string.Empty);
        if (context.InitialCharacter is { } typed)
        {
            // The typed character replaces the value: a change by the user
            textBox.InitialSelectionMode = EditTextSelectionMode.CursorAtEnd;
            if (Mask != null || MaxLength > 0)
                CellEditorFactory.ReplaceWithTyped(textBox, typed);
            else
            {
                textBox.StartTrackingChanges();
                textBox.Text = typed.ToString();
            }
        }
        return textBox;
    }
}
