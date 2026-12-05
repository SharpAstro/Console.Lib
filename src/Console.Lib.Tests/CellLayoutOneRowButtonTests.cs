using System.Collections.Immutable;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// DIR.Lib's icon toggle on a character grid when its bar gives it one row. The toggle is a bordered square of the theme's
/// button height (28 units, one row under <see cref="CellMeasureContext.PixelAuthored"/>), and its glyph is drawn in its whole
/// rect, so the ring's top line used to be drawn over the glyph: pilot's For you header showed two empty arcs (2026-12-03).
/// A content leaf too short for its ring now draws no ring and keeps its fill, and a host may ask for the emoji spelling
/// (<see cref="CellIconStyle.Emoji"/>). Fakes only: an in-memory buffer.
/// </summary>
public class CellLayoutOneRowButtonTests
{
    private const int Width = 40;
    private const int Rows = 6;

    private static readonly UiTheme Theme = new()
    {
        Palette = new UiPalette
        {
            ContentBg = new(18, 18, 20, 255), PanelBg = new(28, 29, 32, 255), HeaderBg = new(40, 42, 46, 255),
            Separator = new(64, 66, 72, 255), BodyText = new(220, 222, 226, 255), DimText = new(150, 154, 162, 255),
            Accent = new(90, 160, 255, 255), Selection = new(50, 80, 130, 255), HeaderText = new(235, 237, 240, 255),
            SelectionText = new(255, 255, 255, 255), Info = new(90, 160, 255, 255), Warn = new(240, 190, 60, 255),
            Error = new(230, 80, 80, 255),
        },
        // pilot's: ButtonHeight is its header buttons' 28 units.
        Metrics = new UiMetrics(12f, 6f, 28f, 24f, 28f),
    };

    private static readonly string Box = "╭╮╰╯┌┐└┘─│";

    /// <summary>The For you header as pilot declares it: a title, the pin toggle and the open-in-page action.</summary>
    private static (Layout.Node Tree, Layout.Node Pin, Layout.Node All) Header(bool pinned)
    {
        var pin = Layout.Builder.IconToggle(Layout.IconKind.Pin, pinned, _ => { }, Theme, words: "Pin the bar");
        var all = Layout.Builder.IconAction(Layout.IconKind.OpenInPage, () => { }, Theme, words: "Open the page");
        var header = Layout.Builder.HStack(Layout.Builder.Text("For you", 12f).WStar(), pin, all)
            .WithGap(6f).CrossCenter().Pad(6f, 2f).WStar();
        var tree = Layout.Builder.VStack(header, Layout.Builder.Text("body", 12f).HStar()).Bg(Theme.Palette.PanelBg);
        return (tree, pin, all);
    }

    private static (CellBuffer Buffer, ImmutableArray<Layout.ArrangedNode<int>> Arranged) Paint(Layout.Node tree, CellIconStyle icons)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.PixelAuthored);
        CellLayout.Paint(new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor, icons), arranged);
        return (buffer, arranged);
    }

    private static string RowText(CellBuffer buffer, int row) =>
        string.Concat(Enumerable.Range(0, Width).Select(c => buffer.BackAt(c, row).Glyph));

    private static string Cells(CellBuffer buffer, Rect<int> at) =>
        string.Concat(Enumerable.Range(at.X, at.Width).Select(c => buffer.BackAt(c, at.Y).Glyph));

    [Fact]
    public void AnIconButtonOnOneRowDrawsItsGlyphAndNoRing()
    {
        var (tree, pin, all) = Header(pinned: false);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);

        var pinAt = arranged.Single(a => ReferenceEquals(a.Node, pin)).Bounds;
        var allAt = arranged.Single(a => ReferenceEquals(a.Node, all)).Bounds;
        pinAt.Height.ShouldBe(1, "a 28-unit button is one row in a pixel-authored tree");
        var row = RowText(buffer, pinAt.Y);

        Cells(buffer, pinAt).ShouldContain('◊', $"the pin's glyph is drawn, row: '{row}'");
        Cells(buffer, allAt).ShouldContain('→', $"open in page's glyph is drawn, row: '{row}'");
        row.Where(c => Box.Contains(c)).ShouldBeEmpty($"no ring line is drawn over the header row: '{row}'");
    }

    [Fact]
    public void APressedToggleOnOneRowKeepsItsFill()
    {
        var (tree, pin, _) = Header(pinned: true);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);

        var pinAt = arranged.Single(a => ReferenceEquals(a.Node, pin)).Bounds;
        Enumerable.Range(pinAt.X, pinAt.Width)
            .Select(c => buffer.BackAt(c, pinAt.Y).Style.Background)
            .ShouldAllBe(bg => bg == Theme.Palette.Accent, "the pressed pin is filled across its cells");
        Cells(buffer, pinAt).ShouldContain('♦', "the pressed pin shows its filled glyph");
    }

    // The unpressed pin is the only form with a ring and a hover fill (IconToggle adds Border and BgHover together), so it is
    // the one that pins the claim: a ring-less leaf keeps its hover fill. Without the change the ring's glyph is on the row.
    [Fact]
    public void AHoveredBorderedToggleOnOneRowKeepsItsHoverFillAndDrawsNoRing()
    {
        var (tree, pin, _) = Header(pinned: false);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.PixelAuthored);
        var pinAt = arranged.Single(a => ReferenceEquals(a.Node, pin)).Bounds;

        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var surface = new CellInputSurface(new WindowUiSettings()) { Pointer = (pinAt.X + 0.5f, pinAt.Y + 0.5f) };
        CellLayout.Paint(new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor), arranged, surface);

        Enumerable.Range(pinAt.X, pinAt.Width)
            .Select(c => buffer.BackAt(c, pinAt.Y).Style.Background)
            .ShouldAllBe(bg => bg == Theme.Palette.Selection, "the hovered pin is filled with the hover colour across its cells");
        RowText(buffer, pinAt.Y).Where(c => Box.Contains(c)).ShouldBeEmpty("the ring is not drawn over the glyph");
        Cells(buffer, pinAt).ShouldContain('◊');
    }

    private static string TwoRowTopRing(TextAlign vAlign)
    {
        var leaf = Layout.Builder.Text("Go", 12f, new RGBAColor32(255, 255, 255, 255), TextAlign.Near, vAlign)
            .WFixed(48f).HFixed(32f).BorderTop(new RGBAColor32(200, 200, 200, 255));
        var tree = new Layout.Node.Stack([leaf]);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);
        var at = arranged.Single(a => ReferenceEquals(a.Node, leaf)).Bounds;
        at.Height.ShouldBe(2, "32 units are two rows in a pixel-authored tree");
        return RowText(buffer, at.Y) + "|" + RowText(buffer, at.Y + 1);
    }

    // The content row is placed by alignment in the whole rect, so a Top-only ring covers it when it lands on the top line.
    [Fact]
    public void ATopRingOnATwoRowCenteredLeafIsDroppedAsItWouldCoverTheText()
    {
        var rows = TwoRowTopRing(TextAlign.Center).Split('|');
        rows[0].ShouldContain("Go", customMessage: $"the text is on the top line: '{rows[0]}'");
        rows[0].Where(c => Box.Contains(c)).ShouldBeEmpty("no ring over the text");
    }

    [Fact]
    public void ATopRingOnATwoRowFarAlignedLeafKeepsItsRingAboveTheText()
    {
        var rows = TwoRowTopRing(TextAlign.Far).Split('|');
        rows[0].ShouldContain('─', $"the ring is on the top line: '{rows[0]}'");
        rows[1].ShouldContain("Go", customMessage: $"the text is on the free row: '{rows[1]}'");
    }

    // An icon whose rect straddles the viewport's right edge has one visible column: an emoji would be cut to half a surrogate.
    [Fact]
    public void AnEmojiIconWithOneVisibleColumnKeepsItsPlainGlyph()
    {
        var tree = Layout.Builder.HStack(
            Layout.Builder.Text("", 12f).WFixed(32f).HFixed(16f),
            Layout.Builder.Icon(Layout.IconKind.Pin, 16f).WFixed(16f).HFixed(16f));
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.PixelAuthored);
        var icon = arranged.Single(a => a.Node is Layout.Node.Leaf { Content: Layout.Content.Icon }).Bounds;
        icon.Width.ShouldBe(2);

        var narrow = icon.X + 1;
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(narrow, Rows);
        CellLayout.Paint(new CellBufferViewport(buffer, narrow, Rows, ColorMode.TrueColor, CellIconStyle.Emoji), arranged);

        buffer.BackAt(icon.X, icon.Y).Glyph.ShouldBe('◊', "one visible column has no room for half an emoji");
    }

    [Fact]
    public void UnderTheEmojiStyleThePinAndOpenInPageAreTheirEmoji()
    {
        var (tree, pin, all) = Header(pinned: false);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Emoji);

        var pinAt = arranged.Single(a => ReferenceEquals(a.Node, pin)).Bounds;
        var allAt = arranged.Single(a => ReferenceEquals(a.Node, all)).Bounds;
        Cells(buffer, pinAt).ShouldContain("\U0001F4CC", Case.Sensitive, "the pin is the pushpin emoji, two cells wide");
        Cells(buffer, allAt).ShouldContain("\u2197\uFE0F", Case.Sensitive, "open in page is the north-east arrow in its emoji form");
    }

    [Fact]
    public void TheEmojiStyleLeavesAKindWithNoEmojiPlain()
    {
        var tree = new Layout.Node.Stack([Layout.Builder.Icon(Layout.IconKind.Warning, 16f).WFixed(16f).HFixed(16f)]);
        var (buffer, _) = Paint(tree, CellIconStyle.Emoji);

        RowText(buffer, 0).ShouldContain('!', "a severity keeps the glyph that takes the palette's ink");
    }

    [Fact]
    public void AnIconTooNarrowForAnEmojiKeepsItsPlainGlyph()
    {
        var tree = new Layout.Node.Stack([Layout.Builder.Icon(Layout.IconKind.Pin, 8f).WFixed(8f).HFixed(16f)]);
        var (buffer, _) = Paint(tree, CellIconStyle.Emoji);

        buffer.BackAt(0, 0).Glyph.ShouldBe('◊', "one column has no room for half an emoji");
    }

    [Fact]
    public void AnIconButtonGivenThreeRowsKeepsItsRing()
    {
        var button = Layout.Builder.IconAction(Layout.IconKind.OpenInPage, () => { }, Theme, words: "Open the page").HFixed(48f);
        var tree = new Layout.Node.Stack([button]);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);

        var at = arranged.Single(a => ReferenceEquals(a.Node, button)).Bounds;
        at.Height.ShouldBe(3);
        buffer.BackAt(at.X, at.Y).Glyph.ShouldBe('╭', "a ring with a row inside it is drawn as before");
        Cells(buffer, new Rect<int>(at.X, at.Y + 1, at.Width, 1)).ShouldContain('→');
    }

    // DrawText is handed the scroll-clipped rect: a 3-row centred leaf with a top and bottom ring whose bottom row is cut off
    // draws its text on the top line, so the ring is dropped rather than drawn over it.
    [Fact]
    public void AScrollCuttingTheBottomRowOfARingedCenteredLeafStillDropsTheRingOverTheText()
    {
        var leaf = Layout.Builder.Text("Go", 12f, new RGBAColor32(255, 255, 255, 255), TextAlign.Near, TextAlign.Center)
            .WFixed(48f).HFixed(48f).BorderTop(new RGBAColor32(200, 200, 200, 255)).BorderBottom(new RGBAColor32(200, 200, 200, 255));
        var scroll = new ListScrollController { Mode = ScrollBarMode.None };
        var tree = Layout.Builder.VStack(Layout.Builder.VStack(leaf).WithScroll(scroll).H(Layout.Sizing.Fixed(32f)).WStar());
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);

        var at = arranged.Single(a => ReferenceEquals(a.Node, leaf)).Bounds;
        at.Height.ShouldBe(3);
        var top = RowText(buffer, at.Y);
        top.ShouldContain("Go", customMessage: $"the text is on the top line: '{top}'");
        top.Where(c => Box.Contains(c)).ShouldBeEmpty("no ring over the text");
    }

    // The one case where 5.44 removes a ring 5.43 drew: a 3-row Near-aligned leaf with a top and bottom ring puts the text
    // on the top line, so the whole ring goes, the bottom line included.
    [Fact]
    public void ATopAndBottomRingOnAThreeRowNearAlignedLeafLosesItsWholeRing()
    {
        var leaf = Layout.Builder.Text("Go", 12f, new RGBAColor32(255, 255, 255, 255), TextAlign.Near, TextAlign.Near)
            .WFixed(48f).HFixed(48f).BorderTop(new RGBAColor32(200, 200, 200, 255)).BorderBottom(new RGBAColor32(200, 200, 200, 255));
        var tree = new Layout.Node.Stack([leaf]);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);

        var at = arranged.Single(a => ReferenceEquals(a.Node, leaf)).Bounds;
        at.Height.ShouldBe(3);
        var top = RowText(buffer, at.Y);
        top.ShouldContain("Go", customMessage: $"the text is on the top line: '{top}'");
        for (var r = 0; r < 3; r++)
        {
            RowText(buffer, at.Y + r).Where(c => Box.Contains(c)).ShouldBeEmpty($"no ring glyph on row {r}");
        }
    }

    // DIR.Lib's Button is a bordered HStack. On one row the engine (11.118, on a cell grid) gives the ring's rows back to its
    // children and marks the button BorderDropped, so the label has the row and no ring is drawn: the leaf rule's outcome.
    [Fact]
    public void AStandardButtonOnOneRowDrawsItsLabelAndNoRing()
    {
        var button = Layout.Builder.Button("Save", Layout.ButtonKind.Standard, () => { }, Theme).HFixed(28f);
        var tree = new Layout.Node.Stack([button]);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);
        var at = arranged.Single(a => ReferenceEquals(a.Node, button));

        at.Bounds.Height.ShouldBe(1);
        at.BorderDropped.ShouldBeTrue();
        var row = RowText(buffer, at.Bounds.Y);
        row.ShouldContain("Save", customMessage: $"the label has the row: '{row}'");
        row.Where(c => Box.Contains(c)).ShouldBeEmpty($"no ring glyph on the row: '{row}'");
    }

    // A button given the rows for its ring keeps it: the give-back is only for rows that cannot hold one.
    [Fact]
    public void AStandardButtonOnThreeRowsKeepsItsRingAroundItsLabel()
    {
        var button = Layout.Builder.Button("Save", Layout.ButtonKind.Standard, () => { }, Theme).HFixed(48f);
        var tree = new Layout.Node.Stack([button]);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Plain);
        var at = arranged.Single(a => ReferenceEquals(a.Node, button));

        at.Bounds.Height.ShouldBe(3);
        at.BorderDropped.ShouldBeFalse();
        RowText(buffer, at.Bounds.Y).ShouldContain('╭');
        RowText(buffer, at.Bounds.Y + 1).ShouldContain("Save");
        RowText(buffer, at.Bounds.Y + 2).ShouldContain('╰');
    }
}
