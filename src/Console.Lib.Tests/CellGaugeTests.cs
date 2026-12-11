using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class CellGaugeTests
{
    private static readonly RGBAColor32 TrackC = new(0x40, 0x40, 0x50, 0xff);
    private static readonly RGBAColor32 CentreC = new(0xe0, 0xe0, 0xe0, 0xff);
    private static readonly RGBAColor32 NeedleC = new(0xff, 0x80, 0x20, 0xff);
    private static readonly RGBAColor32 Bg = new(0x10, 0x10, 0x18, 0xff);

    private static readonly VtStyle Track = new(TrackC, Bg);
    private static readonly VtStyle Centre = new(CentreC, Bg);
    private static readonly VtStyle Needle = new(NeedleC, Bg);

    private static (CellBuffer Buffer, CellBufferViewport Viewport) Make(int width, int height = 1)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(width, height);
        return (buffer, new CellBufferViewport(buffer, width, height, ColorMode.TrueColor));
    }

    private static CellBuffer Paint(int width, double value, CellGaugeGlyphs? glyphs = null)
    {
        var (buffer, viewport) = Make(width);
        CellGauge.Paint(viewport, new Rect<int>(0, 0, width, 1), value, Track, Centre, Needle, glyphs);
        return buffer;
    }

    private static void ShouldBe(CellBuffer b, int x, char glyph, RGBAColor32 fg)
    {
        var c = b.BackAt(x, 0);
        c.Glyph.ShouldBe(glyph, $"cell {x}");
        c.Style.Foreground.ShouldBe(fg, $"cell {x}");
        c.Style.Background.ShouldBe(Bg, $"cell {x}");
    }

    private static void ShouldBeTrackExcept(CellBuffer b, int width, int needle, int centre, char trackGlyph, char centreGlyph)
    {
        for (var x = 0; x < width; x++)
        {
            if (x == needle) continue;
            if (x == centre) ShouldBe(b, x, centreGlyph, CentreC);
            else ShouldBe(b, x, trackGlyph, TrackC);
        }
    }

    [Fact]
    public void Zero_NeedleReplacesTheCentreTick()
    {
        var b = Paint(21, 0);
        ShouldBe(b, 10, '█', NeedleC);
        ShouldBeTrackExcept(b, 21, 10, 10, '─', '┼');
    }

    [Theory]
    [InlineData(1.0, 20)]
    [InlineData(-1.0, 0)]
    [InlineData(1.7, 20)]
    [InlineData(-3.0, 0)]
    [InlineData(0.5, 15)]
    [InlineData(-0.5, 5)]
    public void Width21_NeedleAtTianWensCell(double value, int cell)
    {
        var b = Paint(21, value);
        ShouldBe(b, cell, '█', NeedleC);
        ShouldBeTrackExcept(b, 21, cell, 10, '─', '┼');
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(0.04)]
    [InlineData(-0.04)]
    public void NaNAndSmallValues_LandOnTheCentre(double value)
    {
        var b = Paint(21, value);
        ShouldBe(b, 10, '█', NeedleC);
        ShouldBeTrackExcept(b, 21, 10, 10, '─', '┼');
    }

    [Fact]
    public void EvenWidth_CentreIsTheRightOfTheMiddleTwo()
    {
        var b = Paint(20, 0);
        ShouldBe(b, 10, '█', NeedleC);
        ShouldBe(b, 9, '─', TrackC);
        var lo = Paint(20, -1);
        ShouldBe(lo, 0, '█', NeedleC);
        ShouldBe(lo, 10, '┼', CentreC);
        // +1 would be cell 20: clamped inside the bar.
        var hi = Paint(20, 1);
        ShouldBe(hi, 19, '█', NeedleC);
        ShouldBe(hi, 10, '┼', CentreC);
    }

    [Fact]
    public void Width1_IsJustTheNeedle()
    {
        foreach (var v in new[] { -1.0, 0, 1 })
        {
            ShouldBe(Paint(1, v), 0, '█', NeedleC);
        }
    }

    [Fact]
    public void Width0_PaintsNothing()
    {
        var (buffer, viewport) = Make(5);
        CellGauge.Paint(viewport, new Rect<int>(2, 0, 0, 1), 1.0, Track, Centre, Needle);
        for (var x = 0; x < 5; x++) buffer.BackAt(x, 0).Glyph.ShouldBe(' ');
    }

    [Fact]
    public void DefaultGlyphs_PaintLikeTheNewOnes()
    {
        var def = default(CellGaugeGlyphs);
        def.Track.ShouldBe('\u2500');
        def.Centre.ShouldBe('\u253C');
        def.Needle.ShouldBe('\u2588');
        def.ShouldBe(new CellGaugeGlyphs());
        var b = Paint(21, 0.5, def);
        ShouldBe(b, 15, '\u2588', NeedleC);
        ShouldBe(b, 10, '\u253C', CentreC);
    }

    [Theory]
    [InlineData(0.05, 10)]  // 0.5 notches: to even, 0 (TianWen's Math.Round(x / 30 * 10))
    [InlineData(0.15, 12)]  // 1.5 -> 2
    [InlineData(0.25, 12)]  // 2.5 -> 2
    [InlineData(0.35, 14)]  // 3.5 -> 4
    [InlineData(-0.25, 8)]  // -2.5 -> -2
    [InlineData(-0.35, 6)]  // -3.5 -> -4
    public void AMidpointValue_RoundsToEven_AsTianWensMathRoundDoes(double value, int needleCell)
    {
        var b = Paint(21, value);
        b.BackAt(needleCell, 0).Glyph.ShouldBe('\u2588');
        for (var x = 0; x < 21; x++)
        {
            if (b.BackAt(x, 0).Glyph == '\u2588') x.ShouldBe(needleCell);
        }
    }

    [Fact]
    public void AsciiGlyphs_PassedByTheCaller()
    {
        var b = Paint(21, 0.5, CellGaugeGlyphs.Ascii);
        ShouldBe(b, 15, '#', NeedleC);
        ShouldBe(b, 10, '|', CentreC);
        ShouldBe(b, 0, '-', TrackC);
    }

    [Fact]
    public void AKeyedFillLeaf_IsPaintedThroughDrawFill()
    {
        var tree = new Layout.Node.Stack([Layout.Builder.Fill(1f, 1f, key: "polar").WStar().HStar()]);
        var (buffer, viewport) = Make(21);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, 21, 1), new CellMeasureContext());
        var seen = 0;
        CellLayout.Paint(viewport, arranged, (fill, rect) =>
        {
            if (fill.Key == "polar")
            {
                seen++;
                CellGauge.Paint(viewport, rect, -0.5, Track, Centre, Needle);
            }
        });
        seen.ShouldBe(1);
        ShouldBe(buffer, 5, '█', NeedleC);
        ShouldBe(buffer, 10, '┼', CentreC);
    }

    [Fact]
    public void TheWidgetRender_PaintsItsWholeViewport()
    {
        var (buffer, viewport) = Make(21, 2);
        new CellGauge(viewport).Value(1).Track(Track).Centre(Centre).Needle(Needle).Render();
        for (var y = 0; y < 2; y++)
        {
            buffer.BackAt(20, y).Glyph.ShouldBe('█');
            buffer.BackAt(10, y).Glyph.ShouldBe('┼');
        }
    }
}
