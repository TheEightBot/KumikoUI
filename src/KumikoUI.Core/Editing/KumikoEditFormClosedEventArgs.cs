namespace KumikoUI.Core.Editing;

/// <summary>Event data for a <see cref="KumikoEditForm"/> that closed, saved or canceled (#364).</summary>
public sealed class KumikoEditFormClosedEventArgs : EventArgs
{
    /// <summary>Initializes the event data.</summary>
    /// <param name="form">The form that closed.</param>
    /// <param name="committed">Whether the form saved its values (true) or was canceled (false).</param>
    public KumikoEditFormClosedEventArgs(KumikoEditForm form, bool committed)
    {
        Form = form ?? throw new ArgumentNullException(nameof(form));
        Committed = committed;
    }

    /// <summary>The form that closed.</summary>
    public KumikoEditForm Form { get; }

    /// <summary>
    /// Whether the form saved: its changed values were written to the item (and a new item was added to the items
    /// source). False when it was canceled and nothing was written.
    /// </summary>
    public bool Committed { get; }
}
