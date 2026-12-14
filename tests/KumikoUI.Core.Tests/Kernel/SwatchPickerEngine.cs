using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// A control other than the grid that uses only public kernel types (#445): two focusable buttons managed by a
/// <see cref="DrawnFocusManager"/>; pressing or Enter on a button opens a swatch popup through a
/// <see cref="PopupManager"/>; hover and press feedback through <see cref="KumikoPointerFeedback{TTarget}"/>; and a
/// <see cref="KumikoTransition"/> that fades the picked color in.
/// </summary>
internal sealed class SwatchPickerEngine : IKumikoControlEngine
{
    public static readonly KumikoColor[] Swatches = { new(200, 40, 40), new(40, 160, 60), new(40, 80, 200) };

    private IKumikoEngineHost? _host;
    private readonly KumikoPaint _fill = new();

    public SwatchPickerEngine()
    {
        Popups.NeedsRedraw += () => _host?.InvalidateFrame();
        Popups.PopupClosed += _ => _host?.InvalidateFrame();
        Left = new SwatchButton(this) { Bounds = new KumikoRect(10, 10, 80, 30) };
        Right = new SwatchButton(this) { Bounds = new KumikoRect(110, 10, 80, 30) };
        Focus.Register(Left);
        Focus.Register(Right);
        Focus.FocusChanged += (_, _) => _host?.InvalidateFrame();
    }

    public PopupManager Popups { get; } = new();
    public DrawnFocusManager Focus { get; } = new();
    public KumikoPointerFeedback<int> Feedback { get; } = new(-1); // 0 left button, 1 right button
    public KumikoTransition Fade { get; } = new(TimeSpan.FromMilliseconds(100));
    public SwatchButton Left { get; }
    public SwatchButton Right { get; }
    public SwatchPopup? OpenPopup { get; private set; }
    public KumikoColor Picked { get; private set; } = KumikoColor.White;
    public int Redraws { get; private set; }

    public KumikoColor BackgroundColor => KumikoColor.White;
    public bool IsEnabled { get; set; } = true;
    public bool NeedsFrames => Fade.IsRunning;
    public ITextInputSession? ActiveTextInput => null;
    public KumikoCursor Cursor => KumikoCursor.Default;

    public void Attach(IKumikoEngineHost host) => _host = host;
    public void Detach() => _host = null;

    public void Render(IDrawingContext context, float width, float height)
    {
        Popups.Viewport = new KumikoRect(0, 0, width, height);
        var c = Picked;
        _fill.Color = new KumikoColor(c.R, c.G, c.B, (byte)(255 * Fade.Progress));
        context.FillRect(new KumikoRect(0, 50, width, height - 50), _fill);
        Left.OnDraw(context);
        Right.OnDraw(context);
        Popups.DrawPopups(context);
    }

    public void HandlePointer(KumikoPointerEventArgs e)
    {
        if (Popups.HandlePointer(e)) return;
        int under = Left.HitTest(e.X, e.Y) ? 0 : Right.HitTest(e.X, e.Y) ? 1 : -1;
        bool changed = e.Action switch
        {
            InputAction.Hover => Feedback.SetHover(under, e.X, e.Y),
            InputAction.Pressed => Feedback.BeginPress(under, e.X, e.Y),
            InputAction.Moved => Feedback.TrackPress(under, e.X, e.Y),
            InputAction.Released or InputAction.Cancelled => Feedback.EndPress(),
            InputAction.Exited => Feedback.ClearHover(),
            _ => false,
        };
        if (changed) _host?.InvalidateFrame();
        if (Focus.DispatchPointer(e)) e.Handled = true;
    }

    public void HandleKey(KumikoKeyEventArgs e)
    {
        if (Popups.HandleKey(e)) return;
        if (e.IsKeyDown && e.Key == KumikoKey.Tab)
        {
            if (e.HasShift) Focus.FocusPrevious(); else Focus.FocusNext();
            e.Handled = true;
            return;
        }
        if (Focus.DispatchKey(e)) e.Handled = true;
    }

    public bool Tick(float frameIntervalMs)
    {
        bool running = Fade.Update(frameIntervalMs);
        _host?.InvalidateFrame();
        return running;
    }

    internal void OpenSwatches(SwatchButton from)
    {
        OpenPopup = new SwatchPopup(this) { Bounds = new KumikoRect(0, 0, 90, 30f * Swatches.Length) };
        Popups.Show(OpenPopup, from.Bounds);
        _host?.InvalidateFrame();
    }

    internal void Pick(int swatch)
    {
        Picked = Swatches[swatch];
        if (OpenPopup != null) Popups.Close(OpenPopup);
        OpenPopup = null;
        Fade.Start();
        _host?.RequestFrames();
    }

    internal sealed class SwatchButton : DrawnComponent
    {
        private readonly SwatchPickerEngine _owner;
        public SwatchButton(SwatchPickerEngine owner) => _owner = owner;

        public override void OnDraw(IDrawingContext ctx) =>
            ctx.FillRect(Bounds, Paints.Get(IsFocused ? new KumikoColor(0, 0, 0) : new KumikoColor(220, 220, 220)));

        public override bool OnPointerDown(KumikoPointerEventArgs e)
        {
            _owner.OpenSwatches(this);
            return true;
        }

        public override bool OnKeyDown(KumikoKeyEventArgs e)
        {
            if (e.Key != KumikoKey.Enter) return false;
            _owner.OpenSwatches(this);
            return true;
        }
    }

    internal sealed class SwatchPopup : DrawnComponent
    {
        private readonly SwatchPickerEngine _owner;
        public SwatchPopup(SwatchPickerEngine owner) => _owner = owner;
        public int Highlighted { get; private set; }

        public override void OnDraw(IDrawingContext ctx)
        {
            for (int i = 0; i < Swatches.Length; i++)
                ctx.FillRect(new KumikoRect(Bounds.X, Bounds.Y + 30f * i, Bounds.Width, 30), Paints.Get(Swatches[i]));
        }

        public override bool OnPointerDown(KumikoPointerEventArgs e)
        {
            _owner.Pick((int)((e.Y - Bounds.Y) / 30));
            return true;
        }

        public override bool OnKeyDown(KumikoKeyEventArgs e)
        {
            switch (e.Key)
            {
                case KumikoKey.Down: Highlighted = Math.Min(Highlighted + 1, Swatches.Length - 1); return true;
                case KumikoKey.Enter: _owner.Pick(Highlighted); return true;
                default: return false;
            }
        }
    }
}
