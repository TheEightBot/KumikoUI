using KumikoUI.Core.Models;

namespace KumikoUI.Core.Components;

/// <summary>
/// Provides data for <c>FilterPopupShown</c>: the column whose filter popup is now open and the popup, the built-in
/// <see cref="DrawnFilterPopup"/> or the component the column's <see cref="KumikoColumn.FilterPopupFactory"/> returned.
/// </summary>
public sealed class KumikoFilterPopupEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoFilterPopupEventArgs"/> class.</summary>
    /// <param name="column">The column the popup filters.</param>
    /// <param name="popup">The popup that is open.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> or <paramref name="popup"/> is null.</exception>
    public KumikoFilterPopupEventArgs(KumikoColumn column, DrawnComponent popup)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(popup);
        Column = column;
        Popup = popup;
    }

    /// <summary>The column the popup filters.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The popup that is open: a <see cref="DrawnFilterPopup"/>, or the column's custom component.</summary>
    public DrawnComponent Popup { get; }
}
