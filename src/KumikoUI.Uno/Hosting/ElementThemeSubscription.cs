namespace KumikoUI.Uno;

/// <summary>
/// When the grid listens to its element's theme: while it is attached and follows the theme, once, whatever the order and
/// number of the calls (Uno raises <c>Loaded</c> again on navigation back).
/// </summary>
internal sealed class ElementThemeSubscription(Action subscribe, Action unsubscribe)
{
    private bool _attached, _subscribed;

    /// <summary>Whether the grid follows the element theme.</summary>
    public bool Follow
    {
        get;
        set { field = value; Update(); }
    }

    /// <summary>The grid was created or loaded.</summary>
    public void Attach()
    {
        _attached = true;
        Update();
    }

    /// <summary>The grid was unloaded.</summary>
    public void Detach()
    {
        _attached = false;
        Update();
    }

    private void Update()
    {
        bool wanted = _attached && Follow;
        if (wanted == _subscribed) return;
        _subscribed = wanted;
        if (wanted) subscribe();
        else unsubscribe();
    }
}
