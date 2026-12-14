using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.RowDetails;
using KumikoUI.Core.Tests.Tree;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The shortcuts of the features that are off by default, remapped in <see cref="KumikoKeyBindings"/> (#342).</summary>
public class FeatureKeyBindingsTests
{
    private static void Bind(InputGrid g, KumikoKey key, KumikoKeyCommand command) =>
        g.Input.KeyBindings[new KumikoShortcut(key, InputModifiers.None)] = command;

    [Fact]
    public void Undo_AndRedo_CanBeRemapped_AndUnbound()
    {
        var g = new InputGrid(configure: x => x.Edit.UndoStack.IsEnabled = true);
        g.Select(0, 0);
        g.Key(KumikoKey.F2);
        g.Type('x');
        g.Key(KumikoKey.Enter);
        g.Edit.CancelEdit();
        Assert.Equal("x", g.Items[0].Name);
        Bind(g, KumikoKey.F5, KumikoKeyCommand.Undo);
        Bind(g, KumikoKey.F6, KumikoKeyCommand.Redo);
        g.Input.KeyBindings.Remove(new KumikoShortcut(KumikoKey.Z, InputModifiers.Control));

        Assert.False(g.Key(KumikoKey.Z, InputModifiers.Control).Handled);
        Assert.Equal("x", g.Items[0].Name);
        g.Key(KumikoKey.F5);
        Assert.Equal("N00", g.Items[0].Name);
        g.Key(KumikoKey.F6);
        Assert.Equal("x", g.Items[0].Name);
    }

    [Fact]
    public void ARemappedArrow_WorksInTheNewItemRow_TheTree_TheFilterRow_AndTheHeaders()
    {
        var newRow = new InputGrid(rows: 2, configure: x => x.Source.NewRowPosition = KumikoNewRowPosition.Bottom);
        Bind(newRow, KumikoKey.F7, KumikoKeyCommand.MoveDown);
        Bind(newRow, KumikoKey.F8, KumikoKeyCommand.MoveUp);
        newRow.Select(1, 0);
        newRow.Key(KumikoKey.F7);
        Assert.True(newRow.Selection.IsNewRowCurrent);
        newRow.Key(KumikoKey.F8);
        Assert.Equal(1, newRow.Selection.CurrentCell.Row);

        var tree = TreeInput.Create();
        int rows = tree.Source.RowCount;
        Bind(tree, KumikoKey.F7, KumikoKeyCommand.MoveLeft);
        tree.Select(0, 0);
        tree.Key(KumikoKey.F7);
        Assert.True(tree.Source.RowCount < rows);

        var filter = new InputGrid(configure: x => x.Style.ShowFilterRow = true);
        Bind(filter, KumikoKey.F7, KumikoKeyCommand.MoveUp);
        Bind(filter, KumikoKey.F8, KumikoKeyCommand.MoveRight);
        filter.Select(0, 0);
        filter.Key(KumikoKey.F7);
        Assert.Same(filter.Name, filter.Input.FilterRowColumn);
        filter.Key(KumikoKey.F8);
        Assert.Same(filter.Age, filter.Input.FilterRowColumn);

        var headers = new InputGrid(configure: x => x.Input.AllowHeaderKeyboardNavigation = true);
        Bind(headers, KumikoKey.F7, KumikoKeyCommand.MoveUp);
        Bind(headers, KumikoKey.F8, KumikoKeyCommand.MoveRight);
        headers.Select(0, 0);
        headers.Key(KumikoKey.F7);
        Assert.Same(headers.Name, headers.Input.FocusedHeader);
        headers.Key(KumikoKey.F8);
        Assert.Same(headers.Age, headers.Input.FocusedHeader);
    }

    [Fact]
    public void AnUnboundUp_DoesNotReachTheFilterRow()
    {
        var g = new InputGrid(configure: x => x.Style.ShowFilterRow = true);
        g.Select(0, 0);
        g.Input.KeyBindings.Remove(new KumikoShortcut(KumikoKey.Up, InputModifiers.None));

        Assert.False(g.Key(KumikoKey.Up).Handled);
        Assert.Null(g.Input.FilterRowColumn);
    }

    [Theory]
    [InlineData(KumikoKeyCommand.CommitRow, KumikoKeyCommand.Activate)]
    [InlineData(KumikoKeyCommand.MoveFirstRow, KumikoKeyCommand.MoveUp)]
    [InlineData(KumikoKeyCommand.ExtendLastColumn, KumikoKeyCommand.ExtendRight)]
    [InlineData(KumikoKeyCommand.SelectRows, KumikoKeyCommand.ToggleSelection)]
    [InlineData(KumikoKeyCommand.ExpandRowDetails, KumikoKeyCommand.MoveDown)]
    [InlineData(KumikoKeyCommand.NextPage, KumikoKeyCommand.MovePageDown)]
    [InlineData(KumikoKeyCommand.LastPage, KumikoKeyCommand.MoveRowEnd)]
    [InlineData(KumikoKeyCommand.MoveUp, KumikoKeyCommand.MoveUp)]
    public void WithoutItsFeature_ACommand_IsTheOneTheKeyHadBefore(KumikoKeyCommand command, KumikoKeyCommand expected) =>
        Assert.Equal(expected, KumikoKeyBindings.WithoutFeature(command));

    [Fact]
    public void RowDetails_Paging_AndTheFilters_CanBeRemapped()
    {
        var details = new InputGrid(configure: x => x.Source.RowDetails.Renderer = new RowDetailsGridTests.ButtonPanel());
        Bind(details, KumikoKey.F7, KumikoKeyCommand.ExpandRowDetails);
        details.Select(1, 0);
        details.Key(KumikoKey.F7);
        Assert.True(details.Source.RowDetails.IsExpanded(details.Items[1]));

        var paging = new InputGrid(configure: x => x.Source.Paging.PageSize = 10);
        Bind(paging, KumikoKey.F7, KumikoKeyCommand.LastPage);
        paging.Select(1, 0);
        paging.Key(KumikoKey.F7);
        Assert.Equal(2, paging.Source.Paging.PageIndex);

        var filtered = new InputGrid(configure: x =>
        {
            x.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
            x.Source.SetColumnFilter(x.City, new FilterDescription(x.City) { SelectedValues = new HashSet<string> { "Oslo" } });
        });
        Bind(filtered, KumikoKey.F7, KumikoKeyCommand.ClearFilters);
        filtered.Key(KumikoKey.F7);
        Assert.False(filtered.Source.IsFiltered);
    }

    [Fact]
    public void APlainKeyBoundToAPagingCommand_StaysTheEditorsDuringAnEdit()
    {
        var g = new InputGrid(configure: x => x.Source.Paging.PageSize = 10);
        Bind(g, KumikoKey.Home, KumikoKeyCommand.LastPage);
        g.Select(1, 0);
        g.Key(KumikoKey.F2);

        g.Key(KumikoKey.Home);

        Assert.True(g.Edit.IsEditing);
        Assert.Equal(0, g.Source.Paging.PageIndex);
    }

    [Fact]
    public void ThePreviewEvent_NamesTheNewCommands()
    {
        var g = new InputGrid();
        var seen = new List<KumikoKeyCommand>();
        g.Input.PreviewKeyDown += (_, e) => seen.Add(e.Command);

        g.Key(KumikoKey.Z, InputModifiers.Meta);
        g.Key(KumikoKey.Enter, InputModifiers.Control);

        Assert.Equal(new[] { KumikoKeyCommand.Undo, KumikoKeyCommand.CommitRow }, seen);
    }
}
