namespace KumikoUI.Core.Editing;

/// <summary>
/// Event data raised before a host shows a <see cref="KumikoEditForm"/> (#364). Set <see cref="Cancel"/> to show no form,
/// or <see cref="Handled"/> to show your own UI for <see cref="Form"/> (a side panel, a page of your app) instead of the
/// built-in one; your UI then calls <see cref="KumikoEditForm.TryCommit()"/> or <see cref="KumikoEditForm.Cancel"/>.
/// </summary>
public sealed class KumikoEditFormOpeningEventArgs : EventArgs
{
    /// <summary>Initializes the event data.</summary>
    /// <param name="form">The form about to be shown.</param>
    public KumikoEditFormOpeningEventArgs(KumikoEditForm form) =>
        Form = form ?? throw new ArgumentNullException(nameof(form));

    /// <summary>The form about to be shown: the item, its fields and the commit and cancel operations.</summary>
    public KumikoEditForm Form { get; }

    /// <summary>
    /// Set to true when the handler shows its own UI for <see cref="Form"/>: the built-in form is not shown, and the
    /// handler's UI commits or cancels the form.
    /// </summary>
    public bool Handled { get; set; }

    /// <summary>Set to true to show no form at all. The form is canceled.</summary>
    public bool Cancel { get; set; }
}
