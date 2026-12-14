namespace KumikoUI.Core.Models;

/// <summary>Whether a grid's text follows the operating system's text size (#367).</summary>
public enum KumikoTextScaling
{
    /// <summary>The fonts and heights of the style are used as they are, whatever the system setting.</summary>
    None = 0,

    /// <summary>Fonts, and the heights of rows, headers, summaries and the group panel, grow and shrink with the system's text size.</summary>
    FollowSystem = 1,
}
