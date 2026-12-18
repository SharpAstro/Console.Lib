using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary><see cref="CellMeter"/>'s label (#130) on the background track, and the shade track (5.50).</summary>
public class CellMeterLabelTests
{
    private static readonly RGBAColor32 FillC = new(0x30, 0xa0, 0x50, 0xff);
    private static readonly RGBAColor32 TrackC = new(0x20, 0x20, 0x30, 0xff);
    private static readonly RGBAColor32 MarkC = new(0xff, 0xff, 0xff, 0xff);
    private static readonly RGBAColor32 InkC = new(0x10, 0x10, 0x10, 0xff);   // 5.8:1 on the fill, 1.2:1 on the track
    private static readonly RGBAColor32 BlackC = new(0x00, 0x00, 0x00, 0xff);
    private static readonly RGBAColor32 WhiteC = new(0xff, 0xff, 0xff, 0xff);

    private static readonly VtStyle Fill = new(FillC, TrackC);
    private static readonly VtStyle Track = new(TrackC, TrackC);
    private static readonly VtStyle Marker = new(MarkC, TrackC);
    private static readonly VtStyle Ink = new(InkC, default);

    private static CellBuffer Paint(int width, double fraction, double? marker, string? label,
        CellMeterTrack form = CellMeterTrack.Background, ColorMode mode = ColorMode.TrueColor,
        VtStyle? fill = null, VtStyle? track = null, VtStyle? markerStyle = null, VtStyle? ink = null)
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, 1);
        var viewport = new CellBufferViewport(buffer, width, 1, mode);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, width, 1), fraction, marker, fill ?? Fill, track ?? Track,
            markerStyle ?? Marker, label, ink ?? Ink, form);
        return buffer;
    }

    private static string Glyphs(CellBuffer b, int width)
        => string.Concat(Enumerable.Range(0, width).Select(x => b.BackAt(x, 0).Glyph));

    private static void ShouldBeLabel(CellBuffer b, int x, char glyph, RGBAColor32 ink, RGBAColor32 background)
    {
        var c = b.BackAt(x, 0);
        c.Glyph.ShouldBe(glyph, $"cell {x}");
        c.Style.Foreground.ShouldBe(ink, $"cell {x} ink");
        c.Style.Background.ShouldBe(background, $"cell {x} background");
        c.Bold.ShouldBeFalse($"cell {x} is not bold");
    }

    // ----- background track (#130) -----

    [Fact]
    public void OnTheFill_KeepsTheFillBackground_AndThePreferredInk()
    {
        var b = Paint(10, 0.8, null, "80%");
        Glyphs(b, 10).ShouldBe("80%█████  ");
        ShouldBeLabel(b, 0, '8', InkC, FillC);
        ShouldBeLabel(b, 1, '0', InkC, FillC);
        ShouldBeLabel(b, 2, '%', InkC, FillC);
    }

    [Fact]
    public void OnTheTrackAtZero_KeepsTheTrackBackground_AndFallsBackForContrast()
    {
        // The preferred ink is 1.2:1 on the track: white has the most contrast of fill, track, black and white.
        var b = Paint(10, 0, null, "0%");
        Glyphs(b, 10).ShouldBe("0%        ");
        ShouldBeLabel(b, 0, '0', WhiteC, TrackC);
        ShouldBeLabel(b, 1, '%', WhiteC, TrackC);
    }

    [Fact]
    public void Straddling_EachCellKeepsWhatLiesUnderIt_AndItsInkChangesAtTheEdge()
    {
        // 0.15 of 10 cells = 12 eighths: cell 0 whole, cell 1 half covered (the track mixed halfway to the fill, 7.1), cell 2 track.
        var b = Paint(10, 0.15, null, "15%");
        ShouldBeLabel(b, 0, '1', InkC, FillC);
        var mix = RGBAColor32.Mix(TrackC, FillC, 0.5f);
        var edge = b.BackAt(1, 0);
        edge.Glyph.ShouldBe('5');
        edge.Style.Background.ShouldBe(mix);
        ((double)RGBAColor32.ContrastRatio(edge.Style.Foreground, mix)).ShouldBeGreaterThanOrEqualTo(4.5);
        ShouldBeLabel(b, 2, '%', WhiteC, TrackC);
        b.BackAt(3, 0).Glyph.ShouldBe(' ');
    }

    [Fact]
    public void AtOneHundred_IsOnTheFill()
    {
        var b = Paint(10, 1, null, "100%");
        Glyphs(b, 10).ShouldBe("100%██████");
        for (var x = 0; x < 4; x++) b.BackAt(x, 0).Style.Background.ShouldBe(FillC);
    }

    [Fact]
    public void MeetingTheMarker_GoesJustPastIt()
    {
        // marker 0.15 of 10 -> cell 1, inside "50%"'s first span (cells 0..2): the label moves to cells 2..4.
        var b = Paint(10, 0.5, 0.15, "50%");
        Glyphs(b, 10).ShouldBe("█┃50%     ");
        ShouldBeLabel(b, 2, '5', InkC, FillC);
        ShouldBeLabel(b, 4, '%', InkC, FillC);
    }

    [Fact]
    public void ClearOfTheMarkerNowhere_IsNotDrawn_AndTheMeterIsAsWithoutALabel()
    {
        // 4 cells, "100%" is the whole bar: the marker in cell 2 is always inside it.
        var labelled = Paint(4, 0.5, 0.5, "100%");
        var plain = Paint(4, 0.5, 0.5, null);
        for (var x = 0; x < 4; x++) labelled.BackAt(x, 0).ShouldBe(plain.BackAt(x, 0));
        labelled.BackAt(2, 0).Glyph.ShouldBe('┃');
    }

    [Theory]
    [InlineData(3, "100%")]   // longer than the bar
    [InlineData(10, "日本")]  // two-column characters
    [InlineData(10, "⏳1")]   // an emoji
    public void ALabelThatDoesNotFitOneColumnEach_IsNotDrawn(int width, string label)
    {
        var labelled = Paint(width, 0.5, null, label);
        var plain = Paint(width, 0.5, null, null);
        for (var x = 0; x < width; x++) labelled.BackAt(x, 0).ShouldBe(plain.BackAt(x, 0));
    }

    [Theory]
    [InlineData(0.0, null)]
    [InlineData(0.33, 0.55)]
    [InlineData(0.62, 0.4)]
    [InlineData(1.0, 1.0)]
    public void NullEmptyAndAbsentLabel_PaintIdentically(double fraction, double? marker)
    {
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor, ColorMode.None })
        {
            // 'Absent' is the 7-argument overload, which delegates to the label overload; that the no-label paint is
            // still the 5.49 paint is pinned by the unchanged 5.49 sections of Golden/CellMeter.capture.md.
            var before = new CellBuffer { ColorMode = mode };
            before.Resize(20, 1);
            CellMeter.Paint(new CellBufferViewport(before, 20, 1, mode), new Rect<int>(0, 0, 20, 1), fraction, marker, Fill, Track, Marker);
            foreach (var label in new[] { null, "" })
            {
                var now = Paint(20, fraction, marker, label, mode: mode);
                for (var x = 0; x < 20; x++) now.BackAt(x, 0).ShouldBe(before.BackAt(x, 0), $"{mode} cell {x} label {label ?? "null"}");
            }
        }
    }

    [Theory]
    [InlineData(ColorMode.TrueColor)]
    [InlineData(ColorMode.Sgr16)]
    public void AnInkUnder45_FallsBack_AndEveryLabelCellClears45(ColorMode mode)
    {
        // The preferred ink is the fill's own colour: 1:1 on the two fill cells, which fall back; on the black track
        // cell it has 6.75:1, and is kept.
        var green = new VtStyle(SgrColor.Green, SgrColor.Black);
        var track = new VtStyle(SgrColor.Black, SgrColor.Black);
        var b = Paint(10, 0.15, null, "15%", mode: mode, fill: green, track: track, ink: new VtStyle(SgrColor.Green, SgrColor.Black));
        b.BackAt(0, 0).Style.Foreground.ShouldNotBe(SgrColor.Green.ToRgba());
        b.BackAt(1, 0).Style.Foreground.ShouldNotBe(SgrColor.Green.ToRgba());
        b.BackAt(2, 0).Style.Foreground.ShouldBe(SgrColor.Green.ToRgba());
        for (var x = 0; x < 3; x++)
        {
            var c = b.BackAt(x, 0);
            RGBAColor32.ContrastRatio(c.Style.Foreground, c.Style.Background).ShouldBeGreaterThanOrEqualTo(4.5f, $"{mode} cell {x}");
        }
    }

    [Fact]
    public void Sgr16_JudgesTheInkOnTheColourItShows()
    {
        // Ink #e0e0e0 on fill #006060: as written that is about 5.6:1, so it would be kept. Under Sgr16 the terminal
        // shows #006060 as cyan #00aaaa and #e0e0e0 as bright white, 2.86:1, so it must fall back to the most
        // contrasting of the four. Keeping it would mean the judgement used the written colours.
        var fill = new VtStyle(new RGBAColor32(0x00, 0x60, 0x60, 0xff), SgrColor.Black.ToRgba());
        var b = Paint(10, 1, null, "99%", mode: ColorMode.Sgr16, fill: fill, ink: new VtStyle(new RGBAColor32(0xe0, 0xe0, 0xe0, 0xff), default));
        var c = b.BackAt(0, 0);
        RGBAColor32.ContrastRatio(c.Style.Foreground, c.Style.Background).ShouldBeGreaterThanOrEqualTo(4.5f);
    }

    [Fact]
    public void NoColour_StillShowsTheLabelByGlyph()
    {
        var b = Paint(10, 0.5, 0.8, "50%", mode: ColorMode.None);
        Glyphs(b, 10).ShouldBe("50%██   ┃ ");
    }

    [Fact]
    public void TheWidget_PaintsWhatPaintDoes()
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(10, 1);
        new CellMeter(new CellBufferViewport(buffer, 10, 1, ColorMode.TrueColor))
            .Fraction(0.5).Marker(0.15).Fill(Fill).Track(Track).MarkerStyle(Marker).Label("50%").LabelStyle(Ink)
            .Render();
        var direct = Paint(10, 0.5, 0.15, "50%");
        for (var x = 0; x < 10; x++) buffer.BackAt(x, 0).ShouldBe(direct.BackAt(x, 0));
    }

    // ----- shade track (5.50) -----

    private static CellBuffer Shade(int width, double fraction, double? marker = null, string? label = null,
        ColorMode mode = ColorMode.TrueColor, VtStyle? markerStyle = null)
        => Paint(width, fraction, marker, label, CellMeterTrack.Shade, mode,
            fill: new VtStyle(FillC, default), track: new VtStyle(FillC, FillC), markerStyle: markerStyle, ink: new VtStyle(BlackC, default));

    [Theory]
    [InlineData(0.0, "░░░░░░░░░░")]
    [InlineData(0.325, "███░░░░░░░")]   // 13 quarters: 3 whole, then one quarter (░ in the fill colour)
    [InlineData(0.35, "███▒░░░░░░")]    // 14 quarters
    [InlineData(0.375, "███▓░░░░░░")]   // 15 quarters
    [InlineData(1.0, "██████████")]
    public void Shade_FillIsWholeBlocksThenAQuarterShade_TrackIsLightShade(double fraction, string glyphs)
        => Glyphs(Shade(10, fraction), 10).ShouldBe(glyphs);

    [Fact]
    public void Shade_NoCellNeedsABackground_AndTheEdgeTakesTheFillColour()
    {
        var b = Shade(10, 0.35);
        for (var x = 0; x < 10; x++)
        {
            b.BackAt(x, 0).Style.Background.Alpha.ShouldBe((byte)0, $"cell {x} has the terminal's background");
            b.BackAt(x, 0).Style.Foreground.ShouldBe(FillC);
        }
    }

    [Fact]
    public void Shade_MarkerOnTheTrack_HasNoBackground_AndTheMarkerColour()
    {
        var c = Shade(10, 0.2, 0.6, markerStyle: new VtStyle(MarkC, default)).BackAt(6, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Foreground.ShouldBe(MarkC);
        c.Style.Background.Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public void Shade_MarkerOnTheTrack_WithNoMarkerColour_TakesTheTrackColour()
        => Shade(10, 0.2, 0.6, markerStyle: default(VtStyle)).BackAt(6, 0).Style.Foreground.ShouldBe(FillC);

    [Fact]
    public void Shade_MarkerOnTheFill_IsANotchOnTheFillColour()
    {
        // The fill's own colour is 1:1 on the fill: the marker takes the most contrasting of fill, track, black and white
        // that is not the label's colour there (black, 5.8:1 beats white 3.2:1 for a label), so white (5.52).
        var c = Shade(10, 0.8, 0.3, markerStyle: new VtStyle(FillC, default)).BackAt(3, 0);
        c.Glyph.ShouldBe('┃');
        c.Style.Background.ShouldBe(FillC);
        c.Style.Foreground.ShouldBe(WhiteC);
    }

    [Fact]
    public void Shade_LabelOnWholeFillCells_FromTheFirstCell()
    {
        var b = Shade(10, 0.5, null, "50%");
        Glyphs(b, 10).ShouldBe("50%██░░░░░");
        ShouldBeLabel(b, 0, '5', BlackC, FillC);
    }

    [Fact]
    public void Shade_LabelAtZero_SitsInTheTrackOnePlainShadeIn()
    {
        var b = Shade(10, 0, null, "0%");
        Glyphs(b, 10).ShouldBe("░0%░░░░░░░");
        var c = b.BackAt(1, 0);
        c.Style.Foreground.ShouldBe(FillC, "on the track a label takes the track colour");
        c.Style.Background.Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public void Shade_LabelAfterAMarkerOnTheFirstCell_KeepsAPlainShadeBetween()
        // The status line's ⏳ at 4 % with the pace marker in its first cell.
        => Glyphs(Shade(10, 0.04, 0.0, "4%"), 10).ShouldBe("┃░4%░░░░░░");

    [Fact]
    public void Shade_WithNoGapClearOfTheMarker_TheLabelTouchesTheFillsEdge()
        // 10 quarters: two whole cells and a half; the marker in cell 6 leaves no gapped span for "25%".
        => Glyphs(Shade(10, 0.25, 0.6, "25%"), 10).ShouldBe("██▒25%┃░░░");

    [Fact]
    public void Shade_LabelPastAMarkerOnTheFill()
        => Glyphs(Shade(10, 0.9, 0.1, "90%"), 10).ShouldBe("█┃90%████░");   // 36 quarters: nine whole cells
}
