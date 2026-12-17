using System.ComponentModel;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

// Sparkline columns (#401): how a series of numbers is drawn in the cell.
public partial class KumikoColumn
{
    private KumikoSparklineKind _sparklineKind;
    private KumikoColor? _sparklineColor;
    private KumikoColor? _sparklineNegativeColor;
    private double? _sparklineMinimum;
    private double? _sparklineMaximum;
    private bool _sparklineShowMarkers;

    /// <summary>
    /// How a <see cref="KumikoColumnType.Sparkline"/> column draws its series: a line, columns or win/loss bars.
    /// Default: <see cref="KumikoSparklineKind.Line"/>.
    /// </summary>
    public KumikoSparklineKind SparklineKind
    {
        get => _sparklineKind;
        set => SetField(ref _sparklineKind, value);
    }

    /// <summary>
    /// The color of a sparkline's line, and of its columns and win bars at or above zero. Null (the default) uses
    /// <see cref="KumikoStyle.SparklineColor"/>.
    /// </summary>
    [TypeConverter(typeof(KumikoColorTypeConverter))]
    public KumikoColor? SparklineColor
    {
        get => _sparklineColor;
        set => SetField(ref _sparklineColor, value);
    }

    /// <summary>
    /// The color of a sparkline's columns and loss bars below zero, and of the lowest point's marker. Null (the
    /// default) uses <see cref="KumikoStyle.SparklineNegativeColor"/>.
    /// </summary>
    [TypeConverter(typeof(KumikoColorTypeConverter))]
    public KumikoColor? SparklineNegativeColor
    {
        get => _sparklineNegativeColor;
        set => SetField(ref _sparklineNegativeColor, value);
    }

    /// <summary>
    /// The value at the bottom of a sparkline. Null (the default) takes each cell's own lowest value (a
    /// <see cref="KumikoSparklineKind.Column"/> series also includes zero). Set it, with
    /// <see cref="SparklineMaximum"/>, to draw every row on one scale so the rows can be compared.
    /// </summary>
    public double? SparklineMinimum
    {
        get => _sparklineMinimum;
        set => SetField(ref _sparklineMinimum, value);
    }

    /// <summary>
    /// The value at the top of a sparkline. Null (the default) takes each cell's own highest value (a
    /// <see cref="KumikoSparklineKind.Column"/> series also includes zero).
    /// </summary>
    public double? SparklineMaximum
    {
        get => _sparklineMaximum;
        set => SetField(ref _sparklineMaximum, value);
    }

    /// <summary>
    /// Whether a <see cref="KumikoSparklineKind.Line"/> sparkline marks its first, last, highest and lowest points
    /// with small squares (the lowest in <see cref="SparklineNegativeColor"/>). Default: false.
    /// </summary>
    public bool SparklineShowMarkers
    {
        get => _sparklineShowMarkers;
        set => SetField(ref _sparklineShowMarkers, value);
    }
}
