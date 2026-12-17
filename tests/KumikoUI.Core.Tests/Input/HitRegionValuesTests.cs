using KumikoUI.Core.Input;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The numbers of <see cref="HitRegion"/>: features add regions independently, and apps may have stored 1.0.0's.</summary>
public class HitRegionValuesTests
{
    [Fact]
    public void Values_AreDistinctAndWithoutGaps()
    {
        var names = Enum.GetNames<HitRegion>();
        var numbers = names.Select(name => (int)Enum.Parse<HitRegion>(name)).Order();

        Assert.Equal(Enumerable.Range(0, names.Length), numbers);
    }

    [Theory]
    [InlineData(HitRegion.None, 0)]
    [InlineData(HitRegion.Cell, 1)]
    [InlineData(HitRegion.HeaderCell, 2)]
    [InlineData(HitRegion.HeaderResizeGrip, 3)]
    [InlineData(HitRegion.HeaderFilterIcon, 4)]
    [InlineData(HitRegion.RowDragHandle, 5)]
    [InlineData(HitRegion.EmptyArea, 6)]
    [InlineData(HitRegion.GroupHeaderRow, 7)]
    [InlineData(HitRegion.GroupChevron, 8)]
    [InlineData(HitRegion.GroupPanelChip, 9)]
    [InlineData(HitRegion.GroupPanelChipRemove, 10)]
    [InlineData(HitRegion.GroupSummaryRow, 11)]
    [InlineData(HitRegion.TableSummaryRow, 12)]
    public void Values_Of1_0_0_AreUnchanged(HitRegion region, int number) => Assert.Equal(number, (int)region);
}
