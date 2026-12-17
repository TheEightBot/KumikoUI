using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The look of <see cref="KumikoColumnType.Sparkline"/> cells (#401).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// The color of a sparkline's line, and of its columns and win bars at or above zero, unless the column sets
    /// <see cref="KumikoColumn.SparklineColor"/>. Default: a blue (0, 102, 204); the Dark and High Contrast themes set their own.
    /// </summary>
    public KumikoColor SparklineColor { get; set => Set(ref field, value); } = new KumikoColor(0, 102, 204);

    /// <summary>
    /// The color of a sparkline's columns and loss bars below zero, unless the column sets
    /// <see cref="KumikoColumn.SparklineNegativeColor"/>. Default: a red (200, 50, 50); the Dark and High Contrast themes set their own.
    /// </summary>
    public KumikoColor SparklineNegativeColor { get; set => Set(ref field, value); } = new KumikoColor(200, 50, 50);
}
