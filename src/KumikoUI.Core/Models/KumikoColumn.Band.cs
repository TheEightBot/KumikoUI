namespace KumikoUI.Core.Models;

// The header band the column belongs to (#346).
public partial class KumikoColumn
{
    private string? _bandKey;

    /// <summary>
    /// The <see cref="KumikoColumnBand.Key"/> of the innermost header band this column belongs to, or null (the
    /// default) for none. A key that names no band of the source leaves the column without a band. Columns of one band
    /// share a band cell only while they are next to each other on screen and in the same pane.
    /// </summary>
    public string? BandKey
    {
        get => _bandKey;
        set
        {
            BandOwner = null; // looked up again (KumikoSource.ColumnBands.cs)
            SetField(ref _bandKey, value);
        }
    }

    /// <summary>The band map <see cref="BandNode"/> was looked up in; null when it has to be looked up again.</summary>
    internal object? BandOwner { get; set; }

    /// <summary>The node of the column's innermost band in <see cref="BandOwner"/>, or null.</summary>
    internal KumikoBandNode? BandNode { get; set; }
}
