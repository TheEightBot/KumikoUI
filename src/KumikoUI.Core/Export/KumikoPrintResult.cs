namespace KumikoUI.Core.Export;

/// <summary>The outcome of printing through an <see cref="IKumikoPrintService"/>.</summary>
public enum KumikoPrintResult
{
    /// <summary>
    /// The job was handed to the print system. The browser only reports that its print dialog was opened, so there this
    /// also covers a dialog the user closed without printing.
    /// </summary>
    Printed,

    /// <summary>The user closed the print dialog without printing.</summary>
    Canceled,

    /// <summary>
    /// The platform has no print service the grid can use, or no print service was assigned; nothing was written or shown.
    /// </summary>
    NotSupported,

    /// <summary>The platform reported an error, or could not show the print dialog.</summary>
    Failed,
}
