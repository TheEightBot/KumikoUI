using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Value flash (#399): a cell whose value just changed is filled with a translucent color that fades out. The source queues
// the change, the first frame after it starts the flash on the input controller's animation clock (which keeps the host's
// frame loop running), and each drawn cell looks itself up while a flash is running. With none running a frame pays one
// integer check per cell.
public sealed partial class KumikoRenderer
{
    private readonly KumikoPaint _flashPaint = new();
    private InteractionAnimations? _flashes;   // the clock, while flashes are showing this frame
    private float _flashStrength;
    private KumikoColor _flashColor, _flashUp, _flashDown;

    /// <summary>
    /// Start the flashes the source queued since the last frame, and decide whether this frame draws any. Called once per
    /// frame before the rows. Flashes are dropped (and none show) when animations are off or the duration is zero.
    /// </summary>
    private void PrepareValueFlashes(KumikoSource dataSource, KumikoStyle style)
    {
        _flashes = null;
        var controller = _inputController;
        bool on = controller != null && controller.CanAnimate(style) && style.ValueFlashDurationMs > 0f;
        if (dataSource.HasPendingFlashes)
        {
            if (!on) dataSource.ClearPendingFlashes();
            else
            {
                var clock = controller!.Animations;
                while (dataSource.TryDequeueFlash(out var flash))
                    clock.StartFlash(flash.Item, flash.Column, flash.Direction, style.ValueFlashDurationMs);
            }
        }

        if (!on || controller!.Animations.FlashCount == 0) return;
        _flashes = controller.Animations;
        _flashColor = style.ValueFlashColor;
        _flashUp = style.ValueFlashUpColor;
        _flashDown = style.ValueFlashDownColor;
    }

    /// <summary>Fill the cell with its flash color, faded by what is left of the flash, when the cell is flashing.</summary>
    private void DrawValueFlash(IDrawingContext ctx, object item, KumikoColumn column, float x, float y, float width, float height)
    {
        if (_flashes is not { } clock || column.ValueFlash == KumikoValueFlashMode.None) return;
        if (!clock.TryGetFlash(item, column, out float remaining, out int direction)) return;

        var color = direction > 0 ? _flashUp : direction < 0 ? _flashDown : _flashColor;
        byte alpha = (byte)Math.Clamp((int)MathF.Round(color.A * remaining * remaining), 0, 255); // eases out
        if (alpha == 0) return;
        _flashPaint.Color = new KumikoColor(color.R, color.G, color.B, alpha);
        ctx.FillRect(new KumikoRect(x, y, width, height), _flashPaint);
    }
}
