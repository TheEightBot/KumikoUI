using KumikoUI.Hosting;
#if IOS || MACCATALYST
using Foundation;
using UIKit;
#elif ANDROID
using Android.Content;
using Android.Content.Res;
#elif WINDOWS
using Windows.UI.ViewManagement;
#endif

namespace KumikoUI.Maui;

/// <summary>
/// The contrast and text size settings of the platforms MAUI runs on (#367). Android has no contrast setting to read, and
/// a platform that fails to answer counts as one without the setting.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Unsubscribe releases the native objects when the control's handler disconnects.")]
internal sealed class SystemAccessibilitySettings : ISystemAccessibilitySettings
{
#if IOS || MACCATALYST
    private NSObject? _contrastObserver, _textSizeObserver;
#elif ANDROID
    private ConfigurationCallbacks? _callbacks;
#elif WINDOWS
    private UISettings? _uiSettings;
    private Action? _changed;
#endif

    /// <inheritdoc/>
    public bool HighContrast
    {
        get
        {
            try
            {
#if IOS || MACCATALYST
                return UIAccessibility.DarkerSystemColorsEnabled;
#elif WINDOWS
                return new AccessibilitySettings().HighContrast;
#else
                return false;
#endif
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
#if IOS || MACCATALYST
                // Dynamic Type: the size of body text now over its size at the default category
                using var large = UITraitCollection.Create(UIContentSizeCategory.Large);
                return UIFont.PreferredBody.PointSize / UIFont.GetPreferredFontForTextStyle(UIFontTextStyle.Body, large).PointSize;
#elif ANDROID
                return Android.App.Application.Context.Resources?.Configuration?.FontScale ?? 1;
#elif WINDOWS
                return (_uiSettings ?? new UISettings()).TextScaleFactor;
#else
                return 1;
#endif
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
#if IOS || MACCATALYST
        var center = NSNotificationCenter.DefaultCenter;
        _contrastObserver = center.AddObserver(UIView.DarkerSystemColorsStatusDidChangeNotification, _ => changed());
        _textSizeObserver = center.AddObserver(UIApplication.ContentSizeCategoryChangedNotification, _ => changed());
#elif ANDROID
        _callbacks = new ConfigurationCallbacks(changed);
        Android.App.Application.Context.RegisterComponentCallbacks(_callbacks);
#elif WINDOWS
        // A contrast theme changes the system colors. AccessibilitySettings.HighContrastChanged is raised only for apps
        // with a CoreWindow, which a desktop app does not have.
        _changed = changed;
        _uiSettings = new UISettings();
        _uiSettings.ColorValuesChanged += OnChanged;
        _uiSettings.TextScaleFactorChanged += OnChanged;
#endif
    }

    /// <inheritdoc/>
    public void Unsubscribe()
    {
#if IOS || MACCATALYST
        if (_contrastObserver != null) NSNotificationCenter.DefaultCenter.RemoveObserver(_contrastObserver);
        if (_textSizeObserver != null) NSNotificationCenter.DefaultCenter.RemoveObserver(_textSizeObserver);
        _contrastObserver?.Dispose();
        _textSizeObserver?.Dispose();
        _contrastObserver = _textSizeObserver = null;
#elif ANDROID
        if (_callbacks != null)
        {
            Android.App.Application.Context.UnregisterComponentCallbacks(_callbacks);
            _callbacks.Dispose();
        }
        _callbacks = null;
#elif WINDOWS
        if (_uiSettings != null)
        {
            _uiSettings.ColorValuesChanged -= OnChanged;
            _uiSettings.TextScaleFactorChanged -= OnChanged;
        }
        _uiSettings = null;
        _changed = null;
#endif
    }

#if WINDOWS
    private void OnChanged(UISettings sender, object args) => _changed?.Invoke();
#elif ANDROID
    /// <summary>Tells when the configuration, and with it the font scale, changed without a new activity.</summary>
    private sealed class ConfigurationCallbacks(Action changed) : Java.Lang.Object, IComponentCallbacks
    {
        public void OnConfigurationChanged(Configuration newConfig) => changed();

        public void OnLowMemory() { }
    }
#endif
}
