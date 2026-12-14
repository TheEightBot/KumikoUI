using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Input;

/// <summary>
/// Hover and pressed feedback for a drawn control, keyed on the control's own targets: what the mouse hovers, what a
/// press started on and whether the pointer is still over it, and the last pointer position. Each method returns
/// whether what is drawn changed, so the control redraws only then, not on every move. The grid keys it on its hit
/// regions; another control keys it on whatever it hit-tests (a chart point, an appointment).
/// </summary>
/// <typeparam name="TTarget">
/// What the control draws feedback on. A small value type with value equality keeps the feedback allocation-free.
/// </typeparam>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public class KumikoPointerFeedback<TTarget> where TTarget : IEquatable<TTarget>
{
    /// <summary>Creates the feedback with <paramref name="none"/> as the value that means no target.</summary>
    /// <param name="none">The value that means no target.</param>
    public KumikoPointerFeedback(TTarget none)
    {
        None = none;
        Hover = none;
        Pressed = none;
    }

    /// <summary>The value that means no target.</summary>
    public TTarget None { get; }

    /// <summary>What a mouse or pen hovers (a control should not set it from a finger).</summary>
    public TTarget Hover { get; private set; }

    /// <summary>What the press in progress started on.</summary>
    public TTarget Pressed { get; private set; }

    /// <summary>Whether the pointer of the press in progress is still over <see cref="Pressed"/>.</summary>
    public bool IsPressedOver { get; private set; }

    /// <summary>The target drawn as pressed: <see cref="Pressed"/> while the pointer is over it, else <see cref="None"/>.</summary>
    public TTarget ActivePressed => IsPressedOver ? Pressed : None;

    /// <summary>The last pointer position's x, in control coordinates; NaN before the first.</summary>
    public float PointerX { get; private set; } = float.NaN;

    /// <summary>The last pointer position's y, in control coordinates; NaN before the first.</summary>
    public float PointerY { get; private set; } = float.NaN;

    /// <summary>Whether <paramref name="target"/> is <see cref="None"/>.</summary>
    /// <param name="target">The target to test.</param>
    /// <returns>True for no target.</returns>
    public bool IsNone(TTarget target) => target.Equals(None);

    /// <summary>Sets the hovered target.</summary>
    /// <param name="target">The target under the pointer, or <see cref="None"/>.</param>
    /// <param name="x">The pointer's x.</param>
    /// <param name="y">The pointer's y.</param>
    /// <returns>True when the hovered target changed (a redraw is needed).</returns>
    public bool SetHover(TTarget target, float x, float y)
    {
        PointerX = x;
        PointerY = y;
        bool changed = !Hover.Equals(target);
        Hover = target;
        return changed;
    }

    /// <summary>Starts a press on <paramref name="target"/>, drawn pressed while the pointer stays over it.</summary>
    /// <param name="target">The target pressed, or <see cref="None"/>.</param>
    /// <param name="x">The pointer's x.</param>
    /// <param name="y">The pointer's y.</param>
    /// <returns>True when what is drawn pressed changed.</returns>
    public bool BeginPress(TTarget target, float x, float y)
    {
        PointerX = x;
        PointerY = y;
        bool changed = !ActivePressed.Equals(target);
        Pressed = target;
        IsPressedOver = !IsNone(target);
        return changed;
    }

    /// <summary>
    /// The press moved: it is drawn pressed while <paramref name="under"/>, the target under the pointer now, is the
    /// pressed one.
    /// </summary>
    /// <param name="under">The target under the pointer now.</param>
    /// <param name="x">The pointer's x.</param>
    /// <param name="y">The pointer's y.</param>
    /// <returns>True when that changed what is drawn.</returns>
    public bool TrackPress(TTarget under, float x, float y)
    {
        PointerX = x;
        PointerY = y;
        bool over = !IsNone(Pressed) && under.Equals(Pressed);
        if (over == IsPressedOver) return false;
        IsPressedOver = over;
        return true;
    }

    /// <summary>Ends the press feedback (a release or a cancel).</summary>
    /// <returns>True when something drawn pressed no longer is.</returns>
    public bool EndPress()
    {
        bool changed = IsPressedOver;
        Pressed = None;
        IsPressedOver = false;
        return changed;
    }

    /// <summary>Clears the hover (the pointer left the control).</summary>
    /// <returns>True when something was drawn hovered.</returns>
    public bool ClearHover()
    {
        bool changed = !IsNone(Hover);
        Hover = None;
        return changed;
    }
}
