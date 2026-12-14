using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Accessibility;

/// <summary>An element as a touch screen reader says it.</summary>
/// <param name="Node">The element.</param>
/// <param name="Label">What it is: its name, or for a cell what it shows. Never null.</param>
/// <param name="Value">What it holds, when the label does not say so already.</param>
/// <param name="State">Its states in words: checked, sorted, expanded, level and position. Null when there are none.</param>
/// <param name="Hint">What to know or do: an error, or how to edit.</param>
internal readonly record struct KumikoSpokenElement(KumikoSemanticNode Node, string Label, string? Value, string? State, string? Hint);

/// <summary>An action in the screen reader's menu for an element.</summary>
/// <param name="Target">The element it is done to: the element itself, or the row of a cell.</param>
/// <param name="Action">The action.</param>
/// <param name="CustomId">The id of a <see cref="KumikoSemanticActions.Custom"/> action.</param>
/// <param name="Label">Its name.</param>
internal readonly record struct KumikoSpokenAction(KumikoSemanticId Target, KumikoSemanticActions Action, int CustomId, string Label);

/// <summary>
/// A <see cref="KumikoSemanticTree"/> for the touch screen readers of iOS, Mac Catalyst and Android (#456): one flat list of
/// elements in reading order, with their words. Rows and other containers are left out; what a row can do is offered on its
/// cells.
/// </summary>
/// <remarks>UI thread only, like the tree. The list is read again after each <see cref="Invalidate"/>.</remarks>
internal sealed class KumikoSpokenElements(KumikoSemanticTree tree, Func<KumikoStrings> strings)
{
    private static readonly (KumikoSemanticActions Action, Func<KumikoStrings, KumikoSemanticRole, string> Label)[] s_actions =
    [
        (KumikoSemanticActions.Sort, static (s, _) => s.AccessibleActionSort),
        (KumikoSemanticActions.OpenFilter, static (s, _) => s.AccessibleActionFilter),
        (KumikoSemanticActions.BeginEdit, static (s, _) => s.AccessibleActionEdit),
        (KumikoSemanticActions.Expand, static (s, _) => s.AccessibleActionExpand),
        (KumikoSemanticActions.Collapse, static (s, _) => s.AccessibleActionCollapse),
        (KumikoSemanticActions.MoveBackward, static (s, role) => IsRow(role) ? s.AccessibleActionMoveUp : s.AccessibleActionMoveLeft),
        (KumikoSemanticActions.MoveForward, static (s, role) => IsRow(role) ? s.AccessibleActionMoveDown : s.AccessibleActionMoveRight),
        (KumikoSemanticActions.Remove, static (s, _) => s.AccessibleActionRemoveGroup),
        (KumikoSemanticActions.Grow, static (s, _) => s.AccessibleActionWiden),
        (KumikoSemanticActions.Shrink, static (s, _) => s.AccessibleActionNarrow),
        (KumikoSemanticActions.ShowMenu, static (s, _) => s.AccessibleActionMenu),
    ];

    private readonly List<KumikoSemanticId> _elements = [];
    private readonly Dictionary<KumikoSemanticId, int> _indexes = new(tree.IdComparer);
    private readonly List<KumikoSemanticId> _headers = [];
    private bool _stale = true;

    /// <summary>The elements on screen, in reading order. While a modal popup is open, only its elements.</summary>
    public IReadOnlyList<KumikoSemanticId> Elements
    {
        get
        {
            if (_stale) Read();
            return _elements;
        }
    }

    /// <summary>Something was drawn: read the elements again when they are next asked for.</summary>
    public void Invalidate() => _stale = true;

    /// <summary>The position of an element in <see cref="Elements"/>, or -1.</summary>
    public int IndexOf(in KumikoSemanticId id)
    {
        if (_stale) Read();
        return _indexes.TryGetValue(id, out int index) ? index : -1;
    }

    /// <summary>The element at a point of the control, or an empty id.</summary>
    public KumikoSemanticId HitTest(float x, float y)
    {
        var id = tree.HitTest(x, y);
        while (!id.IsEmpty && IndexOf(id) < 0)
            id = tree.TryGetNode(id, out var node) ? node.Parent : default;
        return id;
    }

    /// <summary>What to say about an element. False when there is no such element.</summary>
    public bool TryDescribe(in KumikoSemanticId id, out KumikoSpokenElement element)
    {
        if (!tree.TryGetNode(id, out var node))
        {
            element = default;
            return false;
        }

        string? value = node.Name is null ? null : node.Value;
        string? hint = node.Description;
        if (string.IsNullOrEmpty(hint) && TapEdits(node)) hint = strings().AccessibleEditHint;
        element = new KumikoSpokenElement(node, node.Name ?? node.Value ?? HeaderOf(node), value, StateOf(node), hint);
        return true;
    }

    /// <summary>The name of a cell's column, or an empty string.</summary>
    public string HeaderOf(in KumikoSemanticNode node)
    {
        _headers.Clear();
        tree.GetHeaders(node.Id, KumikoHeaderAxis.Column, _headers);
        return _headers.Count > 0 && tree.TryGetNode(_headers[0], out var header) ? header.Name ?? string.Empty : string.Empty;
    }

    /// <summary>The actions for the screen reader's menu, with those of the row for a cell. Empty for an element that is gone.</summary>
    public void GetActions(in KumikoSemanticId id, List<KumikoSpokenAction> buffer)
    {
        if (!tree.TryGetNode(id, out var node)) return;
        AddActions(node, KumikoSemanticActions.None, buffer);
        if (id.Role == KumikoSemanticRole.Cell && tree.TryGetNode(node.Parent, out var row)) AddActions(row, node.Actions, buffer);
    }

    /// <summary>
    /// How the selection can change at a cell, which speaks for its row: the row's select, add and remove actions, none when the
    /// row cannot be selected.
    /// </summary>
    public KumikoSemanticActions GetSelectionActions(in KumikoSemanticNode node) =>
        node.Role == KumikoSemanticRole.Cell && tree.TryGetNode(node.Parent, out var row)
            ? row.Actions & (KumikoSemanticActions.Select | KumikoSemanticActions.AddToSelection | KumikoSemanticActions.RemoveFromSelection)
            : KumikoSemanticActions.None;

    /// <summary>Runs an action for the screen reader: on the element, or on the row of a cell that does not offer it itself.</summary>
    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, string? text = null, int customId = 0)
    {
        var args = new KumikoSemanticActionArgs { Text = text, CustomId = customId, Origin = KumikoChangeOrigin.AssistiveTechnology };
        if (tree.Perform(id, action, args)) return true;
        return id.Role == KumikoSemanticRole.Cell && tree.TryGetNode(id, out var node) && (node.Actions & action) == 0 &&
               tree.Perform(node.Parent, action, args);
    }

    /// <summary>
    /// The double tap of a screen reader, the same as a tap on the element. On the current cell the second one edits, like the
    /// second tap of a finger.
    /// </summary>
    public bool Activate(in KumikoSemanticId id)
    {
        if (!tree.TryGetNode(id, out var node)) return false;
        if (TapEdits(node)) return Perform(id, KumikoSemanticActions.BeginEdit);
        foreach (var action in (ReadOnlySpan<KumikoSemanticActions>)
            [KumikoSemanticActions.Activate, KumikoSemanticActions.Toggle, KumikoSemanticActions.Expand,
             KumikoSemanticActions.Collapse, KumikoSemanticActions.Select, KumikoSemanticActions.Focus])
        {
            if ((node.Actions & action) != 0) return Perform(id, action);
        }
        return false;
    }

    /// <summary>Whether an element can be activated.</summary>
    public static bool IsActivatable(in KumikoSemanticNode node) => (node.Actions &
        (KumikoSemanticActions.Activate | KumikoSemanticActions.Toggle | KumikoSemanticActions.Expand | KumikoSemanticActions.Collapse |
         KumikoSemanticActions.Select | KumikoSemanticActions.Focus)) != 0;

    private static bool TapEdits(in KumikoSemanticNode node) =>
        (node.States & KumikoSemanticStates.Current) != 0 && (node.Actions & KumikoSemanticActions.BeginEdit) != 0;

    private static bool IsRow(KumikoSemanticRole role) => role is KumikoSemanticRole.Row or KumikoSemanticRole.HeaderRow;

    private void AddActions(in KumikoSemanticNode node, KumikoSemanticActions known, List<KumikoSpokenAction> buffer)
    {
        var words = strings();
        foreach (var (action, label) in s_actions)
            if ((node.Actions & action) != 0 && (known & action) == 0)
                buffer.Add(new KumikoSpokenAction(node.Id, action, 0, label(words, node.Role)));

        if ((node.Actions & KumikoSemanticActions.Custom) == 0) return;
        var custom = new List<KumikoCustomAction>();
        tree.GetCustomActions(node.Id, custom);
        foreach (var action in custom)
            buffer.Add(new KumikoSpokenAction(node.Id, KumikoSemanticActions.Custom, action.Id, action.Label));
    }

    private string? StateOf(in KumikoSemanticNode node)
    {
        var words = strings();
        var states = node.States;
        string? said = null;
        if ((states & KumikoSemanticStates.Checked) != 0) Say(words.CheckStateChecked);
        else if ((states & KumikoSemanticStates.Indeterminate) != 0) Say(words.CheckStateMixed);
        else if ((states & KumikoSemanticStates.Unchecked) != 0) Say(words.CheckStateUnchecked);

        if (node.SortDirection == KumikoSortDirection.Ascending) Say(words.AccessibleSortedAscending);
        else if (node.SortDirection == KumikoSortDirection.Descending) Say(words.AccessibleSortedDescending);
        if ((states & KumikoSemanticStates.Filtered) != 0) Say(words.AccessibleFiltered);

        if ((states & KumikoSemanticStates.Expanded) != 0) Say(words.AccessibleExpanded);
        else if ((states & KumikoSemanticStates.Collapsed) != 0) Say(words.AccessibleCollapsed);
        if ((states & KumikoSemanticStates.Invalid) != 0) Say(words.AccessibleInvalid);

        if (node.Level > 0 && node.Role != KumikoSemanticRole.Heading) Say(string.Format(CultureInfo.CurrentCulture, words.AccessibleLevel, node.Level));
        if (node is { PositionInSet: > 0, SetSize: > 1 } && node.Role != KumikoSemanticRole.Button)
            Say(string.Format(CultureInfo.CurrentCulture, words.AccessiblePosition, node.PositionInSet, node.SetSize));
        return said;

        void Say(string text) => said = said is null ? text : $"{said}, {text}";
    }

    private void Read()
    {
        _stale = false;
        _elements.Clear();
        _indexes.Clear();
        var top = new List<KumikoSemanticId>();
        tree.GetChildren(tree.Root, top);

        var modal = default(KumikoSemanticId);
        foreach (var id in top)
            if (tree.TryGetNode(id, out var node) && (node.States & KumikoSemanticStates.Modal) != 0) modal = id;

        if (modal.IsEmpty)
        {
            AddChildren(top);
        }
        else
        {
            Add(modal);
            // The text box whose list is open stays reachable
            var focused = tree.Focused;
            if (!focused.IsEmpty && !_indexes.ContainsKey(focused) && !tree.IdComparer.Equals(focused, modal) &&
                !IsContainer(focused.Role))
            {
                _indexes[focused] = _elements.Count;
                _elements.Add(focused);
            }
        }
    }

    private void AddChildren(List<KumikoSemanticId> children)
    {
        foreach (var id in children) Add(id);
    }

    private void Add(in KumikoSemanticId id)
    {
        if (!tree.TryGetNode(id, out var node) || (node.States & KumikoSemanticStates.Offscreen) != 0 ||
            node.Bounds is not { Width: > 0, Height: > 0 }) return;

        var children = new List<KumikoSemanticId>();
        tree.GetChildren(id, children);
        bool container = IsContainer(node.Role);
        // The editor over a cell stands for the cell
        bool covered = (node.States & KumikoSemanticStates.Editing) != 0 && children.Count > 0;
        // An empty cell that can do nothing (most of a summary row) is not a stop
        bool silent = node.Role == KumikoSemanticRole.Cell && string.IsNullOrEmpty(node.Name ?? node.Value) && !IsActivatable(node);
        if (!container && !covered && !silent) Append(id);

        int before = _elements.Count;
        AddChildren(children);
        // An app's own popup is one element without items
        if (container && _elements.Count == before && !IsRow(node.Role) && (node.Name ?? node.Value) is { Length: > 0 }) Append(id);
    }

    private void Append(in KumikoSemanticId id)
    {
        if (_indexes.TryAdd(id, _elements.Count)) _elements.Add(id);
    }

    private static bool IsContainer(KumikoSemanticRole role) => role is
        KumikoSemanticRole.Group or KumikoSemanticRole.Pane or KumikoSemanticRole.Toolbar or KumikoSemanticRole.Dialog or
        KumikoSemanticRole.List or KumikoSemanticRole.Menu or KumikoSemanticRole.TabList or KumikoSemanticRole.TabPanel or
        KumikoSemanticRole.Grid or KumikoSemanticRole.TreeGrid or KumikoSemanticRole.Calendar or
        KumikoSemanticRole.HeaderRow or KumikoSemanticRole.Row or
        KumikoSemanticRole.GraphicsDocument or KumikoSemanticRole.GraphicsObject;
}
