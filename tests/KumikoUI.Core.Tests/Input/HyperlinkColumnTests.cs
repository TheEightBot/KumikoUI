using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The Hyperlink column type (#375): drawing, the link's hit area, activation and the scheme policy.</summary>
public class HyperlinkColumnTests
{
    private sealed class Launcher : IKumikoUriLauncher
    {
        public List<Uri> Launched { get; } = new();
        public Task<bool> LaunchAsync(Uri uri)
        {
            Launched.Add(uri);
            return Task.FromResult(true);
        }
    }

    private sealed record Created(InputGrid Grid, Launcher Launcher, List<KumikoHyperlinkTappedEventArgs> Taps);

    /// <summary>City is the link column: its text is a URL, "Oslo" for the other rows is not one.</summary>
    private static Created Create(Action<InputGrid>? configure = null, string url = "https://example.com/a")
    {
        var launcher = new Launcher();
        var taps = new List<KumikoHyperlinkTappedEventArgs>();
        var grid = new InputGrid(rows: 6, configure: g =>
        {
            g.City.ColumnType = KumikoColumnType.Hyperlink;
            g.Items[0].City = url;
            g.Items[1].City = "Oslo";
            g.Input.UriLauncher = launcher;
            g.Input.HyperlinkTapped += (_, e) => taps.Add(e);
            configure?.Invoke(g);
        });
        return new Created(grid, launcher, taps);
    }

    private static float LinkX(InputGrid g, float offset) => 200 + g.Style.CellPadding + offset; // City starts at 200

    [Fact]
    public void TapOnTheText_RaisesTheEventAndLaunchesTheUri()
    {
        var (g, launcher, taps) = Create();

        g.Tap(LinkX(g, 5), g.RowY(0));

        var tap = Assert.Single(taps);
        Assert.Same(g.Items[0], tap.DataItem);
        Assert.Same(g.City, tap.Column);
        Assert.Equal(new Uri("https://example.com/a"), tap.Uri);
        Assert.Equal(new Uri("https://example.com/a"), Assert.Single(launcher.Launched));
    }

    [Fact]
    public void TapBesideTheText_OnlySelectsTheRow()
    {
        var (g, launcher, taps) = Create();
        float textWidth = "https://example.com/a".Length * RecordingDrawingContext.CharWidth;
        float beyond = LinkX(g, 0) + textWidth + 20;
        g.City.Width = 400; // wide enough for the click to still be inside the cell

        g.Render();
        g.Tap(beyond, g.RowY(0));

        Assert.Empty(taps);
        Assert.Empty(launcher.Launched);
        Assert.Equal(0, g.Selection.CurrentCell.Row);
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Shift)]
    public void CtrlOrShiftClick_KeepsItsSelectionMeaning(InputModifiers modifiers)
    {
        var (g, launcher, taps) = Create();

        g.Tap(LinkX(g, 5), g.RowY(0), modifiers);

        Assert.Empty(taps);
        Assert.Empty(launcher.Launched);
    }

    [Fact]
    public void AHandler_ThatSetsHandled_StopsTheLaunch()
    {
        var (g, launcher, taps) = Create();
        g.Input.HyperlinkTapped += (_, e) => e.Handled = true;

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Single(taps);
        Assert.Empty(launcher.Launched);
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///etc/passwd")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ms-settings:network")]
    public void ASchemeThatIsNotWebMailOrPhone_RaisesTheEventButNeverLaunches(string url)
    {
        var (g, launcher, taps) = Create(url: url);

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Equal(new Uri(url), Assert.Single(taps).Uri);
        Assert.Empty(launcher.Launched);
    }

    [Theory]
    [InlineData("http://example.com/")]
    [InlineData("https://example.com/")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("tel:+15550100")]
    public void TheAllowedSchemes_Launch(string url)
    {
        var (g, launcher, _) = Create(url: url);

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Single(launcher.Launched);
    }

    [Theory]
    [InlineData("Oslo")]
    [InlineData("name@example.com")]
    [InlineData("+1 555 0100")]
    [InlineData("/home/user")]
    [InlineData("")]
    public void AValueThatIsNotAnAbsoluteUri_HasNoUri(string text)
    {
        var (g, launcher, taps) = Create(url: text);

        g.Tap(LinkX(g, 2), g.RowY(1));
        g.Tap(LinkX(g, 2), g.RowY(0));

        Assert.All(taps, t => Assert.Null(t.Uri));
        Assert.Empty(launcher.Launched);
    }

    [Fact]
    public void WithNoLauncher_TheEventStillFires()
    {
        var (g, launcher, taps) = Create(g => g.Input.UriLauncher = null);

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Single(taps);
        Assert.Empty(launcher.Launched);
    }

    [Fact]
    public void ALauncherThatThrows_DoesNotBreakTheGrid()
    {
        var (g, _, taps) = Create(g => g.Input.UriLauncher = new ThrowingLauncher());

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Single(taps);
    }

    private sealed class ThrowingLauncher : IKumikoUriLauncher
    {
        public Task<bool> LaunchAsync(Uri uri) => throw new InvalidOperationException("no handler");
    }

    [Fact]
    public void TheUriPath_SeparatesTheTextFromTheLink()
    {
        var (g, launcher, taps) = Create(g =>
        {
            g.Items[0].Dept = "https://example.com/dept";
            g.City.HyperlinkUriPath = "Dept";
        });

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Equal(new Uri("https://example.com/dept"), Assert.Single(launcher.Launched));
        Assert.Single(taps);
    }

    [Fact]
    public void TheUriSelector_WinsOverThePath()
    {
        var (g, launcher, _) = Create(g =>
        {
            g.Items[0].Dept = "https://example.com/dept";
            g.City.HyperlinkUriPath = "Dept";
            g.City.HyperlinkUriSelector = item => new Uri("https://example.com/n/" + ((InputGrid.Item)item).Name);
        });

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Equal(new Uri("https://example.com/n/N00"), Assert.Single(launcher.Launched));
    }

    [Fact]
    public void ARelativeSelectorResult_IsNoLink()
    {
        var (g, launcher, taps) = Create(g => g.City.HyperlinkUriSelector = _ => new Uri("/relative", UriKind.Relative));

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Null(Assert.Single(taps).Uri);
        Assert.Empty(launcher.Launched);
    }

    [Fact]
    public void ATypedUriValue_IsUsedAsIs()
    {
        var uri = new Uri("https://example.com/typed");
        var (g, launcher, _) = Create(g =>
        {
            g.City.PropertyName = null!;
            g.City.ValueAccessor = _ => uri;
        });

        g.Tap(LinkX(g, 2), g.RowY(0));

        Assert.Equal(uri, Assert.Single(launcher.Launched));
    }

    [Theory]
    [InlineData(KumikoKey.Enter)]
    [InlineData(KumikoKey.Space)]
    public void EnterAndSpace_OnTheCurrentCell_OpenTheLink(KumikoKey key)
    {
        var (g, launcher, taps) = Create();
        g.Select(0, 2);

        var e = g.Key(key);

        Assert.True(e.Handled);
        Assert.Single(taps);
        Assert.Single(launcher.Launched);
    }

    [Fact]
    public void Space_OnAnotherColumn_StillTogglesTheRowSelection()
    {
        var (g, _, taps) = Create();
        g.Select(0, 0);

        g.Key(KumikoKey.Space);

        Assert.Empty(taps);
        Assert.Contains(0, g.Selection.SelectedRows);
    }

    [Fact]
    public void ShiftSpace_OnALinkCell_DoesNotOpenIt()
    {
        var (g, _, taps) = Create();
        g.Select(0, 2);

        g.Key(KumikoKey.Space, InputModifiers.Shift);

        Assert.Empty(taps);
    }

    [Fact]
    public void TheHandCursor_ShowsOverTheTextOnly()
    {
        var (g, _, _) = Create(g => g.City.Width = 400);
        g.Render();

        g.Hover(LinkX(g, 5), g.RowY(0));
        Assert.Equal(KumikoCursor.Hand, g.Input.Cursor);

        g.Hover(LinkX(g, 5 + "https://example.com/a".Length * RecordingDrawingContext.CharWidth + 30), g.RowY(0));
        Assert.NotEqual(KumikoCursor.Hand, g.Input.Cursor);
    }

    [Fact]
    public void ALinkColumn_IsNotEdited()
    {
        var (g, _, _) = Create();
        g.Select(0, 2);

        g.Key(KumikoKey.F2);
        g.Tap(LinkX(g, 5), g.RowY(2), clicks: 2);

        Assert.False(g.Selection.IsEditing);
    }

    [Fact]
    public void TheText_IsDrawnInTheLinkColorWithAnUnderlineTheWidthOfTheText()
    {
        var (g, _, _) = Create();
        var color = new KumikoColor(10, 20, 200);
        g.Style.HyperlinkColor = color;

        var ctx = g.RenderRecorded();

        var text = ctx.Texts.First(t => t.Text == "https://example.com/a");
        Assert.Equal(color, text.Color);
        // Every row of the column is a link. The first row's text is longer than the cell and is cut, so its line
        // stops at the cell's edge; "Oslo" is as wide as its four characters
        float cellWidth = g.City.Width - g.Style.CellPadding * 2;
        Assert.Single(ctx.Lines, l => l.Color == color && Math.Abs(l.Rect.Width - cellWidth) < 0.5f);
        Assert.Equal(5, ctx.Lines.Count(l => l.Color == color && Math.Abs(l.Rect.Width - 32) < 0.5f));
        Assert.All(ctx.Lines.Where(l => l.Color == color), l => Assert.Equal(text.Rect.X, l.Rect.X, 1));
    }

    [Fact]
    public void WithoutTheUnderline_NoLineIsDrawn()
    {
        var (g, _, _) = Create();
        g.Style.HyperlinkUnderline = false;

        var ctx = g.RenderRecorded();

        Assert.DoesNotContain(ctx.Lines, l => l.Color == g.Style.HyperlinkColor);
    }

    [Fact]
    public void UnderPointer_UsesTheHoverColor()
    {
        var (g, _, _) = Create();
        var hover = new KumikoColor(200, 0, 0);
        g.Style.HyperlinkHoverColor = hover;

        g.Hover(LinkX(g, 5), g.RowY(0));
        var ctx = g.RenderRecorded();

        Assert.Equal(hover, ctx.Texts.First(t => t.Text == "https://example.com/a").Color);
    }

    [Fact]
    public void TheHyperlinkColumn_FiltersAndSearchesAsText()
    {
        var condition = new FilterCondition { TextOperator = TextFilterOperator.Contains, Value = "example" };

        Assert.True(condition.Evaluate("https://example.com", KumikoColumnType.Hyperlink));
        Assert.False(condition.Evaluate("https://other.org", KumikoColumnType.Hyperlink));
        Assert.True(new KumikoColumn { ColumnType = KumikoColumnType.Hyperlink }.IsSearchable);
    }

    [Fact]
    public void TheDefaultsAreOff_ForEveryOtherColumnType()
    {
        var g = new InputGrid(rows: 3);
        var taps = new List<KumikoHyperlinkTappedEventArgs>();
        g.Input.HyperlinkTapped += (_, e) => taps.Add(e);

        g.Tap(LinkX(g, 5), g.RowY(0));

        Assert.Empty(taps);
    }
}
