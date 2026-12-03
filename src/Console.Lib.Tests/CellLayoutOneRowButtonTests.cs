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
            .ShouldAllBe(bg => bg == Theme.Palette.Accent, "the pressed pin is filled across its cells, as the ring no longer covers them");
        Cells(buffer, pinAt).ShouldContain('♦', "the pressed pin shows its filled glyph");
    }

    [Fact]
    public void UnderTheEmojiStyleThePinAndOpenInPageAreTheirEmoji()
    {
        var (tree, pin, all) = Header(pinned: false);
        var (buffer, arranged) = Paint(tree, CellIconStyle.Emoji);

        var pinAt = arranged.Single(a => ReferenceEquals(a.Node, pin)).Bounds;
        var allAt = arranged.Single(a => ReferenceEquals(a.Node, all)).Bounds;
        Cells(buffer, pinAt).ShouldContain("\U0001F4CC", Case.Sensitive, "the pin is the pushpin emoji, two cells wide");
        Cells(buffer, allAt).ShouldContain("↗️", Case.Sensitive, "open in page is the north-east arrow in its emoji form");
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
}
