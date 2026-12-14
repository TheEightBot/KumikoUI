using System.Numerics;

namespace KumikoUI.Core.Models;

/// <summary>An immutable set of display columns, as bits. Rows that are selected alike share one instance.</summary>
internal sealed class CellColumnSet
{
    private readonly ulong[] _bits;

    public CellColumnSet(ulong[] bits)
    {
        _bits = bits;
        foreach (ulong word in bits) Count += BitOperations.PopCount(word);
    }

    /// <summary>The number of columns in the set.</summary>
    public int Count { get; }

    public bool Contains(int displayColumn)
    {
        int word = displayColumn >> 6;
        return displayColumn >= 0 && word < _bits.Length && (_bits[word] & (1UL << (displayColumn & 63))) != 0;
    }

    public bool SameAs(ReadOnlySpan<ulong> bits) => bits.SequenceEqual(_bits);

    public bool SameAs(CellColumnSet other) => ReferenceEquals(this, other) || SameAs(other._bits);

    /// <summary>The columns of the set, ascending.</summary>
    public int[] ToArray()
    {
        var columns = new int[Count];
        int n = 0;
        for (int i = 0; i < _bits.Length; i++)
        {
            for (ulong word = _bits[i]; word != 0; word &= word - 1)
                columns[n++] = (i << 6) + BitOperations.TrailingZeroCount(word);
        }
        return columns;
    }

    public static int WordsFor(int columnCount) => (columnCount + 63) >> 6;

    public static void SetRange(Span<ulong> bits, int first, int last)
    {
        for (int i = first; i <= last; i++) bits[i >> 6] |= 1UL << (i & 63);
    }
}
