using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// The system's accessibility settings (#367): <see cref="FollowSystemContrast"/>, <see cref="TextScaling"/>,
/// <see cref="TextScale"/> and <see cref="EffectiveTextScale"/>.
/// </summary>
/// <remarks>
/// The settings are read when they are needed and followed while the grid has a handler, as the theme is
/// (KumikoDataGrid.Theming.cs).
/// </remarks>
public partial class KumikoDataGrid
{
    private readonly SystemAccessibilityFollower _systemAccessibility;

    /// <summary>The system's settings behind the grid; tests replace them.</summary>
    internal SystemAccessibilityFollower SystemAccessibility => _systemAccessibility;

    // ── FollowSystemContrast ──

    /// <summary>Identifies the <see cref="FollowSystemContrast"/> bindable property.</summary>
    public static readonly BindableProperty FollowSystemContrastProperty = BindableProperty.Create(
        nameof(FollowSystemContrast), typeof(bool), typeof(KumikoDataGrid), true,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._systemAccessibility.FollowContrast = (bool)n;
            view.ApplySystemThemeIfFollowing();
        });

    /// <summary>
    /// Gets or sets whether the grid switches to <see cref="KumikoThemeMode.HighContrast"/> while the operating system
    /// asks for higher contrast, and back when it stops. It applies only while the grid follows the system theme
    /// (<see cref="FollowSystemTheme"/>), so a grid with a <see cref="Theme"/> or <see cref="GridStyle"/> of its own is
    /// not touched. True by default.
    /// </summary>
    /// <remarks>
    /// Windows: contrast themes. iOS and Mac Catalyst: Increase Contrast. Android has no such setting to read.
    /// </remarks>
    public bool FollowSystemContrast
    {
        get => (bool)GetValue(FollowSystemContrastProperty);
        set => SetValue(FollowSystemContrastProperty, value);
    }

    // ── TextScaling ──

    /// <summary>Identifies the <see cref="TextScaling"/> bindable property.</summary>
    public static readonly BindableProperty TextScalingProperty = BindableProperty.Create(
        nameof(TextScaling), typeof(KumikoTextScaling), typeof(KumikoDataGrid), KumikoTextScaling.None,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._systemAccessibility.TextScaling = (KumikoTextScaling)n;
            view.SyncTextScale();
        });

    /// <summary>
    /// Gets or sets whether the grid's text follows the operating system's text size. With
    /// <see cref="KumikoTextScaling.FollowSystem"/>, fonts and the heights of rows, the header, summaries and the group
    /// panel are multiplied by the system's factor and <see cref="TextScale"/>; column widths stay. The style you assigned
    /// is not modified. <see cref="KumikoTextScaling.None"/>, the default, leaves the size to the style.
    /// </summary>
    /// <remarks>
    /// Windows: Text size. iOS: Dynamic Type. Android: Font size. Mac Catalyst has no text size setting for most apps.
    /// </remarks>
    public KumikoTextScaling TextScaling
    {
        get => (KumikoTextScaling)GetValue(TextScalingProperty);
        set => SetValue(TextScalingProperty, value);
    }

    // ── TextScale ──

    /// <summary>Identifies the <see cref="TextScale"/> bindable property.</summary>
    public static readonly BindableProperty TextScaleProperty = BindableProperty.Create(
        nameof(TextScale), typeof(double), typeof(KumikoDataGrid), 1d,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._systemAccessibility.TextScale = (double)n;
            view.SyncTextScale();
        });

    /// <summary>
    /// Gets or sets a factor for the size of the grid's text and rows, on top of the system's
    /// (<see cref="TextScaling"/>); it works without following the system too. 1 by default; values outside 0.5 to 3 are
    /// brought inside.
    /// </summary>
    public double TextScale
    {
        get => (double)GetValue(TextScaleProperty);
        set => SetValue(TextScaleProperty, value);
    }

    /// <summary>
    /// Gets the factor the grid's text is drawn at: <see cref="TextScale"/> times the system's text size when
    /// <see cref="TextScaling"/> follows it, within 0.5 to 3. Raises
    /// <see cref="BindableObject.PropertyChanged"/> when it changes.
    /// </summary>
    public double EffectiveTextScale => _engine.TextScale;

    // ── Plumbing ──

    /// <summary>The grid has a handler: take up what changed meanwhile and follow the system.</summary>
    private void ConnectSystemAccessibility()
    {
        _systemAccessibility.Attach();
        ApplySystemAccessibility();
    }

    private void OnSystemAccessibilityChanged()
    {
        if (Dispatcher.IsDispatchRequired) Dispatcher.Dispatch(ApplySystemAccessibility);
        else ApplySystemAccessibility();
    }

    private void ApplySystemAccessibility()
    {
        ApplySystemThemeIfFollowing();
        SyncTextScale();
    }

    private void SyncTextScale()
    {
        if (!_systemAccessibility.ApplyTextScale(_engine)) return;
        OnPropertyChanged(nameof(EffectiveTextScale));
        InvalidateSurface();
    }
}
