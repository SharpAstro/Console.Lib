using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// The cell half of <see cref="Layout.Content.Icon"/>. DIR.Lib pins the pixel half by asserting the
/// rectangles it constructs; a character grid cannot draw those, so the same node becomes a glyph here.
/// Together these two files are the whole reason an icon names its MEANING rather than its drawing.
/// </summary>
public class CellLayoutIconTests
{
    /// <summary>
    /// The glyphs are deliberately drawn from the ranges a terminal font is relied on to carry (block
    /// elements, mathematical operators) -- the same well every border and tree marker here draws from. Spelt
    /// as escapes on both sides so this pins the codepoint, not whatever a copy-paste preserved.
    /// </summary>
    [Theory]
    [InlineData(Layout.IconKind.Grid, '\u259E')]
    [InlineData(Layout.IconKind.List, '\u2261')]
    [InlineData(Layout.IconKind.Auto, 'A')]
    [InlineData(Layout.IconKind.CaretUp, '\u25B2')]
    [InlineData(Layout.IconKind.CaretDown, '\u25BC')]
    // The horizontal pair and the I-beam in characters all five terminal faces carry (#103).
    [InlineData(Layout.IconKind.CaretLeft, '\u25C4')]
    [InlineData(Layout.IconKind.CaretRight, '\u25BA')]
    [InlineData(Layout.IconKind.IBeam, 'I')]
    [InlineData(Layout.IconKind.Plus, '+')]
    [InlineData(Layout.IconKind.Minus, '\u2212')]
    [InlineData(Layout.IconKind.ThemeLight, '\u25CB')]
    [InlineData(Layout.IconKind.ThemeSystem, '\u25D0')]
    [InlineData(Layout.IconKind.ThemeDark, '\u25CF')]
    // DIR.Lib 11.88 and 11.89's kinds, each a character all five terminal faces carry.
    [InlineData(Layout.IconKind.Info, 'i')]
    [InlineData(Layout.IconKind.Warning, '!')]
    [InlineData(Layout.IconKind.Error, '\u203C')]
    [InlineData(Layout.IconKind.Success, '\u2713')]
    [InlineData(Layout.IconKind.Close, '\u00D7')]
    [InlineData(Layout.IconKind.Pin, '\u25CA')]
    [InlineData(Layout.IconKind.PinFilled, '\u2666')]
    [InlineData(Layout.IconKind.OpenInPage, '\u2192')]
    [InlineData(Layout.IconKind.CompareSideBySide, '\u2551')]
    [InlineData(Layout.IconKind.CompareOverlay, '\u2592')]
    [InlineData(Layout.IconKind.CompareSlider, '\u2194')]
    [InlineData(Layout.IconKind.CompareChanges, '\u2260')]
    // DIR.Lib 11.115's fifteen kinds.
    [InlineData(Layout.IconKind.Desktop, '\u25AC')]
    [InlineData(Layout.IconKind.Laptop, '\u2584')]
    [InlineData(Layout.IconKind.Tablet, '\u25A0')]
    [InlineData(Layout.IconKind.Phone, '\u2590')]
    [InlineData(Layout.IconKind.Terminal, '\u00BB')]
    [InlineData(Layout.IconKind.Rotate, '\u21A8')]
    [InlineData(Layout.IconKind.Refresh, '\u2248')]
    [InlineData(Layout.IconKind.Pointer, '\u00A4')]
    [InlineData(Layout.IconKind.Copy, '\u00B6')]
    [InlineData(Layout.IconKind.Help, '\u00BF')]
    [InlineData(Layout.IconKind.Link, '\u221E')]
    [InlineData(Layout.IconKind.OpenInWindow, '\u2557')]
    [InlineData(Layout.IconKind.Log, '\u2550')]
    [InlineData(Layout.IconKind.Canvas, '\u253C')]
    [InlineData(Layout.IconKind.Night, '\u25D8')]
    public void AnIconBecomesItsGlyph_CentredInTheArrangedRect(Layout.IconKind kind, char expected)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        buffer.Resize(5, 1);
        var viewport = new CellBufferViewport(buffer, 5, 1);

        // One cell wide is the real case (a toolbar button), but arrange it across five so the centring is
        // observable: the glyph lands in the middle column, not at the near edge like a text run would.
        var tree = new Layout.Node.Stack([Layout.Builder.Icon(kind, 1f).WStar().HStar().RowH(1)]);
        CellLayout.Paint(viewport, Layout.Engine.Arrange(
            tree, new Rect<int>(0, 0, 5, 1), CellMeasureContext.CellAuthored));

        buffer.BackAt(2, 0).Glyph.ShouldBe(expected);
        buffer.BackAt(2, 0).Kind.ShouldBe(CellKind.Text);
    }

    /// <summary>
    /// EVERY kind has a glyph -- the assertion the theory above cannot make, because a theory only covers the
    /// rows someone remembered to write.
    /// <para>
    /// This is not hypothetical. <see cref="Layout.IconKind.CaretUp"/> and <see cref="Layout.IconKind.CaretDown"/>
    /// were added upstream and went unmapped here for four minor versions, rendering as the <c>?</c>
    /// placeholder on every terminal. Nothing failed: the fallback exists precisely so a forgotten kind
    /// degrades instead of throwing, which also makes it silent. Enumerating the enum is what turns "the
    /// next person remembers" into something the build says out loud, and the cost of a new kind -- a
    /// drawing there, a glyph here -- is the deal the icon vocabulary is documented as making.
    /// </para>
    /// </summary>
    [Fact]
    public void EveryIconKindHasAGlyph_SoNoneFallsBackToThePlaceholder()
    {
        var unmapped = Enum.GetValues<Layout.IconKind>()
            .Where(kind => GlyphOf(kind) == '?')
            .ToArray();

        unmapped.ShouldBeEmpty($"these kinds have no cell glyph: {string.Join(", ", unmapped)}");
    }

    /// <summary>The four device marks differ, and so do the pairs the pixel drawings keep apart.</summary>
    [Fact]
    public void TheDeviceFourAndTheNamedPairsPaintDifferentGlyphs()
    {
        new[] { Layout.IconKind.Desktop, Layout.IconKind.Laptop, Layout.IconKind.Tablet, Layout.IconKind.Phone }
            .Select(GlyphOf).Distinct().Count().ShouldBe(4);
        GlyphOf(Layout.IconKind.Refresh).ShouldNotBe(GlyphOf(Layout.IconKind.Rotate));
        GlyphOf(Layout.IconKind.OpenInWindow).ShouldNotBe(GlyphOf(Layout.IconKind.OpenInPage));
        GlyphOf(Layout.IconKind.Night).ShouldNotBe(GlyphOf(Layout.IconKind.ThemeDark));
        GlyphOf(Layout.IconKind.InPlay).ShouldNotBe(GlyphOf(Layout.IconKind.Pointer));
        GlyphOf(Layout.IconKind.InPlay).ShouldNotBe(GlyphOf(Layout.IconKind.CaretRight));
        GlyphOf(Layout.IconKind.Pointer).ShouldNotBe(GlyphOf(Layout.IconKind.CaretRight));
        GlyphOf(Layout.IconKind.Everything).ShouldNotBe(GlyphOf(Layout.IconKind.List));
    }

    /// <summary>Paints one icon into a 3x1 grid and reads back the glyph it became.</summary>
    private static char GlyphOf(Layout.IconKind kind)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        buffer.Resize(3, 1);
        var viewport = new CellBufferViewport(buffer, 3, 1);

        var tree = new Layout.Node.Stack([Layout.Builder.Icon(kind, 1f).WStar().HStar().RowH(1)]);
        CellLayout.Paint(viewport, Layout.Engine.Arrange(
            tree, new Rect<int>(0, 0, 3, 1), CellMeasureContext.CellAuthored));

        return buffer.BackAt(1, 0).Glyph;
    }

    /// <summary>
    /// An icon states its ink like any other run, so it cannot inherit whatever SGR the previous write left
    /// behind -- the failure mode a cell buffer exists to make observable, since a glyph drawn in its own
    /// background is present in the dump and invisible on screen.
    /// </summary>
    [Fact]
    public void AnIconStatesItsOwnInk()
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        buffer.Resize(3, 1);
        var viewport = new CellBufferViewport(buffer, 3, 1);

        var ink = new RGBAColor32(0xff, 0x40, 0x40, 0xff);
        var tree = new Layout.Node.Stack(
            [Layout.Builder.Icon(Layout.IconKind.Grid, 1f, ink).WStar().HStar().RowH(1)]);
        CellLayout.Paint(viewport, Layout.Engine.Arrange(
            tree, new Rect<int>(0, 0, 3, 1), CellMeasureContext.CellAuthored));

        var cell = buffer.BackAt(1, 0);
        cell.Glyph.ShouldBe('\u259E');
        cell.Style.Foreground.Alpha.ShouldBe((byte)0xff, "the ink was asked for, so it is stated");
        cell.Style.Foreground.ShouldNotBe(cell.Style.Background);
    }
}
