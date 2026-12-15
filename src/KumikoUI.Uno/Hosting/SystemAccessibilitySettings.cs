using KumikoUI.Hosting;
using KumikoUI.Uno.Input;
using Windows.UI.ViewManagement;

namespace KumikoUI.Uno;

/// <summary>
/// The contrast and text size settings of the head the app runs on (#367): <c>AccessibilitySettings</c> and
/// <c>UISettings</c>, which Uno implements per system, and the root font size of the page in a browser. A head that
/// fails to answer counts as one without the setting.
/// </summary>
internal sealed class SystemAccessibilitySettings : ISystemAccessibilitySettings
{
    // Kept while subscribed: Uno holds both objects weakly
    private UISettings? _uiSettings;
    private AccessibilitySettings? _accessibility;
    private Action? _changed;
#if __ANDROID__
    private AndroidTextSizeListener? _androidTextSize;
#elif __IOS__
    private Foundation.NSObject? _iosTextSize;
#endif

    /// <inheritdoc/>
    public bool HighContrast
    {
        get
        {
            try
            {
                return (_accessibility ?? new AccessibilitySettings()).HighContrast;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <inheritdoc/>
    public double TextScale
    {
        get
        {
            try
            {
                return BrowserMedia.RootFontScale ?? (_uiSettings ?? new UISettings()).TextScaleFactor;
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }

    /// <inheritdoc/>
    public void Subscribe(Action changed)
    {
        _changed = changed;
        try
        {
            _uiSettings = new UISettings();
            _uiSettings.TextScaleFactorChanged += OnSettingsChanged;
#if __ANDROID__
            _androidTextSize = new AndroidTextSizeListener(() => _changed?.Invoke());
#elif __IOS__
            // Uno 7.0.65 gives the new TextScaleFactor here but never raises TextScaleFactorChanged
            _iosTextSize = UIKit.UIApplication.Notifications.ObserveContentSizeCategoryChanged((_, _) => _changed?.Invoke());
#endif
            _accessibility = new AccessibilitySettings();
#if WINDOWS
            // A contrast theme changes the system colors. HighContrastChanged is raised only for apps with a CoreWindow,
            // which a desktop app does not have.
            _uiSettings.ColorValuesChanged += OnSettingsChanged;
#else
            _accessibility.HighContrastChanged += OnContrastChanged;
#endif
        }
        catch (Exception)
        {
            // The head cannot tell about changes; the values are still read on each load
        }
    }

    /// <inheritdoc/>
    public void Unsubscribe()
    {
        _changed = null;
#if __ANDROID__
        _androidTextSize?.Stop();
        _androidTextSize = null;
#elif __IOS__
        _iosTextSize?.Dispose(); // which ends the observation
        _iosTextSize = null;
#endif
        if (_uiSettings != null)
        {
            _uiSettings.TextScaleFactorChanged -= OnSettingsChanged;
#if WINDOWS
            _uiSettings.ColorValuesChanged -= OnSettingsChanged;
#endif
        }
#if !WINDOWS
        if (_accessibility != null) _accessibility.HighContrastChanged -= OnContrastChanged;
#endif
        _uiSettings = null;
        _accessibility = null;
    }

    private void OnSettingsChanged(UISettings sender, object args) => _changed?.Invoke();

#if !WINDOWS
    private void OnContrastChanged(AccessibilitySettings sender, object args) => _changed?.Invoke();
#endif
}
