namespace KumikoUI.Core.Models;

/// <summary>How a <see cref="KumikoColumnType.Sparkline"/> column draws its series (#401).</summary>
public enum KumikoSparklineKind
{
    /// <summary>A line through the values, left to right (the default).</summary>
    Line,

    /// <summary>One bar per value, up or down from the zero baseline.</summary>
    Column,

    /// <summary>One bar of equal height per value: up for a positive value, down for a negative one, none for zero.</summary>
    WinLoss,
}
