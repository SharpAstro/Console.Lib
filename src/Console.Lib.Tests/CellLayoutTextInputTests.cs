using System.Collections.Immutable;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// <see cref="Layout.Content.TextInput"/> painted onto a character grid.
/// <para>
/// The leaf is shared with the pixel painter, which is the whole point: a field becomes ONE declaration that
/// both surfaces can draw, the way <c>HomeBoardLayout</c> already made a rig card one tree. What this pins is
/// the part that cannot be shared -- the three places a terminal has to answer differently from a GPU, each
/// of which is a decision rather than a limitation:
/// </para>
/// <list type="number">
/// <item>the fill IS the field, because a one-row box cannot also carry a border;</item>
/// <item>the caret is the terminal's REAL one, because a painted block can be neither thin nor blinking;</item>
/// <item>an over-long value SCROLLS, because an ellipsis in an editable field hides the text being edited.</item>
/// </list>
/// <para>
/// Together they are what let the TUI's hand-rolled caret arithmetic be retired rather than reimplemented:
/// the old site row computed a caret column by hand out of label lengths and separators, which is exactly the
/// arithmetic the arranged rect already knows.
/// </para>
/// </summary>
public class CellLayoutTextInputTests
{
    /// <summary>
    /// The window's one focus owner. DIR.Lib 10.0 made <c>TextInputState.Activate</c> internal, so "this
    /// field has the keyboard" is said the way a host says it -- and one owner per test class rather than
    /// one per call, because two owners is the bug the type exists to prevent and a test should not model
    /// the shape it is meant to rule out.
    /// </summary>
    private readonly TextInputFocus _focus = new();

    private TextInputState Focused(TextInputState state)
    {
        _focus.Focus(state);
        return state;
    }

    /// <summary>
    /// Paints into a real <see cref="CellBuffer"/> (so per-cell pens are assertable) AND records the caret
    /// requests, which are the field's other output and go nowhere near the cell grid.
    /// </summary>
    private sealed class CaretRecordingViewport(CellBuffer buffer, int width, int height) : ITerminalViewport
    {
        public (int Column, int Row) Offset => (0, 0);
        public (int Width, int Height) Size => (width, height);
        public TermCell CellSize => new(10, 20);
        public ColorMode ColorMode => Console.Lib.ColorMode.TrueColor;

        public (int Column, int Row, CaretStyle Style)? Caret { get; private set; }
        public bool CaretHidden { get; private set; }

        public void SetCursorPosition(int left, int top) => buffer.MoveTo(left, top);
        public void Write(string text) => buffer.Write(text);
        public void WriteLine(string? text = null) { }
        public void Flush() { }
        public Stream OutputStream => Stream.Null;
        public void SetCaret(int column, int row, CaretStyle style) => Caret = (column, row, style);
        public void HideCaret() => CaretHidden = true;
    }

    private static readonly TextInputColors Palette = new();

    private static (CellBuffer Buffer, CaretRecordingViewport Viewport) Paint(
        TextInputState state, int width, int height = 1)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(width, height);
        var viewport = new CaretRecordingViewport(buffer, width, height);

        var tree = Layout.Builder.VStack(Layout.Builder.TextInput(state, 1f).RowH(height).WStar());
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, width, height), CellMeasureContext.CellAuthored);
        CellLayout.Paint(viewport, arranged);

        return (buffer, viewport);
    }

    /// <summary>One field under a disabled reason, its own or its row's, over <paramref name="panel"/> when there is one.</summary>
    private static (CellBuffer Buffer, CaretRecordingViewport Viewport) PaintDisabled(TextInputState state, bool byItsRow, RGBAColor32? panel)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(8, 1);
        var viewport = new CaretRecordingViewport(buffer, 8, 1);
        var field = Layout.Builder.TextInput(state, 1f).RowH(1).WStar();
        var row = byItsRow
            ? Layout.Builder.HStack(field).RowH(1).WStar().Disabled("no")
            : Layout.Builder.HStack(field.Disabled("no")).RowH(1).WStar();
        var tree = Layout.Builder.VStack(row);
        CellLayout.Paint(viewport,
            Layout.Engine.Arrange(panel is { } fill ? tree.Bg(fill) : tree, new Rect<int>(0, 0, 8, 1), CellMeasureContext.CellAuthored));
        return (buffer, viewport);
    }

    private static string RowText(CellBuffer buffer, int width, int row = 0)
    {
        var chars = new char[width];
        for (var i = 0; i < width; i++)
        {
            chars[i] = buffer.BackAt(i, row).Glyph;
        }

        return new string(chars);
    }

    // ---- What is shown ----

    [Fact]
    public void AnEmptyUnfocusedField_ShowsItsPlaceholder()
    {
        var (buffer, _) = Paint(new TextInputState { Placeholder = "Lat" }, width: 8);

        RowText(buffer, 8).ShouldBe("Lat     ");
    }

    /// <summary>
    /// A focused empty field shows a bare caret, not the placeholder. A placeholder sitting under a live
    /// caret reads as text the user can edit, which makes the first keystroke look like a replace that went
    /// wrong. The pixel renderer already made this call; the cell painter has to make the same one, or the
    /// same field says different things on the two surfaces.
    /// </summary>
    [Fact]
    public void AFocusedEmptyField_ShowsNoPlaceholder()
    {
        var state = new TextInputState { Placeholder = "Lat" };
        Focused(state);

        var (buffer, viewport) = Paint(state, width: 8);

        RowText(buffer, 8).ShouldBe("        ");
        viewport.Caret!.Value.Column.ShouldBe(0);
    }

    [Fact]
    public void AFieldWithText_ShowsTheTextRatherThanThePlaceholder()
    {
        var state = new TextInputState { Placeholder = "Lat", Text = "-33.8" };

        var (buffer, _) = Paint(state, width: 8);

        RowText(buffer, 8).ShouldBe("-33.8   ");
    }

    /// <summary>
    /// A value or a placeholder can be filled in from elsewhere. What it holds is drawn and not acted on, selected or not,
    /// and the caret stands where it is counted.
    /// </summary>
    [Fact]
    public void AValueOrAPlaceholder_IsDrawnAndNotActedOn()
    {
        const string words = "a\e[31mb\u009bc";
        RowText(Paint(new TextInputState { Placeholder = words }, width: 12).Buffer, 12).ShouldBe("a [31mb c   ");

        var state = new TextInputState { Text = words };
        Focused(state);
        state.SelectionAnchor = 0;
        state.CursorPos = words.Length;
        var (buffer, viewport) = Paint(state, width: 12);

        RowText(buffer, 12).ShouldBe("a [31mb c   ");
        Enumerable.Range(0, words.Length).Select(x => buffer.BackAt(x, 0).Style).Distinct().ShouldHaveSingleItem();
        viewport.Caret!.Value.Column.ShouldBe(words.Length);
    }

    // ---- The caret ----

    [Fact]
    public void AFocusedField_PutsTheTerminalCaretAtTheCursor()
    {
        var state = new TextInputState { Text = "abcdef" };
        Focused(state);
        state.CursorPos = 2;

        var (_, viewport) = Paint(state, width: 12);

        viewport.Caret.ShouldBe((2, 0, CaretStyle.BlinkingBar));
    }

    [Fact]
    public void AnUnfocusedField_AsksForNoCaret()
    {
        var (_, viewport) = Paint(new TextInputState { Text = "abc" }, width: 12);

        viewport.Caret.ShouldBeNull();
    }

    /// <summary>
    /// A caret sits BETWEEN characters, so a caret at the end of a value exactly filling the field needs a
    /// cell of its own past the last glyph. Without that the window is simply the last N characters and the
    /// caret lands one cell outside the field, on whatever the neighbour painted there.
    /// </summary>
    [Fact]
    public void ACaretAtTheEndOfAFullField_GetsItsOwnCell()
    {
        var state = new TextInputState { Text = "0123456789" };   // exactly the field width
        Focused(state);
        state.CursorPos = state.Text.Length;

        var (buffer, viewport) = Paint(state, width: 10);

        viewport.Caret!.Value.Column.ShouldBe(9, "the caret must stay inside the field");
        RowText(buffer, 10).ShouldBe("123456789 ", "so the value scrolls by one to make room for it");
    }

    // ---- Scrolling, not ellipsizing ----

    /// <summary>
    /// The behaviour that separates a field from a label. A label ellipsizes because the middle of a name is
    /// the part it can afford to lose; a field cannot, because the "…" would sit exactly where the text being
    /// edited belongs and the caret would have no real cell to land on.
    /// </summary>
    [Fact]
    public void AnOverlongValue_ScrollsToTheCaretInsteadOfEllipsizing()
    {
        var state = new TextInputState { Text = "0123456789ABCDEF" };
        Focused(state);
        state.CursorPos = state.Text.Length;

        var (buffer, viewport) = Paint(state, width: 10);

        var row = RowText(buffer, 10);
        row.ShouldNotContain("…", Case.Sensitive, "an ellipsis would hide the text being edited");
        row.ShouldBe("789ABCDEF ");
        viewport.Caret!.Value.Column.ShouldBe(9);
    }

    /// <summary>
    /// Scrolling follows the caret in both directions: moving back to the start must bring the head of the
    /// value back into view, not leave the window parked at the tail.
    /// </summary>
    [Fact]
    public void MovingTheCaretBack_ScrollsTheWindowBackToTheHead()
    {
        var state = new TextInputState { Text = "0123456789ABCDEF" };
        Focused(state);
        state.CursorPos = 0;

        var (buffer, viewport) = Paint(state, width: 10);

        RowText(buffer, 10).ShouldBe("0123456789");
        viewport.Caret!.Value.Column.ShouldBe(0);
    }

    // ---- Focus and selection, carried by colour alone ----

    /// <summary>
    /// A terminal cannot spare a row and a column for the 1px border the pixel renderer draws, so focus is
    /// carried by the background. If the two states resolved to the same colour a TUI user would have no way
    /// at all to tell which field has the keyboard.
    /// </summary>
    [Fact]
    public void FocusIsVisibleWithoutABorder_ThroughTheBackgroundAlone()
    {
        var focused = new TextInputState { Text = "abc" };
        Focused(focused);

        var (idleBuffer, _) = Paint(new TextInputState { Text = "abc" }, width: 8);
        var (focusedBuffer, _) = Paint(focused, width: 8);

        idleBuffer.BackAt(0, 0).Style.Background.ShouldBe(Palette.Background);
        focusedBuffer.BackAt(0, 0).Style.Background.ShouldBe(Palette.BackgroundActive);
        Palette.BackgroundActive.ShouldNotBe(Palette.Background,
            "if these were equal the assertions above would pass while saying nothing");
    }

    /// <summary>
    /// Compares the colour a cell RECORDS, which is necessarily opaque: a terminal cell does not composite,
    /// so the default translucent selection (alpha 180, meant to blend over the field behind it) lands as its
    /// plain RGB. Asserting the whole struct would be asserting that a terminal can do alpha.
    /// </summary>
    private static void ShouldBeSameHue(RGBAColor32 actual, RGBAColor32 expected, string because)
    {
        (actual.Red, actual.Green, actual.Blue)
            .ShouldBe((expected.Red, expected.Green, expected.Blue), because);
    }

    [Fact]
    public void ASelection_RestatesTheBackgroundOfExactlyTheSelectedCells()
    {
        var state = new TextInputState { Text = "abcdef" };
        Focused(state);
        state.SelectionAnchor = 1;
        state.CursorPos = 4;

        var (buffer, _) = Paint(state, width: 8);

        ShouldBeSameHue(buffer.BackAt(0, 0).Style.Background, Palette.BackgroundActive, "'a' is outside the selection");
        ShouldBeSameHue(buffer.BackAt(1, 0).Style.Background, Palette.Selection, "'b' opens the selection");
        ShouldBeSameHue(buffer.BackAt(3, 0).Style.Background, Palette.Selection, "'d' closes it");
        ShouldBeSameHue(buffer.BackAt(4, 0).Style.Background, Palette.BackgroundActive, "the range is half-open");
        RowText(buffer, 8).ShouldBe("abcdef  ", "highlighting must not disturb the glyphs");
    }

    /// <summary>
    /// A per-field palette overrides the shared static, the same escape hatch the pixel renderer takes for a
    /// field inlaid somewhere too small for the default scheme.
    /// </summary>
    [Fact]
    public void APerFieldPalette_OverridesTheSharedOne()
    {
        var mine = new TextInputColors { Background = new RGBAColor32(0x10, 0x20, 0x30, 0xff) };
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(8, 1);
        var viewport = new CaretRecordingViewport(buffer, 8, 1);

        var tree = Layout.Builder.VStack(
            Layout.Builder.TextInput(new TextInputState { Text = "x" }, 1f, colors: mine).RowH(1).WStar());
        CellLayout.Paint(viewport,
            Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 8, 1), CellMeasureContext.CellAuthored));

        buffer.BackAt(0, 0).Style.Background.ShouldBe(mine.Background);
    }

    // ---- Inside a disabled node (DIR.Lib 14.7) ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADisabledField_IsDimmedAndDrawnAtRest(bool byItsRow)
    {
        // Disabled while it has the keyboard and a selection: this frame still finds it focused, and must not draw it so.
        var state = Focused(new TextInputState { Text = "abcdef" });
        state.SelectionAnchor = 1;
        state.CursorPos = 4;
        var panel = new RGBAColor32(20, 20, 20, 255);

        var (buffer, viewport) = PaintDisabled(state, byItsRow, panel);

        var dimmed = Palette.DisabledOver(panel);
        for (var column = 0; column < 8; column++)
        {
            buffer.BackAt(column, 0).Style.Background.ShouldBe(dimmed.Background, $"column {column}: no focused fill and no selection");
        }

        buffer.BackAt(0, 0).Style.Foreground.ShouldBe(dimmed.Text);
        RowText(buffer, 8).ShouldBe("abcdef  ");
        viewport.Caret.ShouldBeNull();
    }

    [Fact]
    public void ADisabledField_OverTheTerminalsOwnBackground_KeepsItsFill()
    {
        // Nothing is painted beneath it, so what is there is the terminal's own colour, which is not known: half way to black would
        // be a guess that a light terminal gets wrong.
        var (buffer, _) = PaintDisabled(new TextInputState { Text = "abc" }, byItsRow: true, panel: null);

        buffer.BackAt(0, 0).Style.Background.ShouldBe(Palette.Background);
        buffer.BackAt(0, 0).Style.Foreground.ShouldBe(Palette.DisabledOver(Palette.Background).Text);
    }

    [Fact]
    public void ADisabledField_IsNoFieldToTheReadersOfTheTree()
    {
        TextInputState on = new(), off = new();
        var clicked = 0;
        var tree = Layout.Builder.VStack(
            Layout.Builder.TextInput(on, 1f).RowH(1).WStar(),
            Layout.Builder.HStack(
                Layout.Builder.TextInput(off, 1f).WFixed(4).HFixed(1),
                Layout.Builder.Text("go", 1f).WFixed(4).HFixed(1).Clickable(new HitResult.ButtonHit("go"), _ => clicked++)).RowH(1).WStar().Disabled("no"));
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 8, 2), CellMeasureContext.CellAuthored);

        CellLayout.TextInputs(arranged).ShouldBe([on]);
        CellLayout.HitTest(arranged, 1, 0).ShouldBeOfType<HitResult.TextInputHit>().Input.ShouldBeSameAs(on);
        CellLayout.HitTest(arranged, 1, 1).ShouldBeOfType<HitResult.ChromeHit>();
        CellLayout.HitTest(arranged, 5, 1).ShouldBe(new HitResult.ButtonHit("go"));
        clicked.ShouldBe(0, "the button is found there, and its click does not run");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APressOnADisabledField_RunsNoClickOfTheRowBehindIt(bool byAnInnerContainer)
    {
        var clicked = 0;
        var field = Layout.Builder.TextInput(new TextInputState(), 1f).WStar().HFixed(1);
        var inner = byAnInnerContainer ? Layout.Builder.HStack(field).WStar().HFixed(1).Disabled("no") : field.Disabled("no");
        var tree = Layout.Builder.HStack(inner).RowH(1).WStar()
            .Clickable(new HitResult.ButtonHit("row"), _ => clicked++);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 8, 1), CellMeasureContext.CellAuthored);

        CellLayout.HitTest(arranged, 3, 0).ShouldBeOfType<HitResult.ChromeHit>();
        clicked.ShouldBe(0, "the field swallows the press");
    }

    [Theory]
    [InlineData(1)] // the label beside the field
    [InlineData(10)] // the container's own room, past both of them
    public void APressElsewhereInADisabledContainer_RunsNoClickOfTheRowBehindIt(int column)
    {
        var clicked = 0;
        var inner = Layout.Builder.HStack(
            Layout.Builder.Text("name", 1f).WFixed(4).HFixed(1),
            Layout.Builder.TextInput(new TextInputState(), 1f).WFixed(4).HFixed(1)).WFixed(12).HFixed(1).Disabled("no");
        var tree = Layout.Builder.HStack(inner).RowH(1).WStar()
            .Clickable(new HitResult.ButtonHit("row"), _ => clicked++);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 16, 1), CellMeasureContext.CellAuthored);

        CellLayout.HitTest(arranged, column, 0).ShouldBeOfType<HitResult.ChromeHit>();
        clicked.ShouldBe(0, "the disabled container swallows the press");

        CellLayout.HitTest(arranged, 14, 0).ShouldBe(new HitResult.ButtonHit("row"));
        clicked.ShouldBe(1, "beside the container the row is pressed as ever");
    }

    [Fact]
    public void WhatAScrollHasScrolledOutOfView_TakesNoPressFromWhatIsThere()
    {
        var back = 0;
        var inList = 0;
        var scroll = new ListScrollController { Mode = ScrollBarMode.None };
        Layout.Node Item(string name) => Layout.Builder.Text(name, 1f).RowH(1).WStar()
            .Clickable(new HitResult.ButtonHit(name), _ => inList++);
        var tree = Layout.Builder.VStack(
            Layout.Builder.Text("back", 1f).RowH(1).WStar().Clickable(new HitResult.ButtonHit("back"), _ => back++),
            Layout.Builder.VStack(
                Item("one"),
                Layout.Builder.VStack(Layout.Builder.Text("group", 1f).RowH(1).WStar()).RowH(1).WStar().Disabled("no"),
                Item("two"),
                Item("three")).WithScroll(scroll).H(Layout.Sizing.Fixed(2)).WStar());
        var bounds = new Rect<int>(0, 0, 8, 3);
        Layout.Engine.Arrange(tree, bounds, CellMeasureContext.CellAuthored); // tells the controller how much there is
        scroll.AtomOffset = 2;
        var arranged = Layout.Engine.Arrange(tree, bounds, CellMeasureContext.CellAuthored);
        arranged.ShouldContain(n => n.Node.IsDisabled && n.Bounds.Y == 0, "the scrolled-out group lies over the header");

        CellLayout.HitTest(arranged, 1, 0).ShouldBe(new HitResult.ButtonHit("back"));
        back.ShouldBe(1);
        CellLayout.HitTest(arranged, 1, 1).ShouldBe(new HitResult.ButtonHit("two"));
        inList.ShouldBe(1, "inside the viewport the list is pressed as ever");
    }

    // ---- Hit testing ----

    /// <summary>
    /// The arranged rect IS the hit region on this surface too, so a click focuses the field with no
    /// per-field wiring -- the cell counterpart of the pixel painter's auto-registration.
    /// </summary>
    [Fact]
    public void ClickingAField_HitsIt()
    {
        var state = new TextInputState { Text = "abc" };
        var tree = Layout.Builder.VStack(Layout.Builder.TextInput(state, 1f).RowH(1).WStar());
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 8, 1), CellMeasureContext.CellAuthored);

        CellLayout.HitTest(arranged, 3, 0).ShouldBeOfType<HitResult.TextInputHit>().Input.ShouldBeSameAs(state);
    }

    /// <summary>
    /// The dump names the focused field, because "which box has the keyboard" is the question a text-input
    /// bug starts from and it is otherwise invisible in a text dump.
    /// </summary>
    [Fact]
    public void TheLayoutDump_NamesTheFocusedField()
    {
        var idle = new TextInputState { Text = "idle" };
        var busy = new TextInputState { Text = "busy" };
        Focused(busy);

        var tree = Layout.Builder.VStack(
            Layout.Builder.TextInput(idle, 1f).RowH(1).WStar(),
            Layout.Builder.TextInput(busy, 1f).RowH(1).WStar());

        var dump = CellLayout.Describe(
            Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 12, 2), CellMeasureContext.CellAuthored));

        dump.ShouldContain("TextInput(\"idle\")");
        dump.ShouldContain("TextInput(\"busy\", active)");
    }
}
