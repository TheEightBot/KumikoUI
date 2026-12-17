#if BROWSERWASM
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
#endif

namespace KumikoUI.Uno.Input;

/// <summary>
/// CSS media queries of the browser the WebAssembly head runs in (#101): whether the user asked for reduced motion
/// (<c>prefers-reduced-motion: reduce</c>) and whether the main pointer is a finger (<c>pointer: coarse</c>), and the
/// page's text size. Every other head answers false or null.
/// </summary>
internal static partial class BrowserMedia
{
    /// <summary>Whether the browser reports <c>prefers-reduced-motion: reduce</c>.</summary>
    public static bool PrefersReducedMotion => Matches("(prefers-reduced-motion: reduce)");

    /// <summary>Whether the browser's main pointer is coarse (a touch screen).</summary>
    public static bool HasCoarsePointer => Matches("(pointer: coarse)");

    /// <summary>
    /// The font size of the page's root element over the 16 px of a browser with default settings (#367), or null
    /// outside a browser or when it cannot be read.
    /// </summary>
    public static double? RootFontScale
    {
        get
        {
#if BROWSERWASM
            if (!OperatingSystem.IsBrowser()) return null;
            try
            {
                using var document = JSHost.GlobalThis.GetPropertyAsJSObject("document");
                using var root = document?.GetPropertyAsJSObject("documentElement");
                if (root == null) return null;
                using var style = GetComputedStyle(root);
                return ParseFontScale(style.GetPropertyAsString("fontSize"));
            }
            catch (Exception)
            {
                return null;
            }
#else
            return null;
#endif
        }
    }

    /// <summary>A computed CSS font size (<c>"20px"</c>) over 16 px, or null for anything else.</summary>
    internal static double? ParseFontScale(string? fontSize) =>
        fontSize is { Length: > 2 } && fontSize.EndsWith("px", StringComparison.Ordinal) &&
        double.TryParse(fontSize.AsSpan(0, fontSize.Length - 2), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double pixels) && pixels > 0
            ? pixels / 16
            : null;

    private static bool Matches(string query)
    {
#if BROWSERWASM
        if (!OperatingSystem.IsBrowser()) return false;
        try
        {
            using var list = MatchMedia(query);
            return list.GetPropertyAsBoolean("matches");
        }
        catch (Exception)
        {
            return false; // no matchMedia (a worker, an old browser): nothing to honor
        }
#else
        return false;
#endif
    }

#if BROWSERWASM
    /// <summary>
    /// Writes text to the clipboard and answers whether the browser took it: not without a user's key or click, and never
    /// on a page that is not served securely.
    /// </summary>
    public static async Task<bool> TryWriteClipboardAsync(string text)
    {
        if (!OperatingSystem.IsBrowser()) return false;
        try
        {
            await WriteClipboardText(text);
            return true;
        }
        catch (Exception)
        {
            return false; // refused, or the page has no clipboard
        }
    }

    [JSImport("globalThis.navigator.clipboard.writeText")]
    [SupportedOSPlatform("browser")]
    private static partial Task WriteClipboardText(string text);

    [JSImport("globalThis.matchMedia")]
    [SupportedOSPlatform("browser")]
    private static partial JSObject MatchMedia(string query);

    [JSImport("globalThis.getComputedStyle")]
    [SupportedOSPlatform("browser")]
    private static partial JSObject GetComputedStyle(JSObject element);
#endif
}
