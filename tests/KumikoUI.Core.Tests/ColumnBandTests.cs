using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>The column band model (#346): validation, depth, the cells over the columns, and moving a block of columns.</summary>
public class ColumnBandTests
{
    private static KumikoColumnBand Band(string key, string? parent = null) => new() { Key = key, Header = key, ParentKey = parent };

    private static KumikoColumn Column(string name, string? band = null, ColumnFreezeMode freeze = ColumnFreezeMode.None) =>
        new() { Header = name, PropertyName = name, BandKey = band, FreezeMode = freeze };

    private static KumikoSource Source(params KumikoColumn[] columns)
    {
        var source = new KumikoSource();
        source.SetColumns(columns);
        return source;
    }

    private static string Order(KumikoSource source) => string.Join(",", source.Columns.Select(c => c.Header));

    [Fact]
    public void WithoutBands_TheHeaderIsAsBefore()
    {
        var source = Source(Column("A", "nothing"), Column("B"));
        var style = new KumikoStyle();

        Assert.Empty(source.ColumnBands);
        Assert.Equal(0, source.BandDepth);
        Assert.Equal(style.HeaderHeight, KumikoGridGeometry.Compute(style, source).HeaderBottom);
    }

    [Fact]
    public void InvalidBands_AreRefused_AndThePreviousOnesStay()
    {
        var source = Source(Column("A", "a"));
        source.SetColumnBands([Band("a")]);

        void Refused(params KumikoColumnBand[] bands) => Assert.Throws<ArgumentException>(() => source.SetColumnBands(bands));
        Refused(Band(""));
        Refused([null!]);
        Refused(Band("x"), Band("x"));
        Refused(Band("x", "missing"));
        Refused(Band("x", "x"));
        Refused(Band("x", "y"), Band("y", "z"), Band("z", "x"));
        Refused(Enumerable.Range(0, 9).Select(i => Band($"b{i}", i == 0 ? null : $"b{i - 1}")).ToArray());

        Assert.Equal("a", Assert.Single(source.ColumnBands).Key);
        Assert.Equal(1, source.BandDepth);
    }

    [Fact]
    public void EightLevels_InAnyOrder_AreAccepted()
    {
        var source = Source(Column("A", "b7"));
        source.SetColumnBands(Enumerable.Range(0, 8).Select(i => Band($"b{i}", i == 0 ? null : $"b{i - 1}")).Reverse());

        Assert.Equal(8, source.BandDepth);
        Assert.Equal("b0", source.BandAt(source.Columns[0], 0)!.Key);
        Assert.Equal("b7", source.BandAt(source.Columns[0], 7)!.Key);
        Assert.Null(source.BandAt(source.Columns[0], 8));
    }

    [Fact]
    public void BandDepth_CountsTheBandsOfTheColumns_HiddenOnesIncluded()
    {
        var deep = Column("B", "inner");
        var source = Source(Column("A", "outer"), deep, Column("C", "unknown"));
        Assert.Equal(0, source.BandDepth);

        source.SetColumnBands([Band("inner", "outer"), Band("outer"), Band("unused", "inner")]);
        Assert.Equal(2, source.BandDepth);

        deep.IsVisible = false;
        Assert.Equal(2, source.BandDepth);

        deep.BandKey = null;
        Assert.Equal(1, source.BandDepth);
        Assert.Equal(0, source.BandLevelOf(source.Columns[2]));

        source.SetColumnBands(null);
        Assert.Equal(0, source.BandDepth);
        Assert.Empty(source.ColumnBands);
    }

    [Fact]
    public void BandChanges_AskForARepaint()
    {
        var column = Column("A");
        var source = Source(column);
        int redraws = 0;
        source.ViewChanged += (_, e) => redraws += e.Kind == KumikoViewChangeKind.Redraw ? 1 : 0;

        source.SetColumnBands([Band("a")]);
        Assert.Equal(1, redraws);
        column.BandKey = "a";
        Assert.Equal(2, redraws);
        source.SetColumnBands([]);
        source.SetColumnBands(null); // nothing to change
        Assert.Equal(3, redraws);
    }

    [Fact]
    public void BandCells_EndWhereTheBandOrThePaneDoes()
    {
        var source = Source(
            Column("A", "x", ColumnFreezeMode.Left), Column("B", "x"), Column("C", "x"), Column("D"), Column("E", "x"));
        source.SetColumnBands([Band("x")]);
        FrozenPanes.Resolve(source.Columns, new KumikoStyle(), 2000);

        Assert.Equal((0, 0), source.BandCell(0, 0));
        Assert.Equal((1, 2), source.BandCell(1, 0));
        Assert.Equal((1, 2), source.BandCell(2, 0));
        Assert.Equal((3, 3), source.BandCell(3, 0));
        Assert.Equal((4, 4), source.BandCell(4, 0));

        source.Columns[3].IsVisible = false; // now they are next to each other on screen
        Assert.Equal((1, 3), source.BandCell(1, 0));
    }

    [Theory]
    [InlineData(0, 2, 3, "C,D,E,A,B")]
    [InlineData(3, 2, 0, "D,E,A,B,C")]
    [InlineData(1, 3, 2, "A,E,B,C,D")]
    [InlineData(1, 1, 4, "A,C,D,E,B")]
    [InlineData(1, 2, 1, "A,B,C,D,E")]
    [InlineData(1, 2, 4, "A,B,C,D,E")] // the block would not fit there
    [InlineData(4, 2, 0, "A,B,C,D,E")]
    [InlineData(-1, 2, 0, "A,B,C,D,E")]
    [InlineData(0, 0, 2, "A,B,C,D,E")]
    [InlineData(2, int.MaxValue, 0, "A,B,C,D,E")]
    public void MoveColumns_MovesTheBlockWithOneNotification(int from, int count, int to, string expected)
    {
        var source = Source(Column("A"), Column("B"), Column("C"), Column("D"), Column("E"));
        int order = 0, changed = 0, redraws = 0;
        source.ColumnOrderChanged += (_, _) => order++;
        source.ColumnsChanged += (_, _) => changed++;
        source.ViewChanged += (_, _) => redraws++;

        source.MoveColumns(from, count, to);

        int moved = expected == "A,B,C,D,E" ? 0 : 1;
        Assert.Equal(expected, Order(source));
        Assert.Equal((moved, moved, moved), (order, changed, redraws));
    }
}
