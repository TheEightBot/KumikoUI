namespace KumikoUI.Core.Models;

/// <summary>Skeleton rows (#390): whether the rows are still to come, and whether the grid draws their shape meanwhile.</summary>
public partial class KumikoSource
{
    /// <summary>
    /// Whether rows that are still to come are drawn as skeletons: one pulsing rounded bar per cell
    /// (<see cref="KumikoStyle.SkeletonColor"/>). They fill the data area during the first load (<see cref="IsLoading"/>, or a
    /// <see cref="VirtualSource"/> or <see cref="RemoteSource"/> that has not answered yet) while there are no rows, and take
    /// the place of the plain bars of the rows a <see cref="VirtualSource"/> has not loaded. Default false.
    /// </summary>
    public bool ShowSkeletonRows
    {
        get;
        set
        {
            VerifyAccess();
            if (field == value) return;
            field = value;
            NotifyRedraw();
        }
    }

    /// <summary>
    /// Whether the first rows are being loaded. Set it while the app fetches its data and clear it when the rows are there:
    /// while it is true and there are no rows, the empty view does not show, and with <see cref="ShowSkeletonRows"/> the data
    /// area is filled with skeleton rows. It has no effect once there are rows. Default false.
    /// </summary>
    public bool IsLoading
    {
        get;
        set
        {
            VerifyAccess();
            if (field == value) return;
            field = value;
            NotifyRedraw();
        }
    }

    /// <summary>
    /// Whether there are no rows because they are still to come: the app says so (<see cref="IsLoading"/>), or a virtual
    /// source's row count (#360) or a remote source's first answer (#359) is on its way.
    /// </summary>
    internal bool IsFirstLoad => RowCount == 0 &&
        (IsLoading || IsVirtualActive && _virtual!.IsCountPending || IsRemoteActive && _remote!.IsLoading);

    /// <summary>Whether the data area is filled with skeleton rows now.</summary>
    internal bool ShowsFirstLoadSkeleton => ShowSkeletonRows && IsFirstLoad;
}

/// <summary>Decides when a screen reader hears that skeleton rows took the place of the data: once each time they appear.</summary>
internal sealed class SkeletonAnnouncer
{
    private bool _shown;

    /// <summary>
    /// The text to announce now, or null. The hosts call it after every frame. A busy grid and a remote source announce the
    /// load themselves.
    /// </summary>
    public string? Observe(KumikoSource source, bool isBusy)
    {
        bool appeared = source.ShowsFirstLoadSkeleton && !_shown;
        _shown = source.ShowsFirstLoadSkeleton;
        return appeared && !isBusy && !source.IsRemoteActive ? source.Strings.AnnounceLoading : null;
    }
}
