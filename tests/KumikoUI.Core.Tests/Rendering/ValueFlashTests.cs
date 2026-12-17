using System.ComponentModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>Flashing a cell when its value changes while it is on screen (#399).</summary>
public class ValueFlashTests
{
    private sealed class Tick : INotifyPropertyChanged
    {
        private decimal _price;
        private string _note = "";
        private int _hidden;

        public string Name { get; init; } = "";

        public decimal Price { get => _price; set { _price = value; Raise(nameof(Price)); } }

        public string Note { get => _note; set { _note = value; Raise(nameof(Note)); } }

        public int Hidden { get => _hidden; set { _hidden = value; Raise(nameof(Hidden)); } }

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    // Column x: Name 0, Price 150, Note 300; rows 36 tall under a 40 px header, a viewport of 600 x 400 (about ten rows)
    private const float PriceX = 150f;
    private const float NoteX = 300f;

    private sealed class Rig
    {
        public RenderHarness H { get; }
        public List<Tick> Items { get; }
        public KumikoInputController Input { get; }

        public Rig(int rows = 8, KumikoValueFlashMode priceMode = KumikoValueFlashMode.UpDown,
            KumikoValueFlashMode noteMode = KumikoValueFlashMode.Changed, bool animate = true, Action<Rig>? configure = null)
        {
            H = RenderHarness.Create(rows: 1, width: 600, height: 400);
            Items = Enumerable.Range(0, rows).Select(i => new Tick { Name = $"T{i:D2}", Price = 100 + i, Note = "n" }).ToList();
            H.Source.SetColumns(new[]
            {
                new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 150 },
                new KumikoColumn { Header = "Price", PropertyName = "Price", Width = 150, ColumnType = KumikoColumnType.Numeric, ValueFlash = priceMode },
                new KumikoColumn { Header = "Note", PropertyName = "Note", Width = 150, ValueFlash = noteMode },
            });
            H.Source.SetItems(Items);
            Input = new KumikoInputController { AnimationsEnabled = animate };
            H.Renderer.InputController = Input;
            configure?.Invoke(this);
            H.Render(); // the first frame: the cells now on screen are the ones that can flash
        }

        public KumikoStyle Style => H.Style;

        /// <summary>The fills of the flash colors (the harness gives every style color its own value) in one column.</summary>
        public List<DrawOp> Flashes(RecordingDrawingContext ctx, float columnX) =>
            ctx.Ops.Where(o => o.Kind == DrawOpKind.FillRect && Math.Abs(o.Rect.X - columnX) < 0.01f && Math.Abs(o.Rect.Width - 150) < 0.01f
                && IsFlashColor(o.Color)).ToList();

        public bool IsFlashColor(KumikoColor c) =>
            Same(c, Style.ValueFlashColor) || Same(c, Style.ValueFlashUpColor) || Same(c, Style.ValueFlashDownColor);

        public static bool Same(KumikoColor a, KumikoColor b) => a.R == b.R && a.G == b.G && a.B == b.B;

        public float RowTop(int row) => H.RowTop(row);
    }

    // ── The flash ──

    [Fact]
    public void AChangeOfAVisibleCell_FlashesOnTheNextFrame_AndNotBefore()
    {
        var r = new Rig();
        Assert.Empty(r.Flashes(r.H.Render(), NoteX));

        r.Items[2].Note = "changed";

        var ctx = r.H.Render();
        var flash = Assert.Single(r.Flashes(ctx, NoteX));
        Assert.True(Rig.Same(flash.Color, r.Style.ValueFlashColor));
        Assert.Equal(r.RowTop(2), flash.Rect.Y, 2);
        Assert.Equal(36, flash.Rect.Height, 2);
        Assert.True(r.Input.IsAnimating, "the host keeps its frame loop running while the flash fades");
    }

    [Fact]
    public void TheFlash_IsDrawnAfterTheCellBackground_AndBeforeItsText()
    {
        var r = new Rig();
        r.Items[2].Note = "changed";

        var ctx = r.H.Render();
        var flash = Assert.Single(r.Flashes(ctx, NoteX));
        var text = Assert.Single(ctx.Texts, t => t.Text == "changed");

        Assert.True(flash.Index < text.Index);
        Assert.True(ctx.Ops.First(o => o.Kind == DrawOpKind.FillRect && Math.Abs(o.Rect.Y - r.RowTop(2)) < 0.01f && o.Rect.Width > 500).Index < flash.Index,
            "the row background comes first");
    }

    [Fact]
    public void TheFlash_FadesOut_AndEndsAfterTheDuration()
    {
        var r = new Rig();
        r.Style.ValueFlashDuration = TimeSpan.FromMilliseconds(600);
        r.Items[2].Note = "changed";
        byte Alpha() => Assert.Single(r.Flashes(r.H.Render(), NoteX)).Color.A;

        byte start = Alpha();
        r.Input.UpdateAnimations(150);
        byte quarter = Alpha();
        r.Input.UpdateAnimations(300);
        byte late = Alpha();

        Assert.True(start > quarter && quarter > late && late > 0, $"{start} > {quarter} > {late} > 0");
        Assert.False(r.Input.UpdateAnimations(200), "the flash is over");
        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.Input.IsAnimating);
    }

    [Fact]
    public void ARepeatChange_RestartsTheFlash()
    {
        var r = new Rig();
        r.Items[2].Note = "a";
        r.H.Render();
        r.Input.UpdateAnimations(500);
        byte faded = Assert.Single(r.Flashes(r.H.Render(), NoteX)).Color.A;

        r.Items[2].Note = "b";

        byte restarted = Assert.Single(r.Flashes(r.H.Render(), NoteX)).Color.A;
        Assert.True(restarted > faded);
        Assert.Equal(1, r.Input.Animations.FlashCount);
    }

    [Fact]
    public void SeveralCellsFlashTogether_EachOnItsOwn()
    {
        var r = new Rig();

        r.Items[1].Note = "x";
        r.Items[4].Note = "y";
        r.Items[4].Price = 1;

        var ctx = r.H.Render();
        Assert.Equal(2, r.Flashes(ctx, NoteX).Count);
        Assert.Single(r.Flashes(ctx, PriceX));
    }

    [Fact]
    public void SeveralChangesOfOneItemBetweenFrames_FlashEveryChangedColumn()
    {
        var r = new Rig();

        r.Items[2].Price = 500;
        r.Items[2].Note = "z";
        r.Items[2].Price = 1;   // the same cell again: the cache entry is already stale, it still flashes (down from what was shown)

        var ctx = r.H.Render();
        Assert.Single(r.Flashes(ctx, NoteX));
        var price = Assert.Single(r.Flashes(ctx, PriceX));
        Assert.True(Rig.Same(price.Color, r.Style.ValueFlashDownColor));
    }

    [Fact]
    public void ChangeOfEveryProperty_ThenAnother_FlashesBoth()
    {
        var r = new Rig();

        r.Items[1].Raise(null);          // nothing differs: no flash, but every cache entry of the item goes stale
        r.Items[1].Note = "z";
        r.Items[1].Price = 5;

        var ctx = r.H.Render();
        Assert.Single(r.Flashes(ctx, NoteX));
        Assert.Single(r.Flashes(ctx, PriceX));
    }

    // ── Up and down ──

    [Fact]
    public void UpDown_ARisingNumberFlashesUp_AFallingOneDown()
    {
        var r = new Rig();

        r.Items[1].Price = 500;
        r.Items[3].Price = 1;

        var ctx = r.H.Render();
        var flashes = r.Flashes(ctx, PriceX).OrderBy(f => f.Rect.Y).ToList();
        Assert.Equal(2, flashes.Count);
        Assert.True(Rig.Same(flashes[0].Color, r.Style.ValueFlashUpColor));
        Assert.True(Rig.Same(flashes[1].Color, r.Style.ValueFlashDownColor));
    }

    [Fact]
    public void UpDown_ANumberThatDidNotMove_DoesNotFlash()
    {
        var r = new Rig();

        r.Items[1].Price = r.Items[1].Price; // raises the change, with the same value

        Assert.Empty(r.Flashes(r.H.Render(), PriceX));
    }

    [Fact]
    public void UpDown_AValueThatIsNotANumber_FlashesLikeChanged()
    {
        var r = new Rig(noteMode: KumikoValueFlashMode.UpDown);

        r.Items[1].Note = "z";

        Assert.True(Rig.Same(Assert.Single(r.Flashes(r.H.Render(), NoteX)).Color, r.Style.ValueFlashColor));
    }

    [Fact]
    public void Changed_UsesOneColor_ForNumbersToo()
    {
        var r = new Rig(priceMode: KumikoValueFlashMode.Changed);

        r.Items[1].Price = 500;
        r.Items[3].Price = 1;

        Assert.All(r.Flashes(r.H.Render(), PriceX), f => Assert.True(Rig.Same(f.Color, r.Style.ValueFlashColor)));
    }

    // ── What does not flash ──

    [Fact]
    public void AColumnWithoutAFlashMode_NeverFlashes()
    {
        var r = new Rig(noteMode: KumikoValueFlashMode.None);

        r.Items[1].Note = "z";

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.Input.IsAnimating);
    }

    [Fact]
    public void AnOffScreenItem_DoesNotFlash_NorWhenScrolledIntoView()
    {
        var r = new Rig(rows: 100);
        r.H.Scroll.OffsetY = 36 * 50;
        r.H.Render();

        r.Items[2].Note = "far away"; // row 2 is above the viewport
        r.H.Scroll.OffsetY = 0;
        var ctx = r.H.Render();

        Assert.Empty(r.Flashes(ctx, NoteX));
        Assert.Equal(0, r.Input.Animations.FlashCount);
    }

    [Fact]
    public void AnItemJustBelowTheViewport_DoesNotFlash()
    {
        var r = new Rig(rows: 40);

        r.Items[30].Note = "below"; // not drawn by the last frame, though the display text ring may still hold it
        r.H.Scroll.OffsetY = 36 * 25;
        var ctx = r.H.Render();

        Assert.Empty(r.Flashes(ctx, NoteX));
    }

    [Fact]
    public void AnotherProperty_DoesNotFlashTheColumn()
    {
        var r = new Rig();

        r.Items[1].Hidden = 5;

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.Empty(r.Flashes(r.H.Render(), PriceX));
    }

    [Fact]
    public void ChangeOfEveryProperty_FlashesTheFlashingColumnsThatChanged()
    {
        var r = new Rig();
        r.Items[1].Note = "silent"; // set before, so the next frame shows it
        r.H.Render();
        r.Input.UpdateAnimations(1000);
        r.H.Render();

        r.Items[1].Raise(null); // everything changed, though nothing differs: no flash

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
    }

    [Fact]
    public void WithAnimationsOff_NothingFlashes_AndNothingPilesUp()
    {
        var r = new Rig(animate: false);

        r.Items[1].Note = "z";

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.Input.IsAnimating);
        Assert.False(r.H.Source.HasPendingFlashes);

        r.Input.AnimationsEnabled = true; // turned on later: the old change does not flash now
        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
    }

    [Fact]
    public void TheStyleCanTurnFlashesOff()
    {
        var r = new Rig(configure: g => g.Style.EnableAnimations = false);

        r.Items[1].Note = "z";

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.Input.IsAnimating);
    }

    [Fact]
    public void ADurationOfZero_ShowsNoFlash()
    {
        var r = new Rig(configure: g => g.Style.ValueFlashDuration = TimeSpan.FromMilliseconds(0));

        r.Items[1].Note = "z";

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.Input.IsAnimating);
    }

    [Fact]
    public void WithoutAnInputController_NothingFlashes()
    {
        var r = new Rig();
        r.H.Renderer.InputController = null;

        r.Items[1].Note = "z";

        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
        Assert.False(r.H.Source.HasPendingFlashes);
    }

    [Fact]
    public void ValuesTheGridsEditorWrites_DoNotFlash()
    {
        var r = new Rig();
        var note = r.H.Column("Note");

        Assert.True(r.H.Source.SetCellValue(1, note, "typed"));

        Assert.Equal("typed", r.Items[1].Note);
        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
    }

    [Fact]
    public void DisablingAnimations_EndsTheFlashesRunning()
    {
        var r = new Rig();
        r.Items[1].Note = "z";
        r.H.Render();

        r.Input.AnimationsEnabled = false;

        Assert.False(r.Input.IsAnimating);
        Assert.Empty(r.Flashes(r.H.Render(), NoteX));
    }

    // ── Rows that move ──

    [Fact]
    public void TheFlash_FollowsTheItem_WhenTheChangeReSortsTheRow()
    {
        var r = new Rig();
        r.H.Source.SetSort(r.H.Column("Price"), KumikoSortDirection.Ascending); // rows run by price: T00 first
        r.H.Render();
        Assert.Equal("T00", r.H.Render().Texts.Where(t => t.Text.StartsWith('T') && t.Rect.Y < r.RowTop(1)).Single().Text);

        r.Items[0].Price = 1000; // the row with the lowest price now has the highest

        var ctx = r.H.Render();
        var flash = Assert.Single(r.Flashes(ctx, PriceX));
        Assert.Equal(r.RowTop(7), flash.Rect.Y, 2); // the last of eight rows
        Assert.Equal("T00", ctx.Texts.Single(t => Math.Abs(t.Rect.Y - r.RowTop(7)) < 20 && t.Text.StartsWith('T')).Text);
    }

    [Fact]
    public void TheFlash_Stays_WhenTheRowsScroll()
    {
        var r = new Rig(rows: 30);
        r.Items[5].Note = "z";
        r.H.Render();

        r.H.Scroll.OffsetY = 36;
        var flash = Assert.Single(r.Flashes(r.H.Render(), NoteX));

        Assert.Equal(r.RowTop(5), flash.Rect.Y, 2);
    }

    [Fact]
    public void ChangesInsideABatch_FlashToo()
    {
        var r = new Rig();

        r.H.Source.BeginUpdate();
        r.Items[1].Note = "a";
        r.Items[2].Note = "b";
        r.H.Source.EndUpdate();

        Assert.Equal(2, r.Flashes(r.H.Render(), NoteX).Count);
    }

    [Fact]
    public void AFlashingCellInTheFrozenPanes_Flashes()
    {
        var r = new Rig(configure: g => g.H.Column("Name").FreezeMode = ColumnFreezeMode.Left);
        r.H.Column("Note").ValueFlash = KumikoValueFlashMode.Changed;
        r.H.Source.Columns.Single(c => c.PropertyName == "Name").ValueFlash = KumikoValueFlashMode.Changed;
        r.H.Render();

        r.Items[1].Raise(nameof(Tick.Name));
        r.Items[1].Note = "z";

        Assert.Single(r.Flashes(r.H.Render(), NoteX));
    }

    // ── The clock ──

    [Fact]
    public void AtMost256FlashesRun_TheOldestGoFirst()
    {
        var r = new Rig(rows: 300, priceMode: KumikoValueFlashMode.None, noteMode: KumikoValueFlashMode.None);
        var clock = r.Input.Animations;
        var column = r.H.Column("Note");

        for (int i = 0; i < 300; i++) clock.StartFlash(r.Items[i], column, 0, 600);

        Assert.Equal(InteractionAnimations.FlashCapacity, clock.FlashCount);
        Assert.False(clock.TryGetFlash(r.Items[0], column, out _, out _));
        Assert.False(clock.TryGetFlash(r.Items[43], column, out _, out _));
        Assert.True(clock.TryGetFlash(r.Items[44], column, out _, out _));
        Assert.True(clock.TryGetFlash(r.Items[299], column, out _, out _));
    }

    [Fact]
    public void TheSourcesQueue_HoldsAtMost256_AndDropsTheOldest()
    {
        // 300 visible-cell changes before a frame: possible when a viewport shows many cells and a feed updates them all
        var tall = RenderHarness.Create(rows: 1, width: 600, height: 400 * 40);
        var items = Enumerable.Range(0, 300).Select(i => new Tick { Name = $"T{i}", Note = "n" }).ToList();
        tall.Source.SetColumns(new[] { new KumikoColumn { Header = "Note", PropertyName = "Note", Width = 150, ValueFlash = KumikoValueFlashMode.Changed } });
        tall.Source.SetItems(items);
        var input = new KumikoInputController { AnimationsEnabled = true };
        tall.Renderer.InputController = input;
        tall.Render();

        foreach (var item in items) item.Note = "x";
        tall.Render();

        Assert.Equal(InteractionAnimations.FlashCapacity, input.Animations.FlashCount);
        Assert.False(input.Animations.TryGetFlash(items[0], tall.Source.Columns[0], out _, out _));
        Assert.True(input.Animations.TryGetFlash(items[299], tall.Source.Columns[0], out _, out _));
    }

    [Fact]
    public void FlashColorsOfEveryTheme_AreTranslucentOrVisible()
    {
        foreach (var style in new[] { new KumikoStyle(), KumikoTheme.CreateDark(), KumikoTheme.CreateHighContrast() })
        {
            Assert.True(style.ValueFlashColor.A > 0);
            Assert.True(style.ValueFlashUpColor.A > 0);
            Assert.True(style.ValueFlashDownColor.A > 0);
            Assert.Equal(TimeSpan.FromMilliseconds(600), style.ValueFlashDuration);
        }
        Assert.NotEqual(new KumikoStyle().ValueFlashUpColor, KumikoTheme.CreateDark().ValueFlashUpColor);
    }

    [Fact]
    public void AColumn_DefaultsToNoFlash()
    {
        Assert.Equal(KumikoValueFlashMode.None, new KumikoColumn().ValueFlash);
    }
}
