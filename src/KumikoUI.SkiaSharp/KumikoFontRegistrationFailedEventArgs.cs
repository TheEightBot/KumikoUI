namespace KumikoUI.SkiaSharp;

/// <summary>
/// Describes a font that a host's <c>KumikoFonts</c> helper could not register: the family it was to be
/// registered under, where the font was to be read from, and why it failed.
/// </summary>
/// <remarks>
/// The app-package helpers of <c>KumikoUI.Maui</c> and <c>KumikoUI.Uno</c> never throw for a missing or
/// unreadable font; the grid falls back to the system font instead. Handle their <c>RegistrationFailed</c>
/// event to log the failure in Release builds (#540).
/// </remarks>
public sealed class KumikoFontRegistrationFailedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="family">The family name the font was to be registered under.</param>
    /// <param name="source">Where the font was to be read from, such as an <c>ms-appx:///</c> URI or a file name.</param>
    /// <param name="exception">The exception that stopped the registration.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="family"/>, <paramref name="source"/> or <paramref name="exception"/> is <c>null</c>.
    /// </exception>
    public KumikoFontRegistrationFailedEventArgs(string family, string source, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(exception);
        Family = family;
        Source = source;
        Exception = exception;
    }

    /// <summary>Gets the family name the font was to be registered under.</summary>
    public string Family { get; }

    /// <summary>Gets where the font was to be read from, such as an <c>ms-appx:///</c> URI or a file name.</summary>
    public string Source { get; }

    /// <summary>Gets the exception that stopped the registration.</summary>
    public Exception Exception { get; }
}
