namespace KumikoUI.Core.Data;

/// <summary>
/// A table that is too large to load (#360): the grid asks it for the number of rows and then, as the user scrolls, only
/// for the ranges of rows on and near the screen. Set it as <see cref="Models.KumikoSource.VirtualSource"/> or the grid's
/// <c>VirtualSource</c>. Rows that are not loaded yet show a placeholder, the scroll extent is right at once, and the memory
/// used is bounded by <see cref="KumikoVirtualizationOptions.MaxCachedPages"/>.
/// </summary>
/// <remarks>
/// <para>
/// Both methods are called on the grid's UI thread and should return quickly; their results may complete on any thread.
/// The query holds the sort and the column filters to apply; its <see cref="KumikoQuery.Groups"/> are always empty, and
/// a filter expression or a search is sent only through a <see cref="KumikoRemoteVirtualSource"/> whose server takes it.
/// </para>
/// <para>
/// A server that implements <see cref="IKumikoRemoteSource"/> is used through <see cref="KumikoRemoteVirtualSource"/>.
/// </para>
/// </remarks>
public interface IKumikoVirtualSource
{
    /// <summary>The number of rows <paramref name="query"/> has. Asked when the source is set and after every query change.</summary>
    /// <param name="query">The sort and the filters.</param>
    /// <param name="cancellationToken">Canceled when the count is no longer needed (a newer query, another source).</param>
    /// <returns>The total number of rows.</returns>
    Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// The rows from <paramref name="start"/> on, in the order of <paramref name="query"/>. Ranges start at a multiple of
    /// <see cref="KumikoVirtualizationOptions.PageSize"/> and several may be asked for at the same time. Fewer rows than
    /// asked for mean that rows have gone: the grid reads the count again.
    /// </summary>
    /// <param name="start">The index of the first row.</param>
    /// <param name="count">How many rows to return, at least 1.</param>
    /// <param name="query">The sort and the filters.</param>
    /// <param name="cancellationToken">Canceled when the user scrolled away from the range or the query changed.</param>
    /// <returns>The items of the rows.</returns>
    Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken);
}
