using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>What an <see cref="IKumikoEmptyViewRenderer"/> is told about the empty view. Valid only during the call.</summary>
public readonly struct KumikoEmptyViewContext
{
    /// <summary>Creates the context, for a test of a renderer or for drawing an empty view outside a grid.</summary>
    /// <param name="bounds">The data area.</param>
    /// <param name="kind">Why there are no rows.</param>
    /// <param name="text">The text the built-in view would draw.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="source">The grid's source.</param>
    public KumikoEmptyViewContext(KumikoRect bounds, KumikoEmptyViewKind kind, string text, KumikoStyle style, KumikoSource source)
    {
        Bounds = bounds;
        Kind = kind;
        Text = text;
        Style = style;
        Source = source;
    }

    /// <summary>
    /// The data area: below the header, grouping panel and top summaries, above a pinned footer, across the full viewport
    /// width. Empty in <see cref="IKumikoEmptyViewRenderer.GetAccessibleText"/>.
    /// </summary>
    public KumikoRect Bounds { get; }

    /// <summary>Why there are no rows.</summary>
    public KumikoEmptyViewKind Kind { get; }

    /// <summary>
    /// The text the built-in view would draw for <see cref="Kind"/> (the host's empty view text when one is set), for reuse.
    /// </summary>
    public string Text { get; }

    /// <summary>The grid's style: colors and fonts.</summary>
    public KumikoStyle Style { get; }

    /// <summary>The grid's source, for its filters and strings.</summary>
    public KumikoSource Source { get; }
}
