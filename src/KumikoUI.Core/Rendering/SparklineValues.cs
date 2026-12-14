using System.Collections;
using System.Globalization;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Reads the series of a <see cref="KumikoColumnType.Sparkline"/> cell and describes it as text (#401). A series is a
/// <c>double[]</c>, <c>float[]</c>, <c>int[]</c>, <c>long[]</c>, <c>decimal[]</c>, a list of those (<see cref="IReadOnlyList{T}"/>
/// or <see cref="IList"/>) or any other <see cref="IEnumerable"/> of numbers. A value that is not a number, and
/// <see cref="double.NaN"/>, is a gap. Arrays and lists are read by index without allocating; any other enumerable
/// allocates its enumerator each time it is read.
/// </summary>
internal static class SparklineValues
{
    /// <summary>
    /// Copies the series of <paramref name="value"/> into <paramref name="buffer"/> (grown when it is too short) and
    /// returns how many values it has: 0 for null, a string or anything that is not a series.
    /// </summary>
    internal static int Read(object? value, ref double[] buffer)
    {
        switch (value)
        {
            case null or string:
                return 0;
            case double[] doubles:
                Ensure(ref buffer, doubles.Length);
                doubles.CopyTo(buffer, 0);
                return doubles.Length;
            case float[] floats:
                Ensure(ref buffer, floats.Length);
                for (int i = 0; i < floats.Length; i++) buffer[i] = floats[i];
                return floats.Length;
            case int[] ints:
                Ensure(ref buffer, ints.Length);
                for (int i = 0; i < ints.Length; i++) buffer[i] = ints[i];
                return ints.Length;
            case long[] longs:
                Ensure(ref buffer, longs.Length);
                for (int i = 0; i < longs.Length; i++) buffer[i] = longs[i];
                return longs.Length;
            case decimal[] decimals:
                Ensure(ref buffer, decimals.Length);
                for (int i = 0; i < decimals.Length; i++) buffer[i] = (double)decimals[i];
                return decimals.Length;
            case IReadOnlyList<double> doubleList:
            {
                int count = doubleList.Count;
                Ensure(ref buffer, count);
                for (int i = 0; i < count; i++) buffer[i] = doubleList[i];
                return count;
            }
            case IReadOnlyList<float> floatList:
            {
                int count = floatList.Count;
                Ensure(ref buffer, count);
                for (int i = 0; i < count; i++) buffer[i] = floatList[i];
                return count;
            }
            case IReadOnlyList<int> intList:
            {
                int count = intList.Count;
                Ensure(ref buffer, count);
                for (int i = 0; i < count; i++) buffer[i] = intList[i];
                return count;
            }
            case IReadOnlyList<decimal> decimalList:
            {
                int count = decimalList.Count;
                Ensure(ref buffer, count);
                for (int i = 0; i < count; i++) buffer[i] = (double)decimalList[i];
                return count;
            }
            case IList list:
            {
                int count = list.Count;
                Ensure(ref buffer, count);
                for (int i = 0; i < count; i++) buffer[i] = ToDouble(list[i]);
                return count;
            }
            case IEnumerable sequence:
            {
                int count = 0;
                foreach (var item in sequence)
                {
                    Ensure(ref buffer, count + 1);
                    buffer[count++] = ToDouble(item);
                }
                return count;
            }
            default:
                return 0;
        }
    }

    private static void Ensure(ref double[] buffer, int length)
    {
        if (buffer.Length >= length) return;
        Array.Resize(ref buffer, Math.Max(length, Math.Max(16, buffer.Length * 2)));
    }

    private static double ToDouble(object? item) => item switch
    {
        double d => d,
        float f => f,
        int i => i,
        long l => l,
        decimal m => (double)m,
        short s => s,
        byte b => b,
        _ => double.NaN,
    };

    /// <summary>
    /// The text form of a series: <see cref="KumikoStrings.SparklineDescription"/> with the number of values, the first,
    /// the last, the lowest and the highest, formatted in <paramref name="culture"/> with the column's format
    /// ("G5" when it has none). Empty when the cell has no values.
    /// </summary>
    internal static string Describe(object? value, KumikoColumn column, KumikoStrings strings, CultureInfo culture)
    {
        double[] buffer = Array.Empty<double>();
        int count = Read(value, ref buffer);

        int numbers = 0;
        double first = 0, last = 0, low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            double v = buffer[i];
            if (double.IsNaN(v) || double.IsInfinity(v)) continue;
            if (numbers++ == 0) first = v;
            last = v;
            if (v < low) low = v;
            if (v > high) high = v;
        }
        if (numbers == 0) return string.Empty;

        string format = column.DisplayFormat ?? "G5";
        return string.Format(culture, strings.SparklineDescription, numbers.ToString(culture),
            first.ToString(format, culture), last.ToString(format, culture),
            low.ToString(format, culture), high.ToString(format, culture));
    }
}
