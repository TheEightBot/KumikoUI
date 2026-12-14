namespace KumikoUI.Core.Models;

/// <summary>
/// Decides which built-in theme a host should apply, given what the app assigned (<c>Theme</c>,
/// <c>GridStyle</c>, <c>FollowSystemTheme</c>) and the operating system theme. Each method returns the theme
/// preset the host must create and apply now, or null when nothing needs to change. Hosts own the
/// style instance; this type only holds the precedence rules so both hosts behave the same.
/// </summary>
/// <remarks>
/// Precedence: the last of Theme and GridStyle assigned wins; assigning either turns system following off unless
/// following was set explicitly (an explicit value always wins, in either order). Assigning a theme always
/// applies its preset unless the current style already is that untouched preset, so assigning the theme the
/// grid already reports after a custom style was assigned still replaces the custom style.
/// </remarks>
public sealed class KumikoAppearance
{
    private bool _explicit;
    private bool? _followExplicit;

    /// <summary>The preset the current style was created from, or null when the app supplied the style.</summary>
    public KumikoThemeMode? AppliedTheme { get; private set; } = KumikoThemeMode.Light;

    /// <summary>Whether the grid follows the system theme right now.</summary>
    public bool ShouldFollowSystem => _followExplicit ?? !_explicit;

    /// <summary>Records an explicit theme assignment; returns the preset to apply, or null if already applied.</summary>
    public KumikoThemeMode? ThemeAssigned(KumikoThemeMode theme)
    {
        _explicit = true;
        return Apply(AppliedTheme == theme ? null : theme);
    }

    /// <summary>Records an explicit style assignment; the host applies the style itself.</summary>
    public void StyleAssigned()
    {
        _explicit = true;
        AppliedTheme = null;
    }

    /// <summary>Records an explicit follow setting; returns the preset to apply, or null.</summary>
    public KumikoThemeMode? FollowAssigned(bool follow, KumikoThemeMode theme, KumikoThemeMode system)
    {
        _followExplicit = follow;
        if (follow) return Apply(system);
        return AppliedTheme != null ? Apply(theme) : null;
    }

    /// <summary>Returns the preset to apply for the system theme when following and it differs, else null.</summary>
    public KumikoThemeMode? SystemThemeChanged(KumikoThemeMode system)
        => ShouldFollowSystem && AppliedTheme != system ? Apply(system) : null;

    /// <summary>Returns the theme a style reset (assigning a null style) should apply.</summary>
    public KumikoThemeMode Resolve(KumikoThemeMode theme, KumikoThemeMode system)
        => Apply(ShouldFollowSystem ? system : theme)!.Value;

    /// <summary>
    /// Takes up values a host found set on the control without a change having been reported, because they equal the
    /// property's default (a binding to a theme that is Light). An assignment that was reported is newer than anything
    /// known about these, so they only count where nothing was. Returns the preset to apply, or null.
    /// </summary>
    /// <param name="themeSet">Whether the control's <c>Theme</c> has a value of its own.</param>
    /// <param name="theme">The control's <c>Theme</c>.</param>
    /// <param name="follow">The control's <c>FollowSystemTheme</c> when it has a value of its own, else null.</param>
    /// <param name="system">The system theme.</param>
    internal KumikoThemeMode? UnreportedValuesFound(bool themeSet, KumikoThemeMode theme, bool? follow, KumikoThemeMode system)
    {
        KumikoThemeMode? apply = themeSet && !_explicit ? ThemeAssigned(theme) : null;
        return follow is { } value && _followExplicit == null ? FollowAssigned(value, theme, system) ?? apply : apply;
    }

    /// <summary>
    /// The system theme a host passes to the methods above: high contrast when the operating system asks for it and the
    /// grid honors it, whatever the light or dark theme; else dark or light (#367).
    /// </summary>
    /// <param name="dark">Whether the system theme is dark.</param>
    /// <param name="highContrast">Whether the operating system asks for higher contrast.</param>
    /// <param name="followContrast">The grid's <c>FollowSystemContrast</c>.</param>
    internal static KumikoThemeMode SystemTheme(bool dark, bool highContrast, bool followContrast) =>
        highContrast && followContrast ? KumikoThemeMode.HighContrast
        : dark ? KumikoThemeMode.Dark : KumikoThemeMode.Light;

    private KumikoThemeMode? Apply(KumikoThemeMode? theme)
    {
        if (theme != null) AppliedTheme = theme;
        return theme;
    }
}
