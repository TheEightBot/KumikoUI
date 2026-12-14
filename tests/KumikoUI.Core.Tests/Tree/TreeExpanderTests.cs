using KumikoUI.Core.Editing;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;
using static KumikoUI.Core.Tests.Tree.TreeInput;

namespace KumikoUI.Core.Tests.Tree;

#pragma warning disable KUMIKOEXP002 // HitRegion.TreeExpander

/// <summary>
/// The expander column of a tree (#463): indentation per level up to the cap, the chevron and its target, and everything
/// that has to stay right of it (text, editor, check box, measured widths and heights).
/// </summary>
public class TreeExpanderTests
{
    /// <summary>One root with a single line of descendants, <paramref name="depth"/> levels below it.</summary>
    private static Node[] Chain(int depth)
    {
        var node = new Node($"L{depth}");
        for (int level = depth - 1; level >= 0; level--) node = new Node($"L{level}", node);
        return [node];
    }

    private static (float Chevron, float Text)[] Drawn(InputGrid grid)
    {
        grid.Icons().Calls.Clear();
        var frame = grid.RenderRecorded();
        var chevrons = grid.Icons().Calls.Where(c => c.Icon is KumikoIcon.GroupExpanded or KumikoIcon.GroupCollapsed)
            .Select(c => c.Bounds.X).ToList();
        return Enumerable.Range(0, grid.Source.RowCount)
            .Select(r => (r < chevrons.Count ? chevrons[r] : float.NaN, frame.SingleText(grid.Source.GetItem(r).ToString()!).Rect.X))
            .ToArray();
    }

    [Fact]
    public void LevelsZeroToFive_IndentChevronAndText()
    {
        var drawn = Drawn(Create(Chain(5)));
        for (int level = 0; level <= 5; level++)
        {
            float left = Padding + level * 24f; // GroupIndentWidth
            if (level < 5) Assert.Equal(left, drawn[level].Chevron);
            else Assert.Equal(float.NaN, drawn[level].Chevron); // no children, no chevron
            Assert.Equal(left + Chevron + Gap, drawn[level].Text); // but the same room for it
        }
    }

    [Fact]
    public void TheIndentationStopsAtTheCap()
    {
        var grid = Create(Chain(6), configure: g =>
        {
            g.Source.TreeIndentWidth = 10;
            g.Source.TreeMaxIndentLevel = 3;
        });
        var drawn = Drawn(grid);
        Assert.Equal([8f, 18f, 28f, 38f, 38f, 38f], drawn.Take(6).Select(d => d.Chevron));
        Assert.Equal(38f + Chevron + Gap, drawn[6].Text);

        grid.Tap(38f + Chevron / 2, grid.RowY(5)); // the chevron is where it is drawn
        Assert.Equal(6, grid.Source.RowCount);

        grid.Source.TreeMaxIndentLevel = -1; // no indentation at all
        Assert.All(Drawn(grid).Take(5), d => Assert.Equal(8f, d.Chevron));
    }

    [Fact]
    public void ANarrowColumn_KeepsEveryChevronInside()
    {
        var grid = Create(Chain(5), configure: g => g.Source.Columns[0].Width = 60);
        Drawn(grid);
        Assert.All(grid.Icons().Calls.Where(c => c.Icon == KumikoIcon.GroupExpanded), c =>
        {
            Assert.True(c.Bounds.X >= 8f);
            Assert.True(c.Bounds.Right <= 60f);
        });
        grid.Tap(45, grid.RowY(4));
        Assert.False(grid.Source.GetTreeNode(4)!.IsExpanded);
    }

    [Fact]
    public void TheChevronShowsTheState_InTheColorOfTheText()
    {
        var grid = Create(expanded: false, configure: g => g.Style.SelectionTextColor = new KumikoColor(1, 2, 3));
        Assert.Equal(KumikoIcon.GroupCollapsed, IconOf(0).Icon);
        Assert.Equal(grid.Style.CellTextColor, IconOf(0).Color);
        grid.TapChevron(0);
        Assert.Equal(KumikoIcon.GroupExpanded, IconOf(0).Icon);
        grid.Selection.Select(grid.Source.GetItem(0));
        Assert.Equal(new KumikoColor(1, 2, 3), IconOf(0).Color);

        (KumikoIcon Icon, KumikoColor Color) IconOf(int row)
        {
            grid.Icons().Calls.Clear();
            grid.Render();
            var call = grid.Icons().Calls.Single(c => c.Icon is KumikoIcon.GroupExpanded or KumikoIcon.GroupCollapsed &&
                Math.Abs(c.Bounds.Y + c.Bounds.Height / 2 - grid.RowY(row)) < 1);
            return (call.Icon, call.Color);
        }
    }

    [Fact]
    public void TheExpanderColumn_IsTheFirstOnScreen_OrTheRequestedOne()
    {
        var source = TreeTestSource.Create(TreeTestSource.Roots());
        var (name, size) = (source.Columns[0], source.Columns[1]);
        Assert.Same(name, source.TreeExpanderColumn);

        source.ReorderColumn(0, 1);
        Assert.Same(size, source.TreeExpanderColumn);
        source.RequestedTreeExpanderColumn = name;
        Assert.Same(name, source.TreeExpanderColumn);
        name.IsVisible = false;
        Assert.Same(size, source.TreeExpanderColumn); // there is always one
        name.IsVisible = true;
        source.RequestedTreeExpanderColumn = new KumikoColumn(); // not of this grid
        Assert.Same(size, source.TreeExpanderColumn);

        name.FreezeMode = ColumnFreezeMode.Left; // drawn first
        Assert.Same(name, source.TreeExpanderColumn);
        name.FreezeMode = ColumnFreezeMode.Right;
        size.IsVisible = false;
        Assert.Same(name, source.TreeExpanderColumn);

        source.SetColumns([new KumikoSelectionColumn(), size, name]);
        size.IsVisible = true;
        Assert.Same(size, source.TreeExpanderColumn);
        Assert.Null(new KumikoSource().TreeExpanderColumn);
    }

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse, 4f, 8f)]
    [InlineData(KumikoPointerDeviceType.Pen, 4f, 8f)]
    [InlineData(KumikoPointerDeviceType.Touch, 12f, 16f)]
    public void TheTarget_HasTheMarginsOfAGroupChevron(KumikoPointerDeviceType device, float before, float after)
    {
        var grid = Create();
        float left = Padding + 24f, y = grid.RowY(1); // a1, level 1
        Assert.Equal(HitRegion.Cell, grid.Hit(left - before - 1, y, device).Region);
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(left - before + 1, y, device).Region);
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(left + Chevron + after - 1, y - 17, device).Region);
        var hit = grid.Hit(left + 1, y + 17, device);
        Assert.Equal(HitRegion.TreeExpander, hit.Region);
        Assert.Equal((1, 0), (hit.RowIndex, hit.ColumnIndex));
        Assert.Same(grid.Source.Columns[0], hit.Column);
        Assert.Equal(HitRegion.Cell, grid.Hit(left + Chevron + after + 1, y, device).Region);

        Assert.Equal(HitRegion.Cell, grid.Hit(grid.ChevronX(2), grid.RowY(2), device).Region); // a11 is a leaf
        Assert.Equal(HitRegion.Cell, grid.Hit(200 + Padding + 2, y, device).Region); // another column
    }

    [Fact]
    public void TheTarget_FollowsScrolling_FreezingAndTheDragHandle()
    {
        var grid = Create(configure: g =>
        {
            g.Source.Columns[0].Width = 500;
            g.Source.Columns[1].Width = 500;
        });
        grid.Scroll.OffsetX = 20;
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(grid.ChevronX(1) - 20, grid.RowY(1)).Region);

        grid.Source.Columns[0].Width = 150;
        grid.Source.Columns[0].FreezeMode = ColumnFreezeMode.Left;
        grid.Render();
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(grid.ChevronX(1), grid.RowY(1)).Region);
        grid.Source.Columns[0].FreezeMode = ColumnFreezeMode.Right;
        grid.Render();
        Assert.Equal(HitRegion.Cell, grid.Hit(250 + grid.ChevronX(1), grid.RowY(1)).Region); // Size leads now
        grid.Source.RequestedTreeExpanderColumn = grid.Source.Columns[0];
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(250 + grid.ChevronX(1), grid.RowY(1)).Region);

        grid.Source.Columns[0].FreezeMode = ColumnFreezeMode.None;
        grid.Scroll.OffsetX = 0;
        grid.Style.ShowRowDragHandle = true;
        grid.Render();
        Assert.Equal(HitRegion.TreeExpander, grid.Hit(grid.Style.RowDragHandleWidth + grid.ChevronX(1), grid.RowY(1)).Region);
    }

    [Fact]
    public void ATap_TogglesWithoutSelecting_WhenPressAndReleaseAreOnTheSameChevron()
    {
        var grid = Create();
        grid.TapChevron(1);
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b+ 1:b1 0:c", grid.Rows());
        Assert.Empty(grid.Selection.SelectedItems);
        Assert.False(grid.Selection.CurrentCell.IsValid);
        grid.TapChevron(1);
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", grid.Rows());

        grid.Press(grid.ChevronX(0), grid.RowY(0));
        grid.Release(grid.ChevronX(0), grid.RowY(5));
        grid.Press(150, grid.RowY(0));
        grid.Release(grid.ChevronX(0), grid.RowY(0));
        Assert.Equal(8, grid.Source.RowCount);

        grid.Tap(150, grid.RowY(0)); // the cell still selects
        Assert.Equal("a", Assert.Single(grid.Selection.SelectedItems).ToString());
    }

    [Fact]
    public void ADoubleTap_TogglesTwice_AndAFingerTogglesToo()
    {
        var grid = Create(configure: g => g.Edit.EditTriggers = Core.Editing.EditTrigger.SingleTap | Core.Editing.EditTrigger.DoubleTap);
        int tapped = 0;
        grid.Input.RowDoubleTapped += (_, _) => tapped++;
        grid.TapChevron(0);
        grid.Tap(grid.ChevronX(0), grid.RowY(0), clicks: 2);
        Assert.Equal(8, grid.Source.RowCount);
        Assert.False(grid.Edit.IsEditing);
        Assert.Equal(0, tapped);

        float x = grid.ChevronX(0) + 18; // only a finger's margin reaches here
        grid.Pointer(InputAction.Pressed, x, grid.RowY(0), deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Released, x, grid.RowY(0), timestampMs: 50, deviceType: KumikoPointerDeviceType.Touch);
        Assert.Equal(4, grid.Source.RowCount);
        Assert.Empty(grid.Selection.SelectedItems);
    }

    [Fact]
    public void HoveringTheChevron_ShowsAHandAndItsPill()
    {
        var grid = Create();
        grid.Hover(grid.ChevronX(0), grid.RowY(0));
        Assert.Equal(KumikoCursor.Hand, grid.Cursors.Last());
        var pill = grid.RenderRecorded().Ops.Single(o => o.Kind == DrawOpKind.FillRoundRect && o.Rect.Width == Chevron + 8);
        Assert.Equal(4f, pill.Rect.X);
        grid.Hover(150, grid.RowY(0));
        Assert.DoesNotContain(grid.RenderRecorded().Ops, o => o.Kind == DrawOpKind.FillRoundRect && o.Rect.Width == Chevron + 8);
    }

    [Fact]
    public void AContextMenu_OnTheChevron_IsAboutTheCell()
    {
        var grid = Create();
        KumikoContextRequestedEventArgs? asked = null;
        grid.Input.ContextRequested += (_, e) => asked = e;
        grid.Pointer(InputAction.Pressed, grid.ChevronX(0), grid.RowY(0), button: PointerButton.Secondary);
        grid.Pointer(InputAction.Released, grid.ChevronX(0), grid.RowY(0), button: PointerButton.Secondary);
        Assert.Equal(HitRegion.Cell, asked!.Region);
        Assert.Equal("a", grid.Source.GetItem(asked.RowIndex).ToString());
        Assert.Equal(8, grid.Source.RowCount);
    }

    [Fact]
    public void TheRowsSlide_LikeAGroups_UnlessMotionIsOff()
    {
        var grid = Create(configure: g => g.Input.AnimationsEnabled = true);
        grid.TapChevron(0);
        Assert.True(grid.Input.IsAnimating);
        float b = grid.RenderRecorded().SingleText("b").Rect.Y;
        grid.Input.UpdateAnimations(1000);
        Assert.Equal(4 * 36, b - grid.RenderRecorded().SingleText("b").Rect.Y, 2); // it started where it was

        var still = Create(); // the host turns animations off for reduced motion
        still.TapChevron(0);
        Assert.False(still.Input.IsAnimating);
    }

    [Fact]
    public void TheEditor_OpensRightOfTheChevron_AndATapOnAChevronCommitsIt()
    {
        var grid = Create();
        grid.Tap(150, grid.RowY(1));
        grid.Key(KumikoKey.F2);
        Assert.True(grid.Edit.IsEditing);
        grid.Render();
        var editor = grid.Edit.ActiveEditor!.Bounds;
        Assert.Equal(24 + Chevron + Gap, editor.X);
        Assert.Equal(200, editor.Right);

        grid.Type('!');
        grid.TapChevron(0);
        Assert.False(grid.Edit.IsEditing);
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", grid.Rows());
        grid.TapChevron(0);
        Assert.Contains("!", grid.Source.GetItem(1).ToString());
    }

    [Fact]
    public void ACheckBoxInTheExpanderColumn_IsHitWhereItIsDrawn()
    {
        bool isLeaf = false;
        var grid = Create(configure: g => g.Source.SetColumns([
            new KumikoColumn
            {
                Header = "Flag", Width = 200, ColumnType = KumikoColumnType.Boolean, ValueAccessor = _ => isLeaf,
                ValueSetter = (_, v) => isLeaf = (bool)v!,
            },
        ]));
        float center = Padding + Chevron + Gap + (200 - 2 * Padding - Chevron - Gap) / 2;
        grid.Tap(center, grid.RowY(0));
        Assert.Equal(8, grid.Source.RowCount);
        Assert.True(isLeaf);
    }

    [Fact]
    public void AutoFit_AndWrappedRows_CountTheIndentation()
    {
        var items = new[] { new Node("12345", new Node("12345")) };
        var grid = Create(items);
        var column = grid.Source.Columns[0];
        var ctx = new RecordingDrawingContext();
        float nested = new KumikoLayoutEngine().CalculateAutoFitWidth(column, grid.Source, ctx, grid.Style, 0, 1);
        grid.Source.SetTreeNodeExpanded(items[0], false);
        float root = new KumikoLayoutEngine().CalculateAutoFitWidth(column, grid.Source, ctx, grid.Style, 0, 1);
        Assert.True(nested >= 2 * Padding + 24 + Chevron + Gap + 5 * 8, $"{nested}");
        Assert.True(root < nested || root == new KumikoLayoutEngine().MeasureHeaderFitWidth(column, ctx, grid.Style), $"{root}");

        // 22 characters fill 176 of the 184 px of a plain cell, but not what a chevron and one level leave
        var wrapped = Create(new[] { new Node("r", new Node("aaaaaaaaaa bbbbbbbbbbb")) }, configure: g =>
        {
            g.Source.Columns[0].TextWrap = KumikoTextWrap.Word;
            g.Style.RowHeightMode = KumikoRowHeightMode.Auto;
        });
        wrapped.Render();
        Assert.True(wrapped.Source.RowLayout.GetRowHeight(1, wrapped.Style) > 36);
        wrapped.Source.TreeIndentWidth = 0;
        wrapped.Source.TreeMaxIndentLevel = 0;
        wrapped.Source.Columns[0].Width = 212;
        wrapped.Render();
        Assert.Equal(36, wrapped.Source.RowLayout.GetRowHeight(1, wrapped.Style));
    }

    // ── Expanding and collapsing for the host (#464) ──

    private static bool Set(InputGrid grid, object item, bool expanded) =>
        grid.Input.SetTreeItemExpanded(item, expanded, grid.Source, grid.Selection);

    [Fact]
    public void TheEvents_ComeInOrder_AroundTheChange()
    {
        var grid = Create();
        var log = new List<string>();
        grid.Source.TreeNodeExpanding += (_, e) => log.Add($"expanding {e.Item} {grid.Source.RowCount}");
        grid.Source.TreeNodeExpanded += (_, e) => log.Add($"expanded {e.Item} {grid.Source.RowCount}");
        grid.Source.TreeNodeCollapsing += (_, e) => log.Add($"collapsing {e.Item} {grid.Source.RowCount}");
        grid.Source.TreeNodeCollapsed += (_, e) => log.Add($"collapsed {e.Item} {grid.Source.RowCount}");
        var b = grid.Source.GetItem(5);

        grid.TapChevron(5);
        Assert.True(Set(grid, b, false)); // already
        Assert.True(Set(grid, b, true));
        Assert.False(Set(grid, new Node("other"), true));
        Assert.True(grid.Input.CollapseAllTreeNodes(grid.Source, grid.Selection));

        Assert.Equal(["collapsing b 8", "collapsed b 7", "expanding b 7", "expanded b 8"], log);
        Assert.Equal(3, grid.Source.RowCount);
    }

    [Fact]
    public void ACanceledToggle_ChangesNothing_AndDoesNotAnimate()
    {
        var grid = Create(configure: g => g.Input.AnimationsEnabled = true);
        grid.Source.TreeNodeCollapsing += (_, e) => e.Cancel = true;
        grid.TapChevron(0);
        Assert.False(Set(grid, grid.Source.GetItem(0), false));
        Assert.Equal(8, grid.Source.RowCount);
        Assert.False(grid.Input.IsAnimating);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CollapsingAroundTheEditedRow_CommitsTheEdit_UnlessItIsRefused(int how)
    {
        foreach (bool valid in new[] { true, false })
        {
            var grid = Create();
            if (!valid) grid.Edit.CellValidator = (_, _, _) => CellValidationResult.Error("no");
            var root = grid.Source.GetItem(0);
            var edited = (Node)grid.Source.GetItem(1);
            grid.Select(1, 0);
            grid.Key(KumikoKey.F2);
            grid.Type('!');
            grid.Render();
            if (how == 0) grid.TapChevron(0);
            else if (how == 1) Assert.Equal(valid, Set(grid, root, false));
            else Assert.Equal(valid, grid.Input.CollapseAllTreeNodes(grid.Source, grid.Selection));

            Assert.Equal(!valid, grid.Edit.IsEditing);
            Assert.Equal(valid, edited.Name.Contains('!'));
            Assert.Equal(!valid, grid.Source.GetTreeNode(0)!.IsExpanded);
        }
    }

    [Fact]
    public void ExpandingElsewhere_KeepsTheEditOnItsRow()
    {
        var grid = Create();
        Set(grid, grid.Source.GetItem(0), false);
        grid.Select(1, 0); // b
        grid.Key(KumikoKey.F2);
        Set(grid, grid.Source.GetItem(0), true);
        grid.Render();
        Assert.True(grid.Edit.IsEditing);
        Assert.Equal(5, grid.Edit.EditCell.Row);
    }

    [Fact]
    public void AutoFit_FollowsTheIndentationAndTheStyle()
    {
        var grid = Create(Chain(3), configure: g => g.Source.Columns[0].SizeMode = ColumnSizeMode.Auto);
        float deep = grid.Source.Columns[0].Width;
        grid.Style.GroupIndentWidth = 40;
        grid.Render();
        Assert.Equal(deep + 3 * 16, grid.Source.Columns[0].Width, 1);
        grid.Source.TreeMaxIndentLevel = 2;
        grid.Render();
        Assert.Equal(deep + 2 * 40 - 3 * 24, grid.Source.Columns[0].Width, 1);
    }

    // ── Context rows of a filter (#466) ──

    [Fact]
    public void TheAncestorsOfAMatch_AreMutedAndItalic()
    {
        var grid = Create(configure: g => g.Style.SelectionTextColor = new KumikoColor(1, 2, 3));
        grid.Source.SetFilter(i => i.ToString() is "a1" or "b");
        Assert.Equal("0:a+? 1:a1 0:b", grid.Rows());
        Assert.Equal((grid.Style.EmptyViewTextColor, true), Text("a"));
        Assert.Equal((grid.Style.CellTextColor, false), Text("a1"));
        grid.Selection.Select(grid.Source.GetItem(0));
        Assert.Equal((new KumikoColor(1, 2, 3), true), Text("a"));
        grid.Source.SetFilter(null);
        grid.Selection.Clear();
        Assert.Equal((grid.Style.CellTextColor, false), Text("a"));

        (KumikoColor, bool) Text(string text)
        {
            var op = grid.RenderRecorded().SingleText(text);
            return (op.Color, op.Font!.Value.IsItalic);
        }
    }
}
