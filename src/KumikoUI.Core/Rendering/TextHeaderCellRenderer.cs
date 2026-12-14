using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// The built-in header renderer: draws <see cref="Models.KumikoColumn.Header"/> as one line in
/// <see cref="HeaderCellRenderContext.TextPaint"/>, or wrapped as <see cref="KumikoColumn.HeaderTextWrap"/> and
/// <see cref="KumikoStyle.HeaderTextWrap"/> ask, cut with an ellipsis, aligned by
/// <see cref="HeaderCellRenderContext.TextAlignment"/> and centered vertically. A custom renderer can derive from it
/// to draw something around the text.
/// </summary>
public class TextHeaderCellRenderer : IHeaderCellRenderer
{
    /// <inheritdoc />
    public virtual void Render(IDrawingContext ctx, in HeaderCellRenderContext context)
    {
        var wrap = context.Style.HeaderWrapOf(context.Column);
        if (wrap == KumikoTextWrap.None)
        {
            ctx.DrawTextInRect(context.Column.Header, context.Bounds, context.TextPaint,
                context.TextAlignment, KumikoVerticalAlignment.Center);
            return;
        }

        // The drawing context shows the lines that fit the rectangle, so the limit of lines is a limit of its height
        var bounds = context.Bounds;
        float height = KumikoLayoutEngine.LinesHeight(ctx.GetFontMetrics(context.TextPaint), Math.Max(1, context.Style.HeaderMaxLines));
        if (height < bounds.Height)
            bounds = new KumikoRect(bounds.X, bounds.Y + (bounds.Height - height) / 2, bounds.Width, height);
        ctx.DrawTextInRect(context.Column.Header, bounds, context.TextPaint,
            context.TextAlignment, KumikoVerticalAlignment.Center, clip: true, wrap);
    }
}
