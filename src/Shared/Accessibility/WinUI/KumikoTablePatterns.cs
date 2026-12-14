#if WINDOWS || HAS_UNO
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Provider;

namespace KumikoUI.Hosting.Accessibility;

/// <summary>
/// The UI Automation patterns of a table in a <see cref="KumikoSemanticTree"/>: size, cells by position, headers, selection and
/// scrolling. Rows are counted without the header row, as UI Automation does.
/// </summary>
internal sealed partial class KumikoTablePatterns(KumikoSemanticPeers peers, KumikoSemanticId table)
    : IGridProvider, ITableProvider, ISelectionProvider, IScrollProvider
{
    // A step of the scroll bar's arrow, as a share of the viewport
    private const float SmallStep = 0.1f;
    private const float LargeStep = 0.9f;

    private KumikoCollectionInfo Info => peers.Tree.TryGetCollection(table, out var info) ? info : default;

    // ── Grid, Table ──────────────────────────────────────────────

    public int RowCount => Info is var info ? info.RowCount - info.HeaderRowCount : 0;

    public int ColumnCount => Info.ColumnCount;

    public IRawElementProviderSimple? GetItem(int row, int column)
    {
        var info = Info;
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, info.RowCount - info.HeaderRowCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, info.ColumnCount);
        return peers.GetPeer(peers.Tree.GetItem(table, row + info.HeaderRowCount, column)) is { } peer ? peers.Host.ToProvider(peer) : null;
    }

    public RowOrColumnMajor RowOrColumnMajor => Info.Order switch
    {
        KumikoTableOrder.ColumnMajor => RowOrColumnMajor.ColumnMajor,
        KumikoTableOrder.Indeterminate => RowOrColumnMajor.Indeterminate,
        _ => RowOrColumnMajor.RowMajor,
    };

    public IRawElementProviderSimple[] GetColumnHeaders() => Headers(KumikoHeaderAxis.Column);

    public IRawElementProviderSimple[] GetRowHeaders() => Headers(KumikoHeaderAxis.Row);

    private IRawElementProviderSimple[] Headers(KumikoHeaderAxis axis)
    {
        var ids = new List<KumikoSemanticId>();
        peers.Tree.GetHeaders(table, axis, ids);
        return peers.GetProviders(ids);
    }

    // ── Selection ────────────────────────────────────────────────

    public bool CanSelectMultiple => Info.Selection == KumikoSelectionKind.Multiple;

    public bool IsSelectionRequired => false;

    public IRawElementProviderSimple[] GetSelection()
    {
        var ids = new List<KumikoSemanticId>();
        peers.Tree.GetSelection(table, KumikoSemanticPeers.MaxSelection, ids);
        return peers.GetProviders(ids);
    }

    // ── Scroll ───────────────────────────────────────────────────

    private ScrollState Scroll => peers.Host.Scroll!;

    public bool HorizontallyScrollable => Scroll.MaxOffsetX > 0;

    public bool VerticallyScrollable => Scroll.MaxOffsetY > 0;

    public double HorizontalScrollPercent => Percent(Scroll.OffsetX, Scroll.MaxOffsetX);

    public double VerticalScrollPercent => Percent(Scroll.OffsetY, Scroll.MaxOffsetY);

    public double HorizontalViewSize => ViewSize(Scroll.ViewportWidth, Scroll.MaxOffsetX);

    public double VerticalViewSize => ViewSize(Scroll.ViewportHeight, Scroll.MaxOffsetY);

    void IScrollProvider.Scroll(ScrollAmount horizontalAmount, ScrollAmount verticalAmount)
    {
        var scroll = Scroll;
        scroll.ScrollBy(Step(horizontalAmount) * scroll.ViewportWidth, Step(verticalAmount) * scroll.ViewportHeight);
        peers.Host.RequestRedraw();
    }

    public void SetScrollPercent(double horizontalPercent, double verticalPercent)
    {
        var scroll = Scroll;
        scroll.ScrollTo(Offset(horizontalPercent, scroll.OffsetX, scroll.MaxOffsetX), Offset(verticalPercent, scroll.OffsetY, scroll.MaxOffsetY));
        peers.Host.RequestRedraw();
    }

    private static double Percent(float offset, float max) =>
        max > 0 ? Math.Clamp(offset / max * 100d, 0, 100) : ScrollPatternIdentifiers.NoScroll;

    private static double ViewSize(float viewport, float max) =>
        max > 0 ? Math.Clamp(viewport / (viewport + max) * 100d, 0, 100) : 100;

    private static float Offset(double percent, float current, float max)
    {
        if (percent == ScrollPatternIdentifiers.NoScroll) return current;
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        return (float)(percent / 100 * max);
    }

    private static float Step(ScrollAmount amount) => amount switch
    {
        ScrollAmount.LargeDecrement => -LargeStep,
        ScrollAmount.SmallDecrement => -SmallStep,
        ScrollAmount.SmallIncrement => SmallStep,
        ScrollAmount.LargeIncrement => LargeStep,
        _ => 0,
    };
}
#endif
