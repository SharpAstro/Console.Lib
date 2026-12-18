using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class CellMeterTests
{
    private static readonly RGBAColor32 FillC = new(0x30, 0xa0, 0x50, 0xff);
    private static readonly RGBAColor32 TrackC = new(0x20, 0x20, 0x30, 0xff);
    private static readonly RGBAColor32 MarkC = new(0xff, 0xff, 0xff, 0xff);

    private static readonly VtStyle Fill = new(FillC, TrackC);
    private static readonly VtStyle Track = new(TrackC, TrackC);
    private static readonly VtStyle Marker = new(MarkC, TrackC);

    private static (CellBuffer Buffer, CellBufferViewport Viewport) Make(int width, int height = 1, ColorMode mode = ColorMode.TrueColor)
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, height);
        return (buffer, new CellBufferViewport(buffer, width, height, mode));
    }

    private static CellBuffer Paint(int width, double fraction, double? marker = null, ColorMode mode = ColorMode.TrueColor)
    {
        var (buffer, viewport) = Make(width, 1, mode);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, width, 1), fraction, marker, Fill, Track, Marker);
        return buffer;
    }

    private static void ShouldBeFull(CellBuffer b, int x, int row = 0)
    {
        var c = b.BackAt(x, row);
        c.Glyph.ShouldBe('█', $"cell {x}");
        c.Style.Foreground.ShouldBe(FillC);
        c.Style.Background.ShouldBe(TrackC);
    }

    private static void ShouldBeTrack(CellBuffer b, int x)
    {
        var c = b.BackAt(x, 0);
        c.Glyph.ShouldBe(' ', $"cell {x}");
        c.Style.Background.ShouldBe(TrackC);
    }

    [Fact]
    public void Zero_IsAllTrack()
    {
        var b = Paint(10, 0);
        for (var x = 0; x < 10; x++) ShouldBeTrack(b, x);
    }

    [Fact]
    public void One_IsAllFullBlocks()
    {
        var b = Paint(10, 1);
        for (var x = 0; x < 10; x++) ShouldBeFull(b, x);
    }

    [Fact]
    public void MidCell_ChoosesTheEighthBlock()
    {
        // 0.33 of 56 cells = 18.48 cells = 147.84 -> 148 eighths: 18 whole cells then 4/8.
        var b = Paint(56, 0.33);
        for (var x = 0; x < 18; x++) ShouldBeFull(b, x);
        var edge = b.BackAt(18, 0);
        edge.Glyph.ShouldBe('▌');
        edge.Style.Foreground.ShouldBe(FillC);
        edge.Style.Background.ShouldBe(TrackC);
        for (var x = 19; x < 56; x++) ShouldBeTrack(b, x);
    }

    [Theory]
    [InlineData(1, '▏')]
    [InlineData(4, '▌')]
    [InlineData(7, '▉')]
    public void EveryEighthPicksItsGlyph(int eighths, char glyph)
    {
        var b = Paint(4, eighths / 32.0);
        b.BackAt(0, 0).Glyph.ShouldBe(glyph);
    }

    [Fact]
    public void BlockGlyphs_Helper()
    {
        BlockGlyphs.LeftEighths(0).ShouldBe(' ');
        BlockGlyphs.LeftEighths(8).ShouldBe('█');
        BlockGlyphs.LeftEighths(1).ShouldBe('▏');
    }

    [Fact]
    public void MarkerAtZero_IsTheFirstCell_OnTrack()
    {
        var b = Paint(10, 0, 0.0);
        var c = b.BackAt(0, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(TrackC);
        c.Style.Foreground.ShouldBe(MarkC);
        ShouldBeTrack(b, 1);
    }

    [Fact]
    public void MarkerContrast_IsJudgedOnTheColoursSgr16Shows()
    {
        // Written, 0x70 grey clears 3:1 on the track (3.3); shown, it is bright black (0x55) on black (2.8), so it swaps.
        var grey = new RGBAColor32(0x70, 0x70, 0x70, 0xff);
        var (buffer, viewport) = Make(10, 1, ColorMode.Sgr16);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), 0, 0.0, new VtStyle(SgrColor.Green.ToRgba(), TrackC), Track, new VtStyle(grey, TrackC));
        var c = buffer.BackAt(0, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Foreground.ShouldBe(SgrColor.Green.ToRgba());
        c.Style.Background.ShouldBe(SgrColor.Black.ToRgba());
    }

    [Fact]
    public void MarkerAtOne_IsTheLastCell_OnFill()
    {
        var b = Paint(10, 1, 1.0);
        var c = b.BackAt(9, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(FillC);
        c.Style.Foreground.ShouldBe(MarkC);
        ShouldBeFull(b, 8);
    }

    [Fact]
    public void MarkerOnTheFill_ReplacesThatCellAndHasFillBackground()
    {
        // fill 0.55 of 20 = 11 cells; marker at 0.3 -> cell 6, inside the fill.
        var b = Paint(20, 0.55, 0.3);
        var c = b.BackAt(6, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(FillC);
        ShouldBeFull(b, 5);
        ShouldBeFull(b, 7);
    }

    [Fact]
    public void MarkerOnTheTrack_HasTrackBackground()
    {
        var b = Paint(20, 0.2, 0.8);
        var c = b.BackAt(16, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(TrackC);
        c.Style.Foreground.ShouldBe(MarkC);
    }

    [Fact]
    public void MarkerSharingTheEdgeCell_UnderSgr16_UsesTheHalfRule()
    {
        // Sgr16 keeps the half rule (a mix is none of the 16 slots); TrueColor mixes, see CellMeterEdgeMixTests.
        var fill = SgrColorExtensions.NearestSgrColor(FillC).ToRgba();
        var track = SgrColorExtensions.NearestSgrColor(TrackC).ToRgba();
        // 4 cells, 0.375 -> 12 eighths: 1 whole cell + 4/8 in cell 1; marker in cell 1: half covered -> fill bg.
        var c = Paint(4, 0.375, 0.3, ColorMode.Sgr16).BackAt(1, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(fill);
        // 0.34375 -> 11 eighths: 3/8 covered -> track bg.
        Paint(4, 0.34375, 0.3, ColorMode.Sgr16).BackAt(1, 0).Style.Background.ShouldBe(track);
    }

    [Fact]
    public void MarkerSharingTheEdgeCell_UnderTrueColor_TakesTheMix()
    {
        Paint(4, 0.375, 0.3).BackAt(1, 0).Style.Background.ShouldBe(RGBAColor32.Mix(TrackC, FillC, 0.5f));
        Paint(4, 0.34375, 0.3).BackAt(1, 0).Style.Background.ShouldBe(RGBAColor32.Mix(TrackC, FillC, 3 / 8f));
    }

    [Fact]
    public void NoMarker_ShowsNoHeavyBar()
    {
        var b = Paint(10, 0.5, null);
        for (var x = 0; x < 10; x++) b.BackAt(x, 0).Glyph.ShouldNotBe('┃');
    }

    [Fact]
    public void MarkerColourTooCloseToTheFill_FallsBackToTheTrackColour()
    {
        var near = new VtStyle(new RGBAColor32(0x32, 0xa2, 0x52, 0xff), TrackC);
        var (buffer, viewport) = Make(10);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), 1.0, 0.5, Fill, Track, near);
        var c = buffer.BackAt(5, 0);
        c.Style.Background.ShouldBe(FillC);
        c.Style.Foreground.ShouldBe(TrackC);
    }

    [Fact]
    public void MarkerColourTooCloseToTheTrack_FallsBackToTheFillColour()
    {
        var near = new VtStyle(new RGBAColor32(0x22, 0x22, 0x32, 0xff), TrackC);
        var (buffer, viewport) = Make(10);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), 0.0, 0.5, Fill, Track, near);
        var c = buffer.BackAt(5, 0);
        c.Style.Background.ShouldBe(TrackC);
        c.Style.Foreground.ShouldBe(FillC);
    }

    [Fact]
    public void WidthOne_ShowsTheEighthGlyph()
    {
        Paint(1, 0.5).BackAt(0, 0).Glyph.ShouldBe('▌');
        Paint(1, 1).BackAt(0, 0).Glyph.ShouldBe('█');
    }

    [Fact]
    public void WidthOne_MarkerStaysInTheOnlyCell()
    {
        Paint(1, 0.5, 1.0).BackAt(0, 0).Glyph.ShouldBe('┃');
    }

    [Fact]
    public void WidthZero_PaintsNothing()
    {
        var (buffer, viewport) = Make(5);
        CellMeter.Paint(viewport, new Rect<int>(2, 0, 0, 1), 1.0, 0.5, Fill, Track, Marker);
        for (var x = 0; x < 5; x++) buffer.BackAt(x, 0).Glyph.ShouldBe(Cell.Blank.Glyph);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void FractionsBelowZeroAndNaN_ReadAsZero(double f)
    {
        var b = Paint(6, f);
        for (var x = 0; x < 6; x++) ShouldBeTrack(b, x);
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(double.PositiveInfinity)]
    public void FractionsAboveOne_ReadAsOne(double f)
    {
        var b = Paint(6, f);
        for (var x = 0; x < 6; x++) ShouldBeFull(b, x);
    }

    [Fact]
    public void MarkerFractionsOutsideRange_Clamp()
    {
        Paint(6, 0, -3.0).BackAt(0, 0).Glyph.ShouldBe('┃');
        Paint(6, 0, 9.0).BackAt(5, 0).Glyph.ShouldBe('┃');
        Paint(6, 0, double.NaN).BackAt(0, 0).Glyph.ShouldBe('┃');
    }

    [Fact]
    public void Sgr16_KeepsGlyphsAndMarkerFallback()
    {
        var f = new VtStyle(SgrColor.Green, SgrColor.Black);
        var t = new VtStyle(SgrColor.Black, SgrColor.Black);
        var m = new VtStyle(SgrColor.BrightWhite, SgrColor.Black);
        var (buffer, viewport) = Make(10, 1, ColorMode.Sgr16);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), 0.5, 0.2, f, t, m);
        buffer.BackAt(0, 0).Glyph.ShouldBe('█');
        buffer.BackAt(0, 0).Style.Foreground.ShouldBe(SgrColor.Green.ToRgba());
        var c = buffer.BackAt(2, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(SgrColor.Green.ToRgba());
        buffer.BackAt(9, 0).Glyph.ShouldBe(' ');
    }

    [Fact]
    public void NoColour_StillShowsTheBarByGlyph()
    {
        var b = Paint(10, 0.5, null, ColorMode.None);
        b.BackAt(0, 0).Glyph.ShouldBe('█');
        b.BackAt(4, 0).Glyph.ShouldBe('█');
        b.BackAt(5, 0).Glyph.ShouldBe(' ');
    }

    [Fact]
    public void EveryRowOfTheRectIsPainted_AndTheViewportClips()
    {
        var (buffer, viewport) = Make(6, 2);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 5), 1.0, null, Fill, Track, Marker);
        for (var y = 0; y < 2; y++)
            for (var x = 0; x < 6; x++)
                ShouldBeFull(buffer, x, y);
    }

    [Fact]
    public void AKeyedFillLeaf_IsPaintedThroughDrawFill()
    {
        var tree = new Layout.Node.Stack([Layout.Builder.Fill(1f, 1f, key: "usage").WStar().HStar()]);
        var (buffer, viewport) = Make(20, 1);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 20, 1), new CellMeasureContext());
        var seen = 0;
        CellLayout.Paint(viewport, arranged, (fill, rect) =>
        {
            if (fill.Key == "usage")
            {
                seen++;
                CellMeter.Paint(viewport, rect, 0.5, 0.9, Fill, Track, Marker);
            }
        });
        seen.ShouldBe(1);
        buffer.BackAt(0, 0).Glyph.ShouldBe('█');
        buffer.BackAt(9, 0).Glyph.ShouldBe('█');
        buffer.BackAt(10, 0).Glyph.ShouldBe(' ');
        buffer.BackAt(18, 0).Glyph.ShouldBe('┃');
    }

    [Fact]
    public void TheWidgetRender_PaintsItsWholeViewport()
    {
        var (buffer, viewport) = Make(8, 2);
        new CellMeter(viewport).Fraction(0.5).Marker(0.0).Fill(Fill).Track(Track).MarkerStyle(Marker).Render();
        for (var y = 0; y < 2; y++)
        {
            var first = buffer.BackAt(0, y);
            first.Glyph.ShouldBe('┃');
            first.Style.Background.ShouldBe(FillC);
            buffer.BackAt(3, y).Glyph.ShouldBe('█');
            buffer.BackAt(4, y).Glyph.ShouldBe(' ');
        }
    }
}
