#if __ANDROID__
using Android.Content;
using Android.Content.Res;

namespace KumikoUI.Uno;

/// <summary>
/// Tells when Android's font size changes while the app runs (#367). Uno 7.0.65 gives the new <c>TextScaleFactor</c> there but
/// never raises <c>UISettings.TextScaleFactorChanged</c>.
/// </summary>
internal sealed class AndroidTextSizeListener : Java.Lang.Object, IComponentCallbacks
{
    private readonly Context _context;
    private readonly Action _changed;
    private float _fontScale;

    /// <summary>Starts listening; <see cref="Stop"/> ends it.</summary>
    public AndroidTextSizeListener(Action changed)
    {
        _context = global::Android.App.Application.Context;
        _changed = changed;
        _fontScale = _context.Resources?.Configuration?.FontScale ?? 1;
        _context.RegisterComponentCallbacks(this);
    }

    /// <summary>Stops listening: Android holds the listener until then.</summary>
    public void Stop() => _context.UnregisterComponentCallbacks(this);

    /// <inheritdoc/>
    public void OnConfigurationChanged(Configuration newConfig)
    {
        if (newConfig.FontScale == _fontScale) return;
        _fontScale = newConfig.FontScale;
        _changed();
    }

    /// <inheritdoc/>
    public void OnLowMemory()
    {
    }
}
#endif
