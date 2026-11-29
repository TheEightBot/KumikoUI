using System.Text;
using KumikoUI.Core.Editing;

namespace KumikoUI.Core.Components;

/// <summary>The input-mask half of <see cref="DrawnTextBox"/>: literal auto-insertion, the prompt and the stored value.</summary>
public sealed partial class DrawnTextBox
{
    private enum MaskSlotKind : byte { Literal, Digit, Letter, Any }

    private readonly record struct MaskSlot(MaskSlotKind Kind, char Char);

    private MaskSlot[]? _maskSlots;
    private string? _maskSlotsFor;
    private int _maskInputCount;
    private bool _maskNumeric;

    // The unfilled part of the mask as drawn, cached by what it depends on so a frame builds no string
    private string? _promptCache;
    private string? _promptCacheMask;
    private char _promptCacheChar;
    private int _promptCacheLength = -1;

    /// <summary>
    /// The character drawn in place of each unfilled <see cref="InputMask"/> position while the box is focused
    /// (default '_'). Drawing only: it is never part of <see cref="Text"/>.
    /// </summary>
    public char MaskPromptChar { get; set; } = '_';

    /// <summary>
    /// Whether the value this box hands to an edit session (the <see cref="IValueEditor"/> value) keeps the literals of
    /// <see cref="InputMask"/> (true) or only the characters the user typed (false, the default). <see cref="Text"/>
    /// always holds the literals.
    /// </summary>
    public bool InputMaskIncludesLiterals { get; set; }

    /// <summary>
    /// The characters the user typed, without the literals of <see cref="InputMask"/>; the text itself without a mask.
    /// </summary>
    public string MaskValue
    {
        get
        {
            var slots = GetMaskSlots();
            if (slots == null) return _text;
            var sb = new StringBuilder(_text.Length);
            for (int i = 0; i < _text.Length; i++)
            {
                if (i >= slots.Length || slots[i].Kind != MaskSlotKind.Literal)
                    sb.Append(_text[i]);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Whether every input position of <see cref="InputMask"/> is filled with a character that fits it. True when there is
    /// no mask.
    /// </summary>
    public bool IsMaskComplete
    {
        get
        {
            var slots = GetMaskSlots();
            if (slots == null) return true;
            int inputs = 0;
            for (int i = 0; i < _text.Length; i++)
            {
                if (i >= slots.Length) return false;
                if (slots[i].Kind == MaskSlotKind.Literal) continue;
                if (!Fits(slots[i], _text[i])) return false;
                inputs++;
            }
            return inputs == _maskInputCount;
        }
    }

    /// <summary>
    /// Whether a soft keyboard for this box should be numeric: <see cref="NumericOnly"/>, or an
    /// <see cref="InputMask"/> whose input positions are all digits.
    /// </summary>
    public bool PrefersNumericKeyboard
    {
        get
        {
            if (_numericOnly) return true;
            return GetMaskSlots() != null && _maskInputCount > 0 && _maskNumeric;
        }
    }

    /// <summary>
    /// Formats <paramref name="text"/> with <see cref="InputMask"/>: the characters that fit the next input position are
    /// kept, the others (including literals typed or stored in the text) are dropped, and the literals are put back.
    /// Used to show a stored value in the mask. Returns the text unchanged when there is no mask.
    /// </summary>
    /// <param name="text">The value, with or without the literals.</param>
    /// <returns>The text as the mask shows it.</returns>
    public string ApplyInputMask(string? text)
    {
        text ??= string.Empty;
        if (GetMaskSlots() == null) return text;
        var sb = new StringBuilder(text.Length + 4);
        int next = 0;
        foreach (char c in text)
            PlaceMasked(sb, ref next, c);
        return sb.ToString();
    }

    private MaskSlot[]? GetMaskSlots()
    {
        string? mask = InputMask;
        if (string.IsNullOrEmpty(mask)) return null;
        if (ReferenceEquals(mask, _maskSlotsFor)) return _maskSlots;

        var slots = new List<MaskSlot>(mask.Length);
        int inputs = 0;
        bool numeric = true;
        for (int i = 0; i < mask.Length; i++)
        {
            char c = mask[i];
            if (c == '\\' && i + 1 < mask.Length)
            {
                slots.Add(new MaskSlot(MaskSlotKind.Literal, mask[++i]));
                continue;
            }

            var kind = c switch
            {
                '#' => MaskSlotKind.Digit,
                'A' => MaskSlotKind.Letter,
                '*' => MaskSlotKind.Any,
                _ => MaskSlotKind.Literal,
            };
            slots.Add(new MaskSlot(kind, c));
            if (kind != MaskSlotKind.Literal) inputs++;
            if (kind is MaskSlotKind.Letter or MaskSlotKind.Any) numeric = false;
        }

        _maskSlots = slots.ToArray();
        _maskInputCount = inputs;
        _maskNumeric = numeric;
        _maskSlotsFor = mask;
        return _maskSlots;
    }

    private static bool Fits(in MaskSlot slot, char c) => slot.Kind switch
    {
        MaskSlotKind.Digit => char.IsDigit(c),
        MaskSlotKind.Letter => char.IsLetter(c),
        MaskSlotKind.Any => !char.IsControl(c) && !char.IsSurrogate(c),
        _ => false,
    };

    /// <summary>
    /// Appends <paramref name="c"/> at the next input position that follows <paramref name="next"/>, with the literals
    /// before it. A literal is added only when a character follows it, so the box never shows a dangling one. False
    /// (nothing added) when the character does not fit or the mask is full.
    /// </summary>
    private bool PlaceMasked(StringBuilder sb, ref int next, char c)
    {
        var slots = _maskSlots!;
        int j = next;
        while (j < slots.Length && slots[j].Kind == MaskSlotKind.Literal) j++;
        if (j >= slots.Length || !Fits(slots[j], c)) return false;
        for (int k = next; k < j; k++) sb.Append(slots[k].Char);
        sb.Append(c);
        next = j + 1;
        return true;
    }

    /// <summary>
    /// The text after replacing <c>[start, start + length)</c> of the current text with <paramref name="inserted"/>, as the
    /// mask lays it out: the input characters before and after the range keep their order and move to the next fitting
    /// positions, the literals are re-inserted, and inserted characters that do not fit are dropped. False when the
    /// characters after the range no longer fit (the edit would push one out of the mask).
    /// </summary>
    private bool TryMaskedReplace(int start, int length, string inserted, out string result, out int caret, out int placed)
    {
        var slots = GetMaskSlots()!;
        var sb = new StringBuilder(slots.Length);
        int next = 0;
        result = _text;
        caret = start;
        placed = 0;

        for (int i = 0; i < start; i++)
        {
            if (i < slots.Length && slots[i].Kind == MaskSlotKind.Literal) continue;
            if (!PlaceMasked(sb, ref next, _text[i])) return false;
        }

        foreach (char c in inserted)
        {
            if (PlaceMasked(sb, ref next, c)) placed++;
        }
        caret = sb.Length;

        for (int i = start + length; i < _text.Length; i++)
        {
            if (i < slots.Length && slots[i].Kind == MaskSlotKind.Literal) continue;
            if (!PlaceMasked(sb, ref next, _text[i])) return false;
        }

        result = sb.ToString();
        return true;
    }

    private bool TryReplaceMasked(string requested, int start, int length, EditKind kind, bool forceNewStep)
    {
        string typed = Sanitize(requested);
        if (typed.Length == 0 && (length == 0 || requested.Length > 0)) return false;

        if (!TryMaskedReplace(start, length, typed, out var candidate, out int caret, out int placed)) return false;
        if (placed == 0 && (length == 0 || requested.Length > 0)) return false;
        if (MaxLength > 0 && candidate.Length > MaxLength) return false;
        if (!Accepts(candidate)) return false;

        RecordUndo(new TextState(_text, _anchor, _caret), kind, forceNewStep || length > 0);
        SetTextCore(candidate);
        _caret = _anchor = caret;
        return true;
    }

    /// <summary>The index of the nearest input position at or before <paramref name="index"/>, or -1 when there is none.</summary>
    private int MaskInputAtOrBefore(int index)
    {
        var slots = GetMaskSlots()!;
        for (int i = Math.Min(index, _text.Length - 1); i >= 0; i--)
        {
            if (i >= slots.Length || slots[i].Kind != MaskSlotKind.Literal) return i;
        }
        return -1;
    }

    /// <summary>The index of the nearest input position at or after <paramref name="index"/>, or -1 when there is none.</summary>
    private int MaskInputAtOrAfter(int index)
    {
        var slots = GetMaskSlots()!;
        for (int i = Math.Max(index, 0); i < _text.Length; i++)
        {
            if (i >= slots.Length || slots[i].Kind != MaskSlotKind.Literal) return i;
        }
        return -1;
    }

    /// <summary>The part of the mask after the text, with the prompt character in each input position; null when full or unmasked.</summary>
    private string? GetMaskPrompt()
    {
        var slots = GetMaskSlots();
        if (slots == null || _text.Length >= slots.Length) return null;
        if (_promptCacheLength == _text.Length && _promptCacheChar == MaskPromptChar &&
            ReferenceEquals(_promptCacheMask, InputMask))
            return _promptCache;

        var sb = new StringBuilder(slots.Length - _text.Length);
        for (int i = _text.Length; i < slots.Length; i++)
            sb.Append(slots[i].Kind == MaskSlotKind.Literal ? slots[i].Char : MaskPromptChar);
        _promptCache = sb.ToString();
        _promptCacheLength = _text.Length;
        _promptCacheChar = MaskPromptChar;
        _promptCacheMask = InputMask;
        return _promptCache;
    }
}
