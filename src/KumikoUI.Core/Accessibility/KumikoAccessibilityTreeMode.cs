namespace KumikoUI.Core.Accessibility;

/// <summary>Whether a control shows its inner elements (rows, cells, headers) to assistive technologies.</summary>
public enum KumikoAccessibilityTreeMode
{
    /// <summary>
    /// The elements are built when an assistive technology first asks for them, on platforms that support it; elsewhere the
    /// control stays one element.
    /// </summary>
    Auto,

    /// <summary>The control is always one element with a name, a hint and announcements.</summary>
    Off,
}
