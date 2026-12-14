using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// Describes one control to assistive technology: which elements it has, what they are called, where they are and what they can
/// do. Each control implements it once; a <see cref="KumikoSemanticTree"/> delivers it to every host. UI thread only.
/// </summary>
/// <remarks>
/// <para>
/// A source is asked; it never pushes. It tells the tree that something changed through the <see cref="IKumikoSemanticSink"/> it
/// is given in <see cref="Attach"/>, and subscribes to its control's events only while it has one, so a control nobody inspects
/// pays nothing.
/// </para>
/// <para>
/// Only realized elements are children: what is visible, the focused element with its ancestors, and bands that are always on
/// screen. <see cref="TryGetNode"/> and <see cref="GetItem"/> answer for any element, realized or not.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IKumikoElementSource
{
    /// <summary>The control's root element.</summary>
    KumikoSemanticId Root { get; }

    /// <summary>The control's single focus point (the current cell, the open editor or popup), or empty.</summary>
    KumikoSemanticId Focused { get; }

    /// <summary>How <see cref="KumikoSemanticId.Key"/> values are compared, or null for their own equality.</summary>
    IEqualityComparer<object>? KeyComparer { get; }

    /// <summary>
    /// Starts reporting changes to <paramref name="sink"/>, or stops when it is null. The source subscribes to nothing while it
    /// has no sink.
    /// </summary>
    /// <param name="sink">Where to report changes, or null to detach.</param>
    void Attach(IKumikoSemanticSink? sink);

    /// <summary>
    /// Called at the start of every flush while something listens: compare what is cheaper to poll than to follow (scroll
    /// offsets, sizes) with the last flush and report the differences. It must not allocate when nothing changed. Does nothing
    /// by default.
    /// </summary>
    void Poll()
    {
    }

    /// <summary>Describes an element, realized or not.</summary>
    /// <param name="id">The element.</param>
    /// <param name="node">The element as it is now.</param>
    /// <returns>False when the element does not exist (any more).</returns>
    bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node);

    /// <summary>Adds the realized children of an element to <paramref name="buffer"/>, in reading order. Never clears the buffer.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="buffer">Receives the ids.</param>
    void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer);

    /// <summary>Describes a container's size.</summary>
    /// <param name="container">The container.</param>
    /// <param name="info">Its size and kind.</param>
    /// <returns>False when the element is not a container with rows or items.</returns>
    bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info);

    /// <summary>The element at a row and column of a container, realized or not.</summary>
    /// <param name="container">The container.</param>
    /// <param name="row">The 0-based row, header rows included.</param>
    /// <param name="column">The 0-based column, or -1 for the row itself.</param>
    /// <returns>The element, or an empty id when the position is out of range.</returns>
    KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column);

    /// <summary>
    /// Adds the selected items of a container to <paramref name="buffer"/>, in reading order, realized or not. By default it
    /// looks at every item; a source that knows its selection answers without that.
    /// </summary>
    /// <param name="container">The container.</param>
    /// <param name="maximum">How many ids to add at most.</param>
    /// <param name="buffer">Receives the ids.</param>
    void GetSelection(in KumikoSemanticId container, int maximum, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!TryGetCollection(container, out var info) || info.Selection == KumikoSelectionKind.None) return;
        int left = Math.Min(maximum, info.SelectedCount);
        for (int row = info.HeaderRowCount; row < info.RowCount && left > 0; row++)
        {
            var item = GetItem(container, row, -1);
            if (!TryGetNode(item, out var node) || (node.States & KumikoSemanticStates.Selected) == 0) continue;
            buffer.Add(item);
            left--;
        }
    }

    /// <summary>Adds the headers that describe an element to <paramref name="buffer"/>.</summary>
    /// <param name="item">The element.</param>
    /// <param name="axis">Row or column headers.</param>
    /// <param name="buffer">Receives the ids.</param>
    void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer);

    /// <summary>Adds the actions of an element that are not in <see cref="KumikoSemanticActions"/> to <paramref name="buffer"/>.</summary>
    /// <param name="id">The element.</param>
    /// <param name="buffer">Receives the actions.</param>
    void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer);

    /// <summary>The deepest element at a point.</summary>
    /// <param name="x">Device-independent pixels from the control's left edge.</param>
    /// <param name="y">Device-independent pixels from the control's top edge.</param>
    /// <returns>The element, or an empty id when the point is outside the control.</returns>
    KumikoSemanticId HitTest(float x, float y);

    /// <summary>Runs an action the way the keyboard or a pointer would.</summary>
    /// <param name="id">The element.</param>
    /// <param name="action">One action from the element's <see cref="KumikoSemanticNode.Actions"/>.</param>
    /// <param name="args">The action's arguments.</param>
    /// <returns>Whether the control did it.</returns>
    bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args);
}

/// <summary>Receives the changes of an <see cref="IKumikoElementSource"/>. The tree implements it.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IKumikoSemanticSink
{
    /// <summary>Records a change. It is merged with others and published on the next flush, never from inside this call.</summary>
    /// <param name="change">What changed.</param>
    void Invalidate(in KumikoSemanticsChange change);

    /// <summary>Asks the host to speak a message.</summary>
    /// <param name="message">The localized text.</param>
    /// <param name="priority">Whether it may interrupt.</param>
    void Announce(string message, KumikoAnnouncementPriority priority);
}
