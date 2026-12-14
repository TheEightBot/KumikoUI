using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;

namespace KumikoUI.Hosting;

/// <summary>
/// The part of following the system's contrast and text size that both hosts share (#367): which theme the system asks
/// for, which scale the grid draws at, and when to listen to the system (only while the control is attached and follows
/// one of the two). The system's notifications outlive the control, so they reach the follower through a weak reference: a
/// control that is dropped without being disconnected can still be collected.
/// </summary>
internal sealed class SystemAccessibilityFollower
{
    private readonly Action _changed;
    private ISystemAccessibilitySettings _settings;
    private bool _attached, _subscribed;

    /// <summary>Creates a follower that calls <paramref name="changed"/>, on any thread, when the system changed.</summary>
    public SystemAccessibilityFollower(ISystemAccessibilitySettings settings, Action changed)
    {
        _settings = settings;
        _changed = changed;
    }

    /// <summary>Whether the control follows the system's theme at all; contrast matters only then.</summary>
    public bool FollowTheme
    {
        get;
        set { field = value; UpdateSubscription(); }
    } = true;

    /// <summary>Whether the system's contrast setting picks the theme (the hosts' <c>FollowSystemContrast</c>).</summary>
    public bool FollowContrast
    {
        get;
        set { field = value; UpdateSubscription(); }
    } = true;

    /// <summary>Whether the system's text size applies (the hosts' <c>TextScaling</c>).</summary>
    public KumikoTextScaling TextScaling
    {
        get;
        set { field = value; UpdateSubscription(); }
    }

    /// <summary>The app's own factor (the hosts' <c>TextScale</c>).</summary>
    public double TextScale { get; set; } = 1;

    /// <summary>Replaces the platform's settings with a fake one.</summary>
    internal void UseSettings(ISystemAccessibilitySettings settings)
    {
        bool attached = _attached;
        Detach();
        _settings = settings;
        if (attached) Attach();
    }

    /// <summary>The theme the system asks for, given whether its theme is dark.</summary>
    public KumikoThemeMode SystemTheme(bool dark) =>
        KumikoAppearance.SystemTheme(dark, FollowContrast && _settings.HighContrast, FollowContrast);

    /// <summary>Draws the grid at the current scale; true when the scale changed.</summary>
    public bool ApplyTextScale(KumikoGridEngine engine) =>
        engine.SetTextScale(TextScaling == KumikoTextScaling.FollowSystem ? _settings.TextScale : 1, TextScale);

    /// <summary>The control is on screen: listen to the system while something follows it.</summary>
    public void Attach()
    {
        _attached = true;
        UpdateSubscription();
    }

    /// <summary>The control left the screen: let go of the system, so it does not keep the control alive.</summary>
    public void Detach()
    {
        _attached = false;
        UpdateSubscription();
    }

    private void UpdateSubscription()
    {
        bool wanted = _attached && (FollowTheme && FollowContrast || TextScaling == KumikoTextScaling.FollowSystem);
        if (wanted == _subscribed) return;
        _subscribed = wanted;
        if (wanted) _settings.Subscribe(Notify(new WeakReference<SystemAccessibilityFollower>(this), _settings));
        else _settings.Unsubscribe();
    }

    // Static, so the delegate the system holds cannot capture the follower
    private static Action Notify(WeakReference<SystemAccessibilityFollower> follower, ISystemAccessibilitySettings settings) => () =>
    {
        if (follower.TryGetTarget(out var target)) target._changed();
        else settings.Unsubscribe();
    };
}
