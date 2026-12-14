namespace KumikoUI.Hosting;

/// <summary>
/// What the operating system says about contrast and text size (#367). Each host has one over its platform; tests use a
/// fake. A platform that cannot tell answers false and 1.
/// </summary>
internal interface ISystemAccessibilitySettings
{
    /// <summary>Whether the user asked the system for higher contrast.</summary>
    bool HighContrast { get; }

    /// <summary>The user's text size as a factor of the system's default size.</summary>
    double TextScale { get; }

    /// <summary>Starts calling <paramref name="changed"/>, on any thread, when either value may have changed.</summary>
    void Subscribe(Action changed);

    /// <summary>Stops calling back and releases the system's hold on this object.</summary>
    void Unsubscribe();
}
