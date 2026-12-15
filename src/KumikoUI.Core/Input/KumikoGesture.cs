using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Input;

/// <summary>What a <see cref="KumikoGestureRecognizer"/> recognized.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoGestureKind
{
    /// <summary>One pointer moved past the slop: a pan begins (no movement yet). A <see cref="Pan"/> by the distance
    /// moved past the slop follows at once when there is one.</summary>
    PanStarted,

    /// <summary>A pan moved by <see cref="KumikoGesture.DeltaX"/> and <see cref="KumikoGesture.DeltaY"/>: one pointer
    /// dragging, two pointers moving together, a mouse wheel or trackpad scroll, or a fling coasting.</summary>
    Pan,

    /// <summary>A second pointer went down: a pinch begins about <see cref="KumikoGesture.FocalX"/>,
    /// <see cref="KumikoGesture.FocalY"/>.</summary>
    PinchStarted,

    /// <summary>Two pointers moved: the distance between them changed by <see cref="KumikoGesture.Scale"/> and their
    /// midpoint moved by <see cref="KumikoGesture.DeltaX"/>, <see cref="KumikoGesture.DeltaY"/> (a two-finger pan).</summary>
    Pinch,

    /// <summary>Ctrl or Command with the wheel (or a trackpad pinch the platform reports so) zoomed by
    /// <see cref="KumikoGesture.Scale"/> about the pointer.</summary>
    Zoom,

    /// <summary>The last pointer lifted while moving: a fling coasts from <see cref="KumikoGesture.VelocityX"/>,
    /// <see cref="KumikoGesture.VelocityY"/>, and <see cref="KumikoGestureRecognizer.Tick"/> raises
    /// <see cref="Pan"/> steps until it stops.</summary>
    Fling,

    /// <summary>The gesture finished: every pointer lifted (after any fling stopped).</summary>
    Ended,

    /// <summary>The gesture was canceled (the platform took the pointers, or the control reset the recognizer).</summary>
    Cancelled,
}

/// <summary>
/// One recognized gesture step, passed by reference to <see cref="IKumikoGestureHandler.OnGesture"/>. Positions are in
/// control coordinates; deltas are how far the pointers (or the content following them) moved since the previous step.
/// </summary>
/// <remarks>
/// To follow the fingers, a control maps the content point that was under the previous focal point
/// (<see cref="FocalX"/> - <see cref="DeltaX"/>, <see cref="FocalY"/> - <see cref="DeltaY"/>) to the new focal point,
/// scaled by <see cref="Scale"/>: <c>offset = focal - (focal - delta - offset) * scale</c>, and <c>zoom *= scale</c>.
/// A pan step has a scale of 1, a zoom step a delta of 0.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoGesture
{
    /// <summary>Creates a gesture step.</summary>
    /// <param name="kind">What was recognized.</param>
    /// <param name="focalX">The focal point's x: the pointer, or the midpoint of two.</param>
    /// <param name="focalY">The focal point's y.</param>
    /// <param name="deltaX">The horizontal movement since the previous step.</param>
    /// <param name="deltaY">The vertical movement since the previous step.</param>
    /// <param name="scale">The zoom factor since the previous step; 1 for none.</param>
    /// <param name="velocityX">The horizontal velocity, in pixels per second (fling only).</param>
    /// <param name="velocityY">The vertical velocity, in pixels per second (fling only).</param>
    /// <param name="pointerCount">The pointers down.</param>
    /// <param name="timestampMs">The time of the event that produced it, in milliseconds.</param>
    public KumikoGesture(KumikoGestureKind kind, float focalX, float focalY, float deltaX, float deltaY, float scale,
        float velocityX, float velocityY, int pointerCount, long timestampMs)
    {
        Kind = kind;
        FocalX = focalX;
        FocalY = focalY;
        DeltaX = deltaX;
        DeltaY = deltaY;
        Scale = scale;
        VelocityX = velocityX;
        VelocityY = velocityY;
        PointerCount = pointerCount;
        TimestampMs = timestampMs;
    }

    /// <summary>What was recognized.</summary>
    public KumikoGestureKind Kind { get; }

    /// <summary>The focal point's x: the pointer, the midpoint of two pointers, or the wheel's position.</summary>
    public float FocalX { get; }

    /// <summary>The focal point's y.</summary>
    public float FocalY { get; }

    /// <summary>The horizontal movement since the previous step (positive: right).</summary>
    public float DeltaX { get; }

    /// <summary>The vertical movement since the previous step (positive: down).</summary>
    public float DeltaY { get; }

    /// <summary>The zoom factor since the previous step (greater than 1 zooms in); 1 when the step does not zoom.</summary>
    public float Scale { get; }

    /// <summary>The horizontal velocity of a <see cref="KumikoGestureKind.Fling"/>, in pixels per second.</summary>
    public float VelocityX { get; }

    /// <summary>The vertical velocity of a <see cref="KumikoGestureKind.Fling"/>, in pixels per second.</summary>
    public float VelocityY { get; }

    /// <summary>The number of pointers down.</summary>
    public int PointerCount { get; }

    /// <summary>The time of the event that produced the step, in milliseconds (the frame's for fling steps: 0).</summary>
    public long TimestampMs { get; }
}

/// <summary>Receives the gestures a <see cref="KumikoGestureRecognizer"/> recognizes.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IKumikoGestureHandler
{
    /// <summary>Called for each recognized gesture step, synchronously, from the call that fed the event.</summary>
    /// <param name="gesture">The step. Passed by reference; copy it to keep it.</param>
    void OnGesture(in KumikoGesture gesture);
}
