#if MACCATALYST || IOS
using CoreGraphics;
using Foundation;
using KumikoUI.Core.Input;
using KumikoUI.Core.Rendering;
using ObjCRuntime;
using UIKit;

namespace KumikoUI.Maui;

/// <summary>
/// The grid's first responder on Apple platforms: a hidden <see cref="UIView"/> that implements <c>UITextInput</c>,
/// so the keyboard and input methods (Japanese, Chinese and Korean candidates, dead keys, dictation, the emoji
/// keyboard) edit the open cell editor's <see cref="ITextInputSession"/> through <see cref="AppleTextInputBridge"/>
/// (#40). Hardware navigation keys arrive as <see cref="UIKeyCommand"/>s and through <see cref="PressesBegan"/>, and go
/// to the grid as key events, except while an input method is composing.
/// </summary>
internal sealed class KeyInputResponder : UIView, IUITextInput
{
    private readonly AppleTextInputBridge _bridge;
    private readonly Func<KumikoKey, InputModifiers, bool> _sendKey;
    private readonly Func<UIView?> _gridCoordinateSpace;
    private UITextInputStringTokenizer? _tokenizer;

    // UIKeyCommand entries for Tab and navigation keys — takes priority over the
    // iOS focus system, which would otherwise steal these for focus navigation.
    private static readonly Selector _navKeySelector = new Selector("handleNavKey:");
    private static readonly UIKeyCommand[] _keyCommands = BuildKeyCommands();

    private static UIKeyCommand[] BuildKeyCommands()
    {
        var cmds = new List<UIKeyCommand>();

        // Tab / Shift+Tab
        cmds.Add(UIKeyCommand.Create((NSString)"\t", 0, new Selector("handleTabKey:")));
        cmds.Add(UIKeyCommand.Create((NSString)"\t", UIKeyModifierFlags.Shift, new Selector("handleShiftTabKey:")));

        // Arrow keys, Escape — each with plain + Shift variants
        var navInputs = new[]
        {
            UIKeyCommand.LeftArrow,
            UIKeyCommand.RightArrow,
            UIKeyCommand.UpArrow,
            UIKeyCommand.DownArrow,
            UIKeyCommand.Escape,
            UIKeyCommand.PageUp,
            UIKeyCommand.PageDown,
            UIKeyCommand.Home,
            UIKeyCommand.End,
        };

        foreach (var input in navInputs)
        {
            cmds.Add(UIKeyCommand.Create((NSString)input, 0, _navKeySelector));
            cmds.Add(UIKeyCommand.Create((NSString)input, UIKeyModifierFlags.Shift, _navKeySelector));
        }

        // Command+A/C/X/V/Z/Y (and Shift+Z for redo): select all, copy, cut, paste, undo, redo. UIKit does not
        // deliver a letter pressed with Command through InsertText or PressesBegan, so each is a key command.
        foreach (var (key, modifiers) in AppleKeyCommands.EditingLetters)
            cmds.Add(UIKeyCommand.Create((NSString)key.ToString().ToLowerInvariant(), MapFlags(modifiers), _navKeySelector));

        // Command+F: the grid-wide search panel (#317), claimed only while the grid wants it (CanHandleFind)
        cmds.Add(UIKeyCommand.Create((NSString)"f", UIKeyModifierFlags.Command, new Selector("handleFindKey:")));
        // Command+Shift+F: the filter row (#343), claimed only while the grid shows it (CanHandleFilterRow)
        cmds.Add(UIKeyCommand.Create((NSString)"f", UIKeyModifierFlags.Command | UIKeyModifierFlags.Shift, new Selector("handleFilterRowKey:")));
        // Command+Shift+L: clear every filter (#374), claimed only while the filter panel can do it (CanHandleClearFilters)
        cmds.Add(UIKeyCommand.Create((NSString)"l", UIKeyModifierFlags.Command | UIKeyModifierFlags.Shift, new Selector("handleClearFiltersKey:")));
        // Arrows with Command or Option: the column headers (#370), the edges of the cells (#336) and the details panels
        // (#341), claimed only while the grid wants them (CanHandleArrowCommands)
        foreach (var (key, modifiers) in AppleKeyCommands.Arrows)
        {
            var input = key switch
            {
                KumikoKey.Up => UIKeyCommand.UpArrow,
                KumikoKey.Down => UIKeyCommand.DownArrow,
                KumikoKey.Left => UIKeyCommand.LeftArrow,
                _ => UIKeyCommand.RightArrow,
            };
            cmds.Add(UIKeyCommand.Create((NSString)input, MapFlags(modifiers), new Selector("handleArrowCommand:")));
        }

        // Command+Backspace: the key Apple keyboards label Delete deletes the selected rows (#328), claimed only while
        // the grid wants it (CanHandleDelete)
        cmds.Add(UIKeyCommand.Create((NSString)"\b", UIKeyModifierFlags.Command, new Selector("handleDeleteKey:")));

        // The grid's commands come before the text system's own handling of these keys (which would move a caret
        // in an empty document, or select all of it): while an input method composes, CanPerform declines them.
        foreach (var cmd in cmds)
            cmd.WantsPriorityOverSystemBehavior = true;

        return cmds.ToArray();
    }

    /// <summary>Creates the responder.</summary>
    /// <param name="bridge">Applies UIKit's text-input calls to the grid.</param>
    /// <param name="sendKey">Sends a non-text key to the grid's input controller; true when the grid handled it.</param>
    /// <param name="gridCoordinateSpace">The view the grid draws in (the canvas), for converting rectangles.</param>
    public KeyInputResponder(AppleTextInputBridge bridge, Func<KumikoKey, InputModifiers, bool> sendKey, Func<UIView?> gridCoordinateSpace)
        : base(CGRect.Empty)
    {
        _bridge = bridge;
        _sendKey = sendKey;
        _gridCoordinateSpace = gridCoordinateSpace;
        _bridge.Invalidated += OnBridgeInvalidated;
    }

    /// <inheritdoc/>
    public override bool CanBecomeFirstResponder => true;

    /// <inheritdoc/>
    public override UIKeyCommand[] KeyCommands => _keyCommands;

    /// <summary>
    /// Asked before Tab (argument <c>true</c> for Shift+Tab) is claimed. Returning false leaves the key to
    /// UIKit — keyboard focus navigation — so the grid is not a keyboard trap at its last (first) tab stop.
    /// Null claims every Tab.
    /// </summary>
    public Func<bool, bool>? CanHandleTab { get; set; }

    /// <summary>
    /// Asked before Command+F is claimed (#317). Returning false (or null) leaves the key to UIKit, so the app's own
    /// find command still works when the grid's search panel is not allowed.
    /// </summary>
    public Func<bool>? CanHandleFind { get; set; }

    /// <summary>The grid's zoom, between the units the bridge measures in and the canvas's (#412).</summary>
    public Func<float> GetZoom { get; set; } = static () => 1f;

    /// <summary>Asked before Command+Shift+F is claimed (#343). Returning false (or null) leaves the key to UIKit.</summary>
    public Func<bool>? CanHandleFilterRow { get; set; }

    /// <summary>Asked before Command+Shift+L is claimed (#374). Returning false (or null) leaves the key to UIKit.</summary>
    public Func<bool>? CanHandleClearFilters { get; set; }

    /// <summary>
    /// Asked before the arrows with Command or Option are claimed (<see cref="AppleKeyCommands.Arrows"/>). Returning false
    /// (or null) leaves them to UIKit, so a text editor still moves its caret with them.
    /// </summary>
    public Func<bool>? CanHandleArrowCommands { get; set; }

    /// <summary>
    /// Asked before Command+Backspace is claimed (#328). Returning false (or null) leaves the key to UIKit, so a text
    /// editor still deletes to the start of the line.
    /// </summary>
    public Func<bool>? CanHandleDelete { get; set; }

    /// <summary>
    /// Asked before Command+Y is claimed, which KumikoUI 1.0 left to the app, and before the grid's <see cref="UndoManager"/>
    /// is used. Returning false (or null) leaves them to UIKit.
    /// </summary>
    public Func<bool>? CanHandleRedo { get; set; }

    /// <summary>Stops following the bridge; call before dropping the responder.</summary>
    public void Detach()
    {
        _bridge.Invalidated -= OnBridgeInvalidated;
        _bridge.Detach();
        CanHandleTab = null;
        CanHandleFind = null;
        GetZoom = static () => 1f;
        CanHandleFilterRow = null;
        CanHandleClearFilters = null;
        CanHandleArrowCommands = null;
        CanHandleDelete = null;
        CanHandleRedo = null;
    }

    private bool ClaimsTab(bool shift) => CanHandleTab?.Invoke(shift) ?? true;

    // ── Key commands ─────────────────────────────────────────────

    // UIKit asks before dispatching a key command: declining one lets the press continue to the text system (an
    // input method composing) or to UIKit (Tab past the last tab stop moves focus out of the grid).
    private bool CanPerformCore(Selector action, NSObject? withSender)
    {
        if (action.Name is "handleTabKey:" or "handleShiftTabKey:" or "handleNavKey:" && _bridge.HasMarkedText)
            return false;
        if (action.Name == "handleNavKey:" && withSender is UIKeyCommand { Input: { } input } && input.ToString() == "y")
            return CanHandleRedo?.Invoke() ?? false;
        if (action.Name == "handleTabKey:") return ClaimsTab(false);
        if (action.Name == "handleShiftTabKey:") return ClaimsTab(true);
        if (action.Name == "handleFindKey:") return !_bridge.HasMarkedText && (CanHandleFind?.Invoke() ?? false);
        if (action.Name == "handleFilterRowKey:") return !_bridge.HasMarkedText && (CanHandleFilterRow?.Invoke() ?? false);
        if (action.Name == "handleClearFiltersKey:") return !_bridge.HasMarkedText && (CanHandleClearFilters?.Invoke() ?? false);
        if (action.Name == "handleArrowCommand:") return !_bridge.HasMarkedText && (CanHandleArrowCommands?.Invoke() ?? false);
        if (action.Name == "handleDeleteKey:") return !_bridge.HasMarkedText && (CanHandleDelete?.Invoke() ?? false);
        return base.CanPerform(action, withSender);
    }

    [Export("handleTabKey:")]
    private void HandleTabKey(UIKeyCommand cmd) => _sendKey(KumikoKey.Tab, InputModifiers.None);

    [Export("handleShiftTabKey:")]
    private void HandleShiftTabKey(UIKeyCommand cmd) => _sendKey(KumikoKey.Tab, InputModifiers.Shift);

    [Export("handleFindKey:")]
    private void HandleFindKey(UIKeyCommand cmd) => _sendKey(KumikoKey.F, InputModifiers.Control); // #317

    [Export("handleFilterRowKey:")]
    private void HandleFilterRowKey(UIKeyCommand cmd) => _sendKey(KumikoKey.F, InputModifiers.Meta | InputModifiers.Shift); // #343

    [Export("handleClearFiltersKey:")]
    private void HandleClearFiltersKey(UIKeyCommand cmd) => _sendKey(KumikoKey.L, InputModifiers.Meta | InputModifiers.Shift); // #374

    [Export("handleArrowCommand:")]
    private void HandleArrowCommand(UIKeyCommand cmd) => HandleNavKey(cmd);

    [Export("handleDeleteKey:")]
    private void HandleDeleteKey(UIKeyCommand cmd) => _sendKey(KumikoKey.Backspace, InputModifiers.Meta); // #328

    [Export("handleNavKey:")]
    private void HandleNavKey(UIKeyCommand cmd)
    {
        var input = cmd.Input;
        if (input == null) return;

        KumikoKey? gridKey = input switch
        {
            var s when s == UIKeyCommand.LeftArrow => KumikoKey.Left,
            var s when s == UIKeyCommand.RightArrow => KumikoKey.Right,
            var s when s == UIKeyCommand.UpArrow => KumikoKey.Up,
            var s when s == UIKeyCommand.DownArrow => KumikoKey.Down,
            var s when s == UIKeyCommand.Escape => KumikoKey.Escape,
            var s when s == UIKeyCommand.PageUp => KumikoKey.PageUp,
            var s when s == UIKeyCommand.PageDown => KumikoKey.PageDown,
            var s when s == UIKeyCommand.Home => KumikoKey.Home,
            var s when s == UIKeyCommand.End => KumikoKey.End,
            _ => input.ToString() switch
            {
                "a" => KumikoKey.A,
                "c" => KumikoKey.C,
                "x" => KumikoKey.X,
                "v" => KumikoKey.V,
                "z" => KumikoKey.Z,
                "y" => KumikoKey.Y,
                _ => null
            }
        };

        if (gridKey.HasValue)
            _sendKey(gridKey.Value, MapModifiers(gridKey.Value, cmd.ModifierFlags));
    }

    private static bool HasShortcutModifier(UIKeyModifierFlags flags) =>
        flags.HasFlag(UIKeyModifierFlags.Command) || flags.HasFlag(UIKeyModifierFlags.Control);

    // A letter or digit pressed with Command or Control. The combinations that are key commands (and in the Edit menu) are
    // not taken here again.
    private KumikoKey? MapShortcutKey(UIKeyboardHidUsage usage, UIKeyModifierFlags flags)
    {
        string name = usage.ToString();
        if (!name.StartsWith("Keyboard", StringComparison.Ordinal)) return null;
        string rest = name.Substring("Keyboard".Length);
        if (rest.Length == 1 && rest[0] is >= 'A' and <= 'Z')
        {
            if (!Enum.TryParse<KumikoKey>(rest, out var letter)) return null;
            bool isCommand = AppleKeyCommands.IsEditingLetter(letter, MapModifiers(letter, flags)) &&
                (letter != KumikoKey.Y || (CanHandleRedo?.Invoke() ?? false));
            return isCommand ? null : letter;
        }
        if (rest.Length == 1 && rest[0] is >= '0' and <= '9')
            return Enum.TryParse<KumikoKey>("Digit" + rest, out var digit) ? digit : null;
        return null;
    }

    private static InputModifiers MapModifiers(KumikoKey key, UIKeyModifierFlags flags) => AppleKeyCommands.Modifiers(key,
        shift: flags.HasFlag(UIKeyModifierFlags.Shift), command: flags.HasFlag(UIKeyModifierFlags.Command),
        option: flags.HasFlag(UIKeyModifierFlags.Alternate), control: flags.HasFlag(UIKeyModifierFlags.Control));

    private static UIKeyModifierFlags MapFlags(InputModifiers modifiers)
    {
        UIKeyModifierFlags flags = 0;
        if ((modifiers & InputModifiers.Shift) != 0) flags |= UIKeyModifierFlags.Shift;
        if ((modifiers & InputModifiers.Control) != 0) flags |= UIKeyModifierFlags.Command;
        if ((modifiers & InputModifiers.Alt) != 0) flags |= UIKeyModifierFlags.Alternate;
        return flags;
    }

    // The Edit menu on Mac Catalyst (and the edit menu of a pointer or touch gesture) reaches the responder
    // chain as the standard edit actions: they are the same shortcuts as Command+A/C/X/V.
    /// <inheritdoc/>
    public override bool CanPerform(Selector action, NSObject? withSender)
    {
        if (action.Name is "copy:" or "cut:" or "paste:" or "selectAll:") return !_bridge.HasMarkedText;
        if (action.Name == "undoManager") return !_bridge.HasMarkedText && (CanHandleRedo?.Invoke() ?? false);
        return CanPerformCore(action, withSender);
    }

    /// <inheritdoc/>
    public override void Copy(NSObject? sender) => _sendKey(KumikoKey.C, InputModifiers.Control);

    /// <inheritdoc/>
    public override void Cut(NSObject? sender) => _sendKey(KumikoKey.X, InputModifiers.Control);

    /// <inheritdoc/>
    public override void Paste(NSObject? sender) => _sendKey(KumikoKey.V, InputModifiers.Control);

    /// <inheritdoc/>
    public override void SelectAll(NSObject? sender) => _sendKey(KumikoKey.A, InputModifiers.Control);

    private GridUndoManager? _undoManager;

    /// <summary>
    /// What UIKit undoes with at Command+Z and Command+Shift+Z. It looks for an undo manager before it looks at key commands,
    /// and the window's, which knows nothing of the grid's edits, would take the keys (#363).
    /// </summary>
    public override NSUndoManager UndoManager => _undoManager ??= new GridUndoManager(this);

    private sealed class GridUndoManager(KeyInputResponder owner) : NSUndoManager
    {
        private readonly WeakReference<KeyInputResponder> _owner = new(owner); // the responder holds this object

        public override bool CanUndo => Claims;

        public override bool CanRedo => Claims;

        private bool Claims => _owner.TryGetTarget(out var owner) && (owner.CanHandleRedo?.Invoke() ?? false);

        public override void Undo() => Send(InputModifiers.Control);

        public override void Redo() => Send(InputModifiers.Control | InputModifiers.Shift);

        private void Send(InputModifiers modifiers)
        {
            if (_owner.TryGetTarget(out var owner)) owner._sendKey(KumikoKey.Z, modifiers);
        }
    }

    // ── Hardware keys that are not key commands ──────────────────

    /// <inheritdoc/>
    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        bool handled = false;
        foreach (UIPress press in presses)
        {
            if (press.Key is not { } key) continue;

            // Only keys that are not text are taken here; characters come through InsertText, Backspace through
            // DeleteBackward. While an input method composes, it gets every key.
            KumikoKey? gridKey = key.KeyCode switch
            {
                UIKeyboardHidUsage.KeyboardLeftArrow => KumikoKey.Left,
                UIKeyboardHidUsage.KeyboardRightArrow => KumikoKey.Right,
                UIKeyboardHidUsage.KeyboardUpArrow => KumikoKey.Up,
                UIKeyboardHidUsage.KeyboardDownArrow => KumikoKey.Down,
                UIKeyboardHidUsage.KeyboardHome => KumikoKey.Home,
                UIKeyboardHidUsage.KeyboardEnd => KumikoKey.End,
                UIKeyboardHidUsage.KeyboardPageUp => KumikoKey.PageUp,
                UIKeyboardHidUsage.KeyboardPageDown => KumikoKey.PageDown,
                UIKeyboardHidUsage.KeyboardEscape => KumikoKey.Escape,
                UIKeyboardHidUsage.KeyboardDeleteForward => KumikoKey.Delete,
                UIKeyboardHidUsage.KeyboardReturnOrEnter => KumikoKey.Enter,
                UIKeyboardHidUsage.KeypadEnter => KumikoKey.Enter,
                UIKeyboardHidUsage.KeyboardTab when ClaimsTab(key.ModifierFlags.HasFlag(UIKeyModifierFlags.Shift)) => KumikoKey.Tab,
                UIKeyboardHidUsage.KeyboardSpacebar => KumikoKey.Space,
                UIKeyboardHidUsage.KeyboardF2 => KumikoKey.F2,
                // ── Function keys and Command/Control shortcuts, so remapped bindings (#342) work on Apple keyboards ──
                UIKeyboardHidUsage.KeyboardF1 => KumikoKey.F1,
                UIKeyboardHidUsage.KeyboardF3 => KumikoKey.F3,
                UIKeyboardHidUsage.KeyboardF4 => KumikoKey.F4,
                UIKeyboardHidUsage.KeyboardF5 => KumikoKey.F5,
                UIKeyboardHidUsage.KeyboardF6 => KumikoKey.F6,
                UIKeyboardHidUsage.KeyboardF7 => KumikoKey.F7,
                UIKeyboardHidUsage.KeyboardF8 => KumikoKey.F8,
                UIKeyboardHidUsage.KeyboardF9 => KumikoKey.F9,
                UIKeyboardHidUsage.KeyboardF11 => KumikoKey.F11,
                UIKeyboardHidUsage.KeyboardF12 => KumikoKey.F12,
                var usage when HasShortcutModifier(key.ModifierFlags) => MapShortcutKey(usage, key.ModifierFlags),
                // ── Context-menu key (#319): the Menu (Application) key, and F10 with Shift ──
                UIKeyboardHidUsage.KeyboardApplication => KumikoKey.ContextMenu,
                UIKeyboardHidUsage.KeyboardF10 when key.ModifierFlags.HasFlag(UIKeyModifierFlags.Shift) => KumikoKey.ContextMenu,
                _ => null
            };

            if (gridKey is { } k && !_bridge.ShouldLeaveKeyToTextSystem(k))
            {
                handled |= AppleKeyCommands.IsTaken(k, _sendKey(k, MapModifiers(k, key.ModifierFlags)));
            }
        }

        if (!handled)
            base.PressesBegan(presses, evt);
    }

    // ── UIKeyInput ───────────────────────────────────────────────

    /// <inheritdoc/>
    public bool HasText
    {
        [Export("hasText")]
        get => _bridge.HasText;
    }

    /// <inheritdoc/>
    [Export("insertText:")]
    public void InsertText(string text) => _bridge.InsertText(text);

    /// <inheritdoc/>
    [Export("deleteBackward")]
    public void DeleteBackward() => _bridge.DeleteBackward();

    // ── UITextInputTraits ────────────────────────────────────────

    /// <summary>A numeric editor gets the numbers keyboard.</summary>
    [Export("keyboardType")]
    public UIKeyboardType KeyboardType =>
        _bridge.IsNumeric ? UIKeyboardType.NumbersAndPunctuation : UIKeyboardType.Default;

    /// <summary>No autocorrection: cell values are data, not prose.</summary>
    [Export("autocorrectionType")]
    public UITextAutocorrectionType AutocorrectionType => UITextAutocorrectionType.No;

    /// <summary>No spell checking.</summary>
    [Export("spellCheckingType")]
    public UITextSpellCheckingType SpellCheckingType => UITextSpellCheckingType.No;

    /// <summary>Quotes are typed as they are.</summary>
    [Export("smartQuotesType")]
    public UITextSmartQuotesType SmartQuotesType => UITextSmartQuotesType.No;

    /// <summary>Dashes are typed as they are.</summary>
    [Export("smartDashesType")]
    public UITextSmartDashesType SmartDashesType => UITextSmartDashesType.No;

    /// <summary>No spaces are added or removed around pasted words.</summary>
    [Export("smartInsertDeleteType")]
    public UITextSmartInsertDeleteType SmartInsertDeleteType => UITextSmartInsertDeleteType.No;

    /// <summary>No inline predictions: their gray text would be drawn by nothing.</summary>
    [Export("inlinePredictionType")]
    public UITextInlinePredictionType InlinePredictionType => UITextInlinePredictionType.No;

    // ── UITextInput: text and selection ──────────────────────────

    /// <inheritdoc/>
    [Export("textInRange:")]
    public string TextInRange(UITextRange range) =>
        range is IndexedRange r ? _bridge.TextInRange(r.StartIndex, r.EndIndex) : string.Empty;

    /// <inheritdoc/>
    [Export("replaceRange:withText:")]
    public void ReplaceText(UITextRange range, string text)
    {
        if (range is IndexedRange r) _bridge.ReplaceRange(r.StartIndex, r.EndIndex, text);
    }

    /// <inheritdoc/>
    public UITextRange? SelectedTextRange
    {
        [Export("selectedTextRange")]
        get
        {
            var selection = _bridge.SelectedRange;
            return new IndexedRange(selection.Start, selection.End);
        }
        [Export("setSelectedTextRange:")]
        set
        {
            if (value is IndexedRange r) _bridge.SetSelectedRange(r.StartIndex, r.EndIndex);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Nil (despite the binding's non-nullable type) when no input method is composing.</remarks>
    public UITextRange MarkedTextRange
    {
        [Export("markedTextRange")]
        get => _bridge.MarkedRange is { } marked ? new IndexedRange(marked.Start, marked.End) : null!;
    }

    /// <inheritdoc/>
    public NSDictionary? MarkedTextStyle
    {
        [Export("markedTextStyle")]
        get;
        [Export("setMarkedTextStyle:")]
        set;
    }

    /// <inheritdoc/>
    [Export("setMarkedText:selectedRange:")]
    public void SetMarkedText(string? markedText, NSRange selectedRange) =>
        _bridge.SetMarkedText(markedText, selectedRange.Location, selectedRange.Length);

    /// <inheritdoc/>
    [Export("unmarkText")]
    public void UnmarkText() => _bridge.UnmarkText();

    // ── UITextInput: positions ───────────────────────────────────

    /// <inheritdoc/>
    public UITextPosition BeginningOfDocument
    {
        [Export("beginningOfDocument")]
        get => new IndexedPosition(0);
    }

    /// <inheritdoc/>
    public UITextPosition EndOfDocument
    {
        [Export("endOfDocument")]
        get => new IndexedPosition(_bridge.Text.Length);
    }

    /// <inheritdoc/>
    [Export("textRangeFromPosition:toPosition:")]
    public UITextRange GetTextRange(UITextPosition fromPosition, UITextPosition toPosition) =>
        fromPosition is IndexedPosition from && toPosition is IndexedPosition to
            ? new IndexedRange(Math.Min(from.Index, to.Index), Math.Max(from.Index, to.Index))
            : null!;

    /// <inheritdoc/>
    [Export("positionFromPosition:offset:")]
    public UITextPosition GetPosition(UITextPosition fromPosition, nint offset) =>
        fromPosition is IndexedPosition from && _bridge.PositionFromPosition(from.Index, offset) is { } index
            ? new IndexedPosition(index)
            : null!; // nil: outside the text

    /// <inheritdoc/>
    [Export("positionFromPosition:inDirection:offset:")]
    public UITextPosition GetPosition(UITextPosition fromPosition, UITextLayoutDirection inDirection, nint offset) =>
        fromPosition is IndexedPosition from && _bridge.PositionInDirection(from.Index, Map(inDirection), offset) is { } index
            ? new IndexedPosition(index)
            : null!; // nil: outside the text

    /// <inheritdoc/>
    [Export("comparePosition:toPosition:")]
    public NSComparisonResult ComparePosition(UITextPosition first, UITextPosition second)
    {
        int a = (first as IndexedPosition)?.Index ?? 0;
        int b = (second as IndexedPosition)?.Index ?? 0;
        return a < b ? NSComparisonResult.Ascending : a > b ? NSComparisonResult.Descending : NSComparisonResult.Same;
    }

    /// <inheritdoc/>
    [Export("offsetFromPosition:toPosition:")]
    public nint GetOffsetFromPosition(UITextPosition fromPosition, UITextPosition toPosition) =>
        ((toPosition as IndexedPosition)?.Index ?? 0) - ((fromPosition as IndexedPosition)?.Index ?? 0);

    /// <inheritdoc/>
    [Export("positionWithinRange:farthestInDirection:")]
    public UITextPosition GetPositionWithinRange(UITextRange range, UITextLayoutDirection direction) =>
        range is IndexedRange r
            ? new IndexedPosition(direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up ? r.StartIndex : r.EndIndex)
            : null!;

    /// <inheritdoc/>
    [Export("characterRangeByExtendingPosition:inDirection:")]
    public UITextRange GetCharacterRange(UITextPosition byExtendingPosition, UITextLayoutDirection direction)
    {
        if (byExtendingPosition is not IndexedPosition position) return null!;
        var range = _bridge.CharacterRangeByExtending(position.Index, Map(direction));
        return new IndexedRange(range.Start, range.End);
    }

    private static AppleTextInputBridge.Direction Map(UITextLayoutDirection direction) => direction switch
    {
        UITextLayoutDirection.Left => AppleTextInputBridge.Direction.Left,
        UITextLayoutDirection.Up => AppleTextInputBridge.Direction.Up,
        UITextLayoutDirection.Down => AppleTextInputBridge.Direction.Down,
        _ => AppleTextInputBridge.Direction.Right,
    };

    // ── UITextInput: writing direction (the grid draws left to right) ──

    /// <inheritdoc/>
    [Export("baseWritingDirectionForPosition:inDirection:")]
    public NSWritingDirection GetBaseWritingDirection(UITextPosition forPosition, UITextStorageDirection direction) =>
        NSWritingDirection.LeftToRight;

    /// <inheritdoc/>
    [Export("setBaseWritingDirection:forRange:")]
    public void SetBaseWritingDirectionforRange(NSWritingDirection writingDirection, UITextRange range)
    {
    }

    // ── UITextInput: geometry ────────────────────────────────────

    /// <inheritdoc/>
    [Export("firstRectForRange:")]
    public CGRect GetFirstRectForRange(UITextRange range) =>
        range is IndexedRange r ? FromGrid(_bridge.FirstRect(r.StartIndex, r.EndIndex)) : CGRect.Empty;

    /// <inheritdoc/>
    [Export("caretRectForPosition:")]
    public CGRect GetCaretRectForPosition(UITextPosition? position)
    {
        var rect = FromGrid(_bridge.CaretRect((position as IndexedPosition)?.Index ?? 0));
        return new CGRect(rect.X, rect.Y, Math.Max(rect.Width, 2), rect.Height);
    }

    /// <inheritdoc/>
    [Export("selectionRectsForRange:")]
    public UITextSelectionRect[] GetSelectionRects(UITextRange range) => Array.Empty<UITextSelectionRect>();

    /// <inheritdoc/>
    [Export("closestPositionToPoint:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point) =>
        new IndexedPosition(_bridge.ClosestPosition((float)ToGrid(point).X));

    /// <inheritdoc/>
    [Export("closestPositionToPoint:withinRange:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point, UITextRange withinRange)
    {
        int index = _bridge.ClosestPosition((float)ToGrid(point).X);
        if (withinRange is IndexedRange r) index = Math.Clamp(index, r.StartIndex, r.EndIndex);
        return new IndexedPosition(index);
    }

    /// <inheritdoc/>
    [Export("characterRangeAtPoint:")]
    public UITextRange GetCharacterRangeAtPoint(CGPoint point)
    {
        int index = _bridge.ClosestPosition((float)ToGrid(point).X);
        var range = _bridge.CharacterRangeByExtending(index, AppleTextInputBridge.Direction.Right);
        return new IndexedRange(range.Start, range.End);
    }

    // The bridge works in the drawn grid's coordinates, the canvas's device-independent ones divided by the grid's zoom
    // (#412); UIKit asks in this view's.
    private CGRect FromGrid(KumikoRect rect)
    {
        float zoom = GetZoom();
        var r = new CGRect(rect.X * zoom, rect.Y * zoom, rect.Width * zoom, rect.Height * zoom);
        return _gridCoordinateSpace() is { } grid ? grid.ConvertRectToView(r, this) : r;
    }

    private CGPoint ToGrid(CGPoint point)
    {
        var p = _gridCoordinateSpace() is { } grid ? ConvertPointToView(point, grid) : point;
        float zoom = GetZoom();
        return new CGPoint(p.X / zoom, p.Y / zoom);
    }

    // ── UITextInput: delegate and tokenizer ──────────────────────

    /// <inheritdoc/>
    public IUITextInputDelegate? InputDelegate
    {
        [Export("inputDelegate", ArgumentSemantic.Weak)]
        get;
        [Export("setInputDelegate:", ArgumentSemantic.Weak)]
        set;
    }

    /// <inheritdoc/>
    public IUITextInputTokenizer Tokenizer
    {
        [Export("tokenizer")]
        get => _tokenizer ??= new UITextInputStringTokenizer(this);
    }

    // Core changed the text, selection or composition (or an edit began or ended): UIKit's view is stale. The
    // keyboard type follows the editor, so a new session reloads the keyboard.
    private void OnBridgeInvalidated(bool sessionChanged)
    {
        var inputDelegate = InputDelegate;
        inputDelegate?.SelectionWillChange(this);
        inputDelegate?.TextWillChange(this);
        inputDelegate?.TextDidChange(this);
        inputDelegate?.SelectionDidChange(this);
        if (!sessionChanged || !IsFirstResponder) return;
        if (_bridge.Session != null)
            ReloadAllInputViews();
        else // a turn later: where the next edit begins right away (Tab), the keyboard stays open
            CoreFoundation.DispatchQueue.MainQueue.DispatchAsync(() =>
            {
                if (_bridge.Session == null && IsFirstResponder) ReloadAllInputViews();
            });
    }

    private void ReloadAllInputViews()
    {
#if IOS
        UpdateShortcutBar();
#endif
        ReloadInputViews();
    }

#if IOS
    private readonly UIView _noKeyboard = new(CGRect.Empty);
    private (UIBarButtonItemGroup[] Leading, UIBarButtonItemGroup[] Trailing)? _shortcutBar;

    /// <summary>
    /// What UIKit shows in place of the software keyboard: nothing while no text is edited, when the grid is first responder
    /// only for a hardware keyboard. Null, for the keyboard, while it is.
    /// </summary>
    public override UIView? InputView => _bridge.Session == null ? _noKeyboard : null;

    /// <inheritdoc/>
    public override bool BecomeFirstResponder()
    {
        UpdateShortcutBar();
        return base.BecomeFirstResponder();
    }

    // The bar that an iPad shows at the bottom for a hardware keyboard belongs to text too
    private void UpdateShortcutBar()
    {
        var bar = InputAssistantItem;
        if (_bridge.Session == null)
        {
            _shortcutBar ??= (bar.LeadingBarButtonGroups, bar.TrailingBarButtonGroups);
            bar.LeadingBarButtonGroups = [];
            bar.TrailingBarButtonGroups = [];
        }
        else if (_shortcutBar is { } groups)
        {
            (bar.LeadingBarButtonGroups, bar.TrailingBarButtonGroups) = groups;
            _shortcutBar = null;
        }
    }
#endif

    /// <summary>A text position: a UTF-16 index into the text.</summary>
    private sealed class IndexedPosition : UITextPosition
    {
        public IndexedPosition(int index) => Index = index;

        public int Index { get; }
    }

    /// <summary>A text range: UTF-16 indices, start before end.</summary>
    private sealed class IndexedRange : UITextRange
    {
        public IndexedRange(int start, int end)
        {
            StartIndex = start;
            EndIndex = end;
        }

        public int StartIndex { get; }

        public int EndIndex { get; }

        public override UITextPosition Start => new IndexedPosition(StartIndex);

        public override UITextPosition End => new IndexedPosition(EndIndex);

        public override bool IsEmpty => StartIndex == EndIndex;
    }
}
#endif
