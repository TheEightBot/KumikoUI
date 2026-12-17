using KumikoUI.Core.Models;

namespace KumikoUI.Core.Kernel;

// The text scale of the grid (#367): the app's style stays as it is, and a scaled copy of it is drawn.
public sealed partial class KumikoGridEngine
{
    private readonly KumikoTextScaler _textScaler = new();
    private KumikoStyle _appStyle;

    /// <summary>The style the host was given, before the text scale; <see cref="Style"/> is the one drawn.</summary>
    internal KumikoStyle AppStyle => _appStyle;

    /// <summary>The factor the app's style is drawn at; 1 until <see cref="SetTextScale"/>.</summary>
    internal double TextScale => _textScaler.Scale;

    /// <summary>
    /// Draws the app's style larger or smaller, keeping the reader's place and a visible current cell in view.
    /// </summary>
    /// <param name="system">The system's text scale, or 1 when it is not followed.</param>
    /// <param name="app">The app's own factor.</param>
    /// <returns>True when <see cref="TextScale"/> changed.</returns>
    internal bool SetTextScale(double system, double app)
    {
        if (!_textScaler.SetScale(system, app)) return false;
        SyncStyle();
        _host?.InvalidateFrame();
        return true;
    }

    /// <summary>Takes up a new app style, a change made to it, or a new scale. Allocates only then.</summary>
    private void SyncStyle()
    {
        var effective = _textScaler.Apply(_appStyle);
        if (ReferenceEquals(effective, _style)) return;
        var before = _style;
        _style = effective;
        EditSession.Style = effective;
        if (before.TextScale != effective.TextScale)
            KumikoTextScaler.KeepPlace(Scroll, Source, Selection, before, effective);
    }
}
