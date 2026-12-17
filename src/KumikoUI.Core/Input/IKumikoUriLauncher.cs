namespace KumikoUI.Core.Input;

/// <summary>
/// Opens a URI for the grid when the user activates a <see cref="Models.KumikoColumnType.Hyperlink"/> cell (#375):
/// a web page in the browser, a <c>mailto:</c> link in the mail app, a <c>tel:</c> link in the dialer. Each host
/// supplies the platform's launcher; assign another to open links in the app itself, or <c>null</c> to turn
/// launching off (<c>HyperlinkTapped</c> still fires).
/// </summary>
/// <remarks>
/// The grid only calls the launcher for the schemes <c>http</c>, <c>https</c>, <c>mailto</c> and <c>tel</c>. Any
/// other URI raises <c>HyperlinkTapped</c> with its <c>Uri</c> set and is left to the app.
/// </remarks>
public interface IKumikoUriLauncher
{
    /// <summary>Opens <paramref name="uri"/>.</summary>
    /// <param name="uri">An absolute URI whose scheme is allowed.</param>
    /// <returns>True when the platform opened it.</returns>
    Task<bool> LaunchAsync(Uri uri);
}
