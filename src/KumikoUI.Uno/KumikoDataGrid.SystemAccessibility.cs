using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The system's accessibility settings (#367): <see cref="FollowSystemContrast"/>, <see cref="TextScaling"/>,
/// <see cref="TextScale"/> and <see cref="EffectiveTextScale"/>.
/// </summary>
/// <remarks>
/// The settings are read when they are needed and followed while the grid is loaded, as the theme is
/// (KumikoDataGrid.Theming.cs).
/// </remarks>
public partial class KumikoDataGrid
{
    private readonly SystemAccessibilityFollower _systemAccessibility;

    /// <summary>The system's settings behind the grid; tests replace them.</summary>
    internal SystemAccessibilityFollower SystemAccessibility => _systemAccessibility;

    // ── FollowSystemContrast ──

    /// <summary>Identifies the <see cref="FollowSystemContrast"/> dependency property.</summary>
    public static readonly DependencyProperty FollowSystemContrastProperty =
        DependencyProperty.Register(
            nameof(FollowSystemContrast), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(true, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._systemAccessibility.FollowContrast = (bool)e.NewValue;
                view.ApplySystemThemeIfFollowing();
            }));

    /// <summary>
    /// Gets or sets whether the grid switches to <see cref="KumikoThemeMode.HighContrast"/> while the operating system
    /// asks for higher contrast, and back when it stops. It applies only while the grid follows the element theme
    /// (<see cref="FollowSystemTheme"/>), so a grid with a <see cref="Theme"/> or <see cref="GridStyle"/> of its own is
    /// not touched. True by default.
    /// </summary>
    /// <remarks>
    /// Windows: contrast themes. Browser: <c>prefers-contrast: more</c> and <c>forced-colors</c>. The other heads report
    /// what Uno reads from their system (<c>AccessibilitySettings.HighContrast</c>).
    /// </remarks>
    public bool FollowSystemContrast
    {
        get => (bool)GetValue(FollowSystemContrastProperty);
        set => SetValue(FollowSystemContrastProperty, value);
    }

    // ── TextScaling ──

    /// <summary>Identifies the <see cref="TextScaling"/> dependency property.</summary>
    public static readonly DependencyProperty TextScalingProperty =
        DependencyProperty.Register(
            nameof(TextScaling), typeof(KumikoTextScaling), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoTextScaling.None, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._systemAccessibility.TextScaling = (KumikoTextScaling)e.NewValue;
                view.SyncTextScale();
            }));

    /// <summary>
    /// Gets or sets whether the grid's text follows the operating system's text size. With
    /// <see cref="KumikoTextScaling.FollowSystem"/>, fonts and the heights of rows, the header, summaries and the group
    /// panel are multiplied by the system's factor and <see cref="TextScale"/>; column widths stay. The style you assigned
    /// is not modified. <see cref="KumikoTextScaling.None"/>, the default, leaves the size to the style.
    /// </summary>
    /// <remarks>
    /// The factor is <c>UISettings.TextScaleFactor</c>; in the browser, the font size of the page's root element over
    /// 16 px, read when the grid loads.
    /// </remarks>
    public KumikoTextScaling TextScaling
    {
        get => (KumikoTextScaling)GetValue(TextScalingProperty);
        set => SetValue(TextScalingProperty, value);
    }

    // ── TextScale ──

    /// <summary>Identifies the <see cref="TextScale"/> dependency property.</summary>
    public static readonly DependencyProperty TextScaleProperty =
        DependencyProperty.Register(
            nameof(TextScale), typeof(double), typeof(KumikoDataGrid),
            new PropertyMetadata(1d, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._systemAccessibility.TextScale = (double)e.NewValue;
                view.SyncTextScale();
            }));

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
    /// <see cref="TextScaling"/> follows it, within 0.5 to 3.
    /// </summary>
    public double EffectiveTextScale => _engine.TextScale;

    // ── Plumbing ──

    /// <summary>The grid is loaded: take up what changed meanwhile and follow the system.</summary>
    private void ConnectSystemAccessibility()
    {
        _systemAccessibility.Attach();
        ApplySystemAccessibility();
    }

    private void OnSystemAccessibilityChanged()
    {
        if (DispatcherQueue is { HasThreadAccess: false } queue) queue.TryEnqueue(ApplySystemAccessibility);
        else ApplySystemAccessibility();
    }

    private void ApplySystemAccessibility()
    {
        ApplySystemThemeIfFollowing();
        SyncTextScale();
    }

    private void SyncTextScale()
    {
        if (_systemAccessibility.ApplyTextScale(_engine)) InvalidateSurface();
    }
}
