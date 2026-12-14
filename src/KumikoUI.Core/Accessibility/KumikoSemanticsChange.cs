using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>What changed in a <see cref="KumikoSemanticsChange"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
[Flags]
[SuppressMessage("Design", "CA1028:Enum Storage should be Int32",
    Justification = "Stored in the id, node and change structs, which adapters produce and copy for every realized element.")]
public enum KumikoSemanticsChangeKind : ushort
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Elements appeared, disappeared or moved in the reading order.</summary>
    Structure = 1 << 0,

    /// <summary>Elements moved or changed size.</summary>
    Bounds = 1 << 1,

    /// <summary>A state changed (expanded, sorted, filtered, invalid, editing).</summary>
    State = 1 << 2,

    /// <summary>A value changed.</summary>
    Value = 1 << 3,

    /// <summary>The control's focus point moved.</summary>
    Focus = 1 << 4,

    /// <summary>The selection changed.</summary>
    Selection = 1 << 5,

    /// <summary>A name changed.</summary>
    Name = 1 << 6,

    /// <summary>A container's row or column count changed.</summary>
    Collection = 1 << 7,
}

/// <summary>What caused a change. An adapter never moves platform focus for <see cref="Viewport"/> or <see cref="AssistiveTechnology"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
[SuppressMessage("Design", "CA1028:Enum Storage should be Int32",
    Justification = "Stored in the id, node and change structs, which adapters produce and copy for every realized element.")]
public enum KumikoChangeOrigin : byte
{
    /// <summary>The data or the control's own state.</summary>
    Data,

    /// <summary>A key.</summary>
    Keyboard,

    /// <summary>A mouse, a pen or a finger.</summary>
    [SuppressMessage("Naming", "CA1720:Identifier contains type name",
        Justification = "A pointer device, the term the input events use.")]
    Pointer,

    /// <summary>A screen reader or another assistive technology, through <see cref="KumikoSemanticTree.Perform"/>.</summary>
    AssistiveTechnology,

    /// <summary>App code.</summary>
    Programmatic,

    /// <summary>Scrolling, zooming or navigating to another range.</summary>
    Viewport,
}

/// <summary>A merged change, published by <see cref="KumikoSemanticTree.Changed"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoSemanticsChange
{
    /// <summary>Creates a change.</summary>
    /// <param name="kind">What changed.</param>
    /// <param name="node">The element, or the container of the index range; empty for the whole control.</param>
    /// <param name="origin">What caused it.</param>
    /// <param name="firstIndex">The first dirty item of the element's collection, or -1 when unknown.</param>
    /// <param name="lastIndex">The last dirty item, or -1 when unknown.</param>
    public KumikoSemanticsChange(KumikoSemanticsChangeKind kind, KumikoSemanticId node = default,
        KumikoChangeOrigin origin = KumikoChangeOrigin.Data, int firstIndex = -1, int lastIndex = -1)
    {
        Kind = kind;
        Node = node;
        Origin = origin;
        FirstIndex = firstIndex;
        LastIndex = lastIndex;
    }

    /// <summary>What changed.</summary>
    public KumikoSemanticsChangeKind Kind { get; }

    /// <summary>The element that changed; empty for the whole control.</summary>
    public KumikoSemanticId Node { get; }

    /// <summary>The first dirty item (absolute row) of the element's collection, or -1 when unknown.</summary>
    public int FirstIndex { get; }

    /// <summary>The last dirty item, or -1 when unknown.</summary>
    public int LastIndex { get; }

    /// <summary>What caused the change.</summary>
    public KumikoChangeOrigin Origin { get; }
}

/// <summary>Handles <see cref="KumikoSemanticTree.Changed"/>. The change is passed by reference, so raising it allocates nothing.</summary>
/// <param name="sender">The tree.</param>
/// <param name="change">The change.</param>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public delegate void KumikoSemanticsChangedHandler(KumikoSemanticTree sender, in KumikoSemanticsChange change);

/// <summary>Handles <see cref="KumikoSemanticTree.Announcement"/>.</summary>
/// <param name="sender">The tree.</param>
/// <param name="message">The localized text to speak.</param>
/// <param name="priority">Whether it may interrupt.</param>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public delegate void KumikoAnnouncementHandler(KumikoSemanticTree sender, string message, KumikoAnnouncementPriority priority);

/// <summary>How urgently an announcement is spoken.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoAnnouncementPriority
{
    /// <summary>After what the screen reader is saying now.</summary>
    Polite,

    /// <summary>At once, such as a validation error.</summary>
    Assertive,
}
