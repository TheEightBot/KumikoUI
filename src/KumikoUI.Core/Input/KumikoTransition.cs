using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Input;

/// <summary>
/// A short eased transition for a drawn control (a highlight fading in, a panel sliding open), advanced by the host's
/// frame loop through the control's <see cref="Kernel.IKumikoControlEngine.Tick"/>. It eases out (fast, then
/// settling), the curve the grid's own transitions use, and allocates nothing.
/// </summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoTransition
{
    private readonly float _durationMs;
    private float _elapsed = float.NaN;

    /// <summary>Creates a transition that lasts <paramref name="duration"/>.</summary>
    /// <param name="duration">The duration; greater than zero.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not greater than zero.</exception>
    public KumikoTransition(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration), "The duration must be greater than zero.");
        Duration = duration;
        _durationMs = (float)duration.TotalMilliseconds;
    }

    /// <summary>The duration.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Whether the transition is running (started and not yet at its end).</summary>
    public bool IsRunning => !float.IsNaN(_elapsed);

    /// <summary>The eased progress: 0 just started, 1 done; 1 when not running.</summary>
    public float Progress => IsRunning ? EaseOut(_elapsed / _durationMs) : 1f;

    /// <summary>Starts (or restarts) the transition from 0.</summary>
    public void Start() => _elapsed = 0f;

    /// <summary>Stops the transition where it is; <see cref="Progress"/> becomes 1.</summary>
    public void Stop() => _elapsed = float.NaN;

    /// <summary>Advances the transition by <paramref name="frameIntervalMs"/>.</summary>
    /// <param name="frameIntervalMs">The time since the previous frame, in milliseconds.</param>
    /// <returns>Whether it is still running; false once it reaches its end, which stops it.</returns>
    public bool Update(float frameIntervalMs)
    {
        if (!IsRunning) return false;
        _elapsed += Math.Max(0f, frameIntervalMs);
        if (_elapsed < _durationMs) return true;
        Stop();
        return false;
    }

    /// <summary>The ease-out curve: <c>1 - (1 - t)^3</c> of <paramref name="t"/> clamped to 0..1.</summary>
    /// <param name="t">The linear progress.</param>
    /// <returns>The eased progress, 0..1.</returns>
    public static float EaseOut(float t)
    {
        float inverse = 1f - Math.Clamp(t, 0f, 1f);
        return 1f - inverse * inverse * inverse;
    }
}
