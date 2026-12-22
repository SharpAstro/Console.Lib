using System.Collections.Immutable;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// A cell-painted <see cref="Layout.Node"/> tree is routed by DIR.Lib's <see cref="InputRouter"/> with no
/// hand-written routing: the tree is arranged in cells, painted with <see cref="CellLayout"/> into a
/// <see cref="CellBuffer"/> plus the <see cref="CellInputSurface"/>, and the router reads what the paint
/// declared. Fakes only: no console, no clock.
/// </summary>
public class CellInputRouterTests
{
    private sealed class Host
    {
        private readonly CellBuffer _buffer = new() { ColorMode = ColorMode.TrueColor };
        private readonly CellBufferViewport _viewport;

        public Host(int width = 40, int height = 10)
        {
            Width = width;
            Height = height;
            _buffer.Resize(width, height);
            _viewport = new CellBufferViewport(_buffer, width, height);
            Surface = new CellInputSurface(new WindowUiSettings());
            Router = CellInputRouter.Create(Surface, new BackgroundTaskTracker(), () => { }, evt =>
            {
                Fallback.Add(evt);
                return false;
            });
        }

        public int Width { get; }

        public int Height { get; }

        public CellInputSurface Surface { get; }

        public InputRouter Router { get; }

        public CellBuffer Buffer => _buffer;

        public List<InputEvent> Fallback { get; } = [];

        public TextInputFocus Focus => Surface.Ui.Focus;

        /// <summary>One frame: arrange in cells, paint the cells and declare to the surface.</summary>
        public void Frame(Layout.Node tree)
        {
            var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Height), CellMeasureContext.CellAuthored);
            CellLayout.Paint(_viewport, arranged, Surface);
        }

        public bool Press(int column, int row)
            => Router.Handle(new InputEvent.MouseDown(column, row, MouseButton.Left, InputModifier.None, 1));

        public bool Key(InputKey key, InputModifier mods = InputModifier.None)
            => Router.Handle(new InputEvent.KeyDown(key, mods));

        /// <summary>What a terminal host does for a printable key: the KeyDown, then its text as a TextInput.</summary>
        public void Typed(InputKey key, string text)
        {
            Key(key);
            Router.Handle(new InputEvent.TextInput(text));
        }
    }

    private static Layout.Node Field(TextInputState state)
        => Layout.Builder.TextInput(state, 1f).RowH(1).WStar();

    // Console.Lib #52: the surface answers for the frame it declared, here as in HitTest and GetRegisteredTextInputs.
    [Fact]
    public void CaretIndexAtAnswersOnlyForTheFrameTheFieldWasDeclaredIn()
    {
        var host = new Host();
        var field = new TextInputState { Text = "abcdef", CursorPos = 0 };
        host.Frame(Layout.Builder.VStack(Field(field)));
        var hit = new HitResult.TextInputHit(field, default);
        host.Surface.CaretIndexAt(hit, 2f).ShouldBe(2, "column 2 of a field that starts at column 0");

        // The window has moved on to a frame this surface has not declared: where the field was is no answer.
        host.Surface.Ui.FrameId++;

        host.Surface.CaretIndexAt(hit, 2f).ShouldBe(field.Text.Length);
    }

    [Fact]
    public void ACtrlShortcutFiresWhileAFieldIsFocused_AndABareKeyIsTypedIntoIt()
    {
        var host = new Host();
        var field = new TextInputState { Text = "ab", CursorPos = 2 };
        var fired = 0;
        var tree = Layout.Builder.VStack(
            Field(field),
            Layout.Builder.Text("one", 1f).RowH(1).WStar()
                .Clickable(new HitResult.ButtonHit("one"), _ => fired++)
                .WithShortcut(InputKey.D1, InputModifier.Ctrl));
        host.Frame(tree);
        host.Focus.Focus(field);
        host.Frame(tree);

        host.Key(InputKey.D1, InputModifier.Ctrl).ShouldBeTrue();
        fired.ShouldBe(1);
        field.Text.ShouldBe("ab");

        host.Typed(InputKey.D1, "1");
        field.Text.ShouldBe("ab1");
        fired.ShouldBe(1);
    }

    [Fact]
    public void AClickOnAFieldFocusesIt()
    {
        var host = new Host();
        var first = new TextInputState { Text = "first" };
        var second = new TextInputState { Text = "second" };
        host.Frame(Layout.Builder.VStack(Field(first), Field(second)));

        host.Press(3, 1).ShouldBeTrue();

        host.Focus.Current.ShouldBeSameAs(second);
    }

    // A field under a DisabledReason, its own or its row's (DIR.Lib 14.7): no field to the router, as on the pixel surface.
    private static Layout.Node DisabledField(TextInputState state, bool byItsRow)
        => byItsRow
            ? Layout.Builder.HStack(Field(state)).RowH(1).WStar().Disabled("not while a run is on")
            : Field(state).Disabled("not while a run is on");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFieldInADisabledNodeTakesNoPressAndNoTab(bool byItsRow)
    {
        var host = new Host();
        TextInputState first = new(), off = new() { Text = "42" }, last = new();
        host.Frame(Layout.Builder.VStack(Field(first), DisabledField(off, byItsRow), Field(last)));

        host.Press(3, 1).ShouldBeTrue();
        host.Focus.Current.ShouldBeNull();
        host.Fallback.ShouldBeEmpty("a press on it is swallowed, never the page's behind it");

        host.Press(3, 0);
        host.Focus.Current.ShouldBeSameAs(first, "premise: an enabled field takes the press");
        host.Key(InputKey.Tab);
        host.Focus.Current.ShouldBeSameAs(last);
        host.Key(InputKey.Tab);
        host.Focus.Current.ShouldBeSameAs(first);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFieldDisabledWhileItHadTheKeyboardGivesItUp(bool byItsRow)
    {
        var host = new Host();
        var field = new TextInputState { Text = "1", CursorPos = 1 };
        host.Frame(Layout.Builder.VStack(Field(field)));
        host.Press(3, 0);
        host.Typed(InputKey.D2, "2");
        field.Text.ShouldBe("12", "premise: it is being typed in");

        host.Frame(Layout.Builder.VStack(DisabledField(field, byItsRow)));
        host.Router.AfterPaint();

        host.Focus.Current.ShouldBeNull();
        host.Typed(InputKey.D3, "3");
        field.Text.ShouldBe("12");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFieldThatHadTheKeyboardAsItOpenedIsNotGivenItAgainOnceEnabled(bool byItsRow)
    {
        const string why = "not while a run is on";
        var host = new Host();
        var field = Layout.Builder.TextInput(new TextInputState(), 1f, focusOnOpen: true).RowH(1).WStar();
        var off = byItsRow ? Layout.Builder.HStack(field).RowH(1).WStar().Disabled(why) : field.Disabled(why);
        void Frame(Layout.Node row)
        {
            host.Frame(Layout.Builder.VStack(row));
            host.Router.AfterPaint();
        }

        Frame(field);
        host.Focus.Current.ShouldNotBeNull("premise: it asked for the keyboard as it opened, and got it");
        host.Press(3, 5);
        host.Focus.Current.ShouldBeNull("premise: the reader left it");

        Frame(off);
        Frame(field);

        host.Focus.Current.ShouldBeNull("it never left the screen, so it has not opened again");
    }

    [Fact]
    public void AShortcutInsideADisabledPanelDoesNotFire()
    {
        var host = new Host();
        var ran = 0;
        var go = Layout.Builder.Text("go", 1f).RowH(1).WStar()
            .Clickable(new HitResult.ButtonHit("go"), _ => ran++).WithShortcut(InputKey.G, InputModifier.Ctrl);

        host.Frame(Layout.Builder.VStack(go).Disabled("not while a run is on"));
        host.Key(InputKey.G, InputModifier.Ctrl).ShouldBeFalse();
        ran.ShouldBe(0);

        host.Frame(Layout.Builder.VStack(Layout.Builder.Text("off", 1f).RowH(1).WStar().Disabled("not while a run is on"), go));
        host.Key(InputKey.G, InputModifier.Ctrl).ShouldBeTrue("the row above it is disabled, not this one");
        ran.ShouldBe(1);
    }

    [Fact]
    public void APixelCoordinateMousePressMappedThroughToCellInputEventFocusesTheField()
    {
        var host = new Host();
        var first = new TextInputState { Text = "first" };
        var second = new TextInputState { Text = "second" };
        host.Frame(Layout.Builder.VStack(Field(first), Field(second)));

        // A probed VirtualTerminal reports cell (3,1) as pixels: 3*10, 1*20 (plus offsets inside the cell).
        var evt = new ConsoleInputEvent(new MouseEvent(0, 3 * 10 + 4, 1 * 20 + 7, IsRelease: false), ConsoleKey.None, 0);
        var mapped = evt.ToCellInputEvent(new TermCell(10, 20));

        mapped.ShouldBeOfType<InputEvent.MouseDown>().X.ShouldBe(3f);
        host.Router.Handle(mapped.ShouldNotBeNull()).ShouldBeTrue();
        host.Focus.Current.ShouldBeSameAs(second);

        // An unprobed cell size leaves the coordinates alone: they are already cells.
        var raw = new ConsoleInputEvent(new MouseEvent(0, 3, 1, IsRelease: false), ConsoleKey.None, 0);
        raw.ToCellInputEvent(null).ShouldBeOfType<InputEvent.MouseDown>().Y.ShouldBe(1f);
    }

    [Fact]
    public void TabCyclesFieldsInPaintOrder()
    {
        var host = new Host();
        var a = new TextInputState();
        var b = new TextInputState();
        var c = new TextInputState();
        var tree = Layout.Builder.VStack(Field(a), Field(b), Field(c));
        host.Frame(tree);
        host.Focus.Focus(a);
        host.Frame(tree);

        host.Key(InputKey.Tab);
        host.Focus.Current.ShouldBeSameAs(b);
        host.Key(InputKey.Tab);
        host.Focus.Current.ShouldBeSameAs(c);
        host.Key(InputKey.Tab);
        host.Focus.Current.ShouldBeSameAs(a);
    }

    [Fact]
    public void DownDownEnterWalksAListAndActivatesTheRow()
    {
        var host = new Host();
        var activated = new List<int>();
        var rows = new Layout.Node[3];
        for (var i = 0; i < rows.Length; i++)
        {
            var index = i;
            rows[i] = Layout.Builder.Text($"row {i}", 1f).RowH(1).WStar()
                .Clickable(new HitResult.ListItemHit("rows", index))
                .Activatable(_ => activated.Add(index));
        }

        host.Surface.ListCursor.Open("rows", 0);
        host.Frame(Layout.Builder.VStack(rows));

        host.Key(InputKey.Down).ShouldBeTrue();
        host.Key(InputKey.Down).ShouldBeTrue();
        host.Surface.ListCursor.Index.ShouldBe(2);

        host.Key(InputKey.Enter).ShouldBeTrue();
        activated.ShouldBe([2]);
    }

    private static (Layout.Node Tree, ListScrollController Scroll, List<int> Activated) ScrolledList(int rowCount, int viewportRows)
    {
        var activated = new List<int>();
        var scroll = new ListScrollController { Mode = ScrollBarMode.None };
        var rows = new Layout.Node[rowCount];
        for (var i = 0; i < rows.Length; i++)
        {
            var index = i;
            rows[i] = Layout.Builder.Text($"row {i}", 1f).RowH(1).WStar()
                .Clickable(new HitResult.ListItemHit("rows", index))
                .Activatable(_ => activated.Add(index));
        }

        // Inside a parent stack so the fixed height is honoured: a root fills the whole frame.
        var tree = Layout.Builder.VStack(
            Layout.Builder.VStack(rows).WithScroll(scroll).H(Layout.Sizing.Fixed(viewportRows)).WStar());
        return (tree, scroll, activated);
    }

    // Console.Lib #52: what a Scroll clips is not painted, asserted on the cells themselves.
    [Fact]
    public void RowsAScrollClipsAreNotPaintedIntoTheCells()
    {
        var host = new Host();
        var (tree, _, _) = ScrolledList(5, 3);

        host.Frame(tree);

        for (var row = 0; row < 3; row++)
        {
            host.Buffer.BackAt(0, row).Glyph.ShouldBe('r', $"row {row} is inside the three row viewport");
            host.Buffer.BackAt(4, row).Glyph.ShouldBe((char)('0' + row));
        }

        for (var row = 3; row < host.Height; row++)
        {
            for (var x = 0; x < host.Width; x++)
            {
                host.Buffer.BackAt(x, row).Glyph.ShouldBe(' ', $"cell ({x}, {row}) is below the viewport: rows 3 and 4 are clipped");
            }
        }
    }

    // Console.Lib #52: a disabled group that a Scroll clips away still disables its rows for the keyboard.
    [Fact]
    public void EnterOnARowClippedUnderAClippedDisabledGroupDoesNotActivateIt()
    {
        var host = new Host();
        var activated = new List<int>();
        var scroll = new ListScrollController { Mode = ScrollBarMode.None };
        Layout.Node Row(int i) => Layout.Builder.Text($"row {i}", 1f).RowH(1).WStar()
            .Clickable(new HitResult.ListItemHit("rows", i))
            .Activatable(_ => activated.Add(i));
        var locked = Layout.Builder.VStack(Row(2), Row(3)) with { DisabledReason = "locked" };
        var tree = Layout.Builder.VStack(
            Layout.Builder.VStack(Row(0), Row(1), locked).WithScroll(scroll).H(Layout.Sizing.Fixed(2)).WStar());
        host.Surface.ListCursor.Open("rows", 2);
        host.Frame(tree);

        host.Key(InputKey.Enter);

        activated.ShouldBeEmpty("row 2 is under a disabled group, and the group being scrolled out of view does not enable it");
    }

    [Fact]
    public void DownPastTheViewportScrollsTheRowIntoTheNextFrame_AndEnterActivatesIt()
    {
        var host = new Host();
        var (tree, scroll, activated) = ScrolledList(5, 3);
        host.Surface.ListCursor.Open("rows", 0);
        host.Frame(tree);

        host.Surface.HitTest(2, 4).ShouldBeNull(); // row 4 is clipped: nothing registered below the viewport

        for (var i = 0; i < 4; i++)
        {
            host.Key(InputKey.Down).ShouldBeTrue();
        }

        host.Surface.ListCursor.Index.ShouldBe(4);
        scroll.Offset.ShouldBe(2f);

        host.Frame(tree);
        host.Surface.HitTest(2, 2).ShouldBeOfType<HitResult.ListItemHit>().Index.ShouldBe(4);

        host.Key(InputKey.Enter).ShouldBeTrue();
        activated.ShouldBe([4]);
    }

    [Fact]
    public void EnterOnARowRevealedButNotYetRepaintedStillActivatesIt()
    {
        var host = new Host();
        var (tree, _, activated) = ScrolledList(5, 3);
        host.Surface.ListCursor.Open("rows", 0);
        host.Frame(tree);

        for (var i = 0; i < 4; i++)
        {
            host.Key(InputKey.Down);
        }

        host.Key(InputKey.Enter).ShouldBeTrue();
        activated.ShouldBe([4]);
    }

    [Fact]
    public void TheWheelOverAScrolledViewportMovesItsOffset()
    {
        var host = new Host();
        var (tree, scroll, _) = ScrolledList(5, 3);
        host.Frame(tree);

        host.Router.Handle(new InputEvent.Scroll(-1f, 2f, 1f)).ShouldBeTrue();
        scroll.Offset.ShouldBe(2f);

        host.Frame(tree);
        host.Surface.HitTest(2, 0).ShouldBeOfType<HitResult.ListItemHit>().Index.ShouldBe(2);
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void NoButtonMotionLightsBgHoverAndRaisesTheTooltipAfterItsDelay_AndPointerLeftClearsBoth()
    {
        var clock = new FakeClock();
        var host = new Host();
        host.Router.Clock = clock;
        var hover = new RGBAColor32(0x30, 0x60, 0x90, 0xff);
        var tree = Layout.Builder.VStack(
            Layout.Builder.HStack(Layout.Builder.Text("row", 1f).RowH(1).WStar())
                .RowH(1).WStar().BgHover(hover).WithTooltip("tip"));
        host.Frame(tree);
        // The host viewport is Sgr16, so a pen is quantized: compare against the unlit cell, not the raw colour.
        var unlit = host.Buffer.BackAt(30, 0).Style.Background;

        host.Router.Handle(new InputEvent.MouseMove(30, 0, MouseButton.None, InputModifier.None));
        host.Router.Tooltip.ShouldBeNull();
        host.Surface.Pointer.ShouldNotBeNull();
        host.Frame(tree);
        host.Buffer.BackAt(30, 0).Style.Background.ShouldNotBe(unlit);

        clock.Now += host.Router.TooltipDelay + TimeSpan.FromMilliseconds(1);
        host.Router.Tooltip.ShouldNotBeNull().Text.ShouldBe("tip");

        host.Router.Handle(new InputEvent.PointerLeft());
        host.Router.Tooltip.ShouldBeNull();
        host.Buffer.Resize(host.Width, host.Height); // a real host starts each frame from a cleared buffer
        host.Frame(tree);
        host.Buffer.BackAt(30, 0).Style.Background.ShouldBe(unlit);
    }

    [Fact]
    public void AFocusOutReportMapsThroughToCellInputEventToPointerLeft()
    {
        var evt = new ConsoleInputEvent(null, ConsoleKey.None, 0) { PointerLeft = true };

        evt.ToCellInputEvent(new TermCell(10, 20)).ShouldBeOfType<InputEvent.PointerLeft>();
        evt.ToInputEvent.ShouldBeOfType<InputEvent.PointerLeft>();
    }
}
