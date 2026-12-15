using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary><see cref="CellMeter"/> judging contrast on the terminal's palette (5.51).</summary>
public class CellMeterPaletteTests
{
    private static CellBuffer Paint(TerminalPalette palette, ColorMode mode, double fraction, double? marker, string? label,
        VtStyle fill, VtStyle track, CellMeterTrack form = CellMeterTrack.Background, VtStyle markerStyle = default,
        VtStyle labelStyle = default, int width = 10)
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, 1);
        var viewport = new CellBufferViewport(buffer, width, 1, mode, palette: palette);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, width, 1), fraction, marker, fill, track, markerStyle, label, labelStyle, form);
        return buffer;
    }

    private static readonly VtStyle YellowFill = new(SgrColor.Yellow, SgrColor.Black);
    private static readonly VtStyle BlackTrack = new(SgrColor.Black, SgrColor.Black);

    [Fact]
    public void OnCampbellsYellow_TheLabelIsBlack_WhereTheNominalYellowPicksWhite()
    {
        // Nominal yellow #AA5500: black 4.0:1, white 5.2:1, so white. Campbell shows it as #C19C00: black (#0C0C0C) 7.5:1,
        // white (#F2F2F2) 2.3:1, so black.
        var nominal = Paint(TerminalPalette.Nominal, ColorMode.Sgr16, 1, null, "90%", YellowFill, BlackTrack);
        nominal.BackAt(0, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());

        var campbell = Paint(TerminalPaletteTests.Campbell(), ColorMode.Sgr16, 1, null, "90%", YellowFill, BlackTrack);
        var cell = campbell.BackAt(0, 0);
        cell.Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
        cell.Style.Background.ShouldBe(SgrColor.Yellow.ToRgba(), "the escape still names the yellow slot");
    }

    [Fact]
    public void UnderTrueColor_ThePalettesSlotsDoNotMatter()
    {
        var fill = new VtStyle(new RGBAColor32(0xaa, 0x55, 0x00, 0xff), SgrColor.Black.ToRgba());
        var nominal = Paint(TerminalPalette.Nominal, ColorMode.TrueColor, 1, null, "90%", fill, BlackTrack);
        var campbell = Paint(TerminalPaletteTests.Campbell(), ColorMode.TrueColor, 1, null, "90%", fill, BlackTrack);
        for (var x = 0; x < 10; x++) campbell.BackAt(x, 0).ShouldBe(nominal.BackAt(x, 0));
    }

    private static readonly VtStyle GreenFill = new(SgrColor.Green, default);
    private static readonly VtStyle GreenTrack = new(SgrColor.Green, SgrColor.Green);

    [Fact]
    public void Shade_ALabelOnTheTrack_IsJudgedOnAKnownBackground()
    {
        // One Half Light shows green as #50A14F on #FAFAFA: 3.1:1, under 4.5, so the label takes black (#383A42, 11:1).
        var light = Paint(TerminalPaletteTests.OneHalfLight(), ColorMode.Sgr16, 0, null, "0%", GreenFill, GreenTrack, CellMeterTrack.Shade);
        light.BackAt(1, 0).Glyph.ShouldBe('0');
        light.BackAt(1, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
        light.BackAt(1, 0).Style.Background.Alpha.ShouldBe((byte)0, "still no background on the track");

        // Campbell shows it as #13A10E on #0C0C0C: 5.8:1, so the label keeps the track's colour.
        var dark = Paint(TerminalPaletteTests.Campbell(), ColorMode.Sgr16, 0, null, "0%", GreenFill, GreenTrack, CellMeterTrack.Shade);
        dark.BackAt(1, 0).Style.Foreground.ShouldBe(SgrColor.Green.ToRgba());

        // Unknown background: the track's colour, unjudged, as in 5.50.
        var nominal = Paint(TerminalPalette.Nominal, ColorMode.Sgr16, 0, null, "0%", GreenFill, GreenTrack, CellMeterTrack.Shade);
        nominal.BackAt(1, 0).Style.Foreground.ShouldBe(SgrColor.Green.ToRgba());
    }

    [Fact]
    public void Shade_AMarkerOnTheTrack_IsJudgedOnAKnownBackground()
    {
        // Bright yellow as One Half Light shows it (#E4C07A) has 1.7:1 on #FAFAFA: under 3, so it takes black.
        var marker = new VtStyle(SgrColor.BrightYellow, default);
        var light = Paint(TerminalPaletteTests.OneHalfLight(), ColorMode.Sgr16, 0.1, 0.6, null, GreenFill, GreenTrack,
            CellMeterTrack.Shade, marker);
        light.BackAt(6, 0).Glyph.ShouldBe('┃');
        light.BackAt(6, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());

        var nominal = Paint(TerminalPalette.Nominal, ColorMode.Sgr16, 0.1, 0.6, null, GreenFill, GreenTrack, CellMeterTrack.Shade, marker);
        nominal.BackAt(6, 0).Style.Foreground.ShouldBe(SgrColor.BrightYellow.ToRgba());
    }

    // Shade track, a marker (cell 5 of 10) on a fully filled bar, a "55%" label on cells 0..2.
    private static CellBuffer ShadeMarker(SgrColor fill, SgrColor marker, string? label)
        => Paint(TerminalPaletteTests.Campbell(), ColorMode.Sgr16, 1, 0.55, label, new VtStyle(fill, default), new VtStyle(fill, fill),
            CellMeterTrack.Shade, new VtStyle(marker, default), default);

    [Fact]
    public void Shade_AWhiteMarkerOnCampbellsYellow_StaysWhiteBesideTheBlackLabel()
    {
        // Campbell yellow #C19C00: white (#F2F2F2) 2.3:1, black (#0C0C0C) 7.5:1. White is under 3:1, so it falls back, and
        // black is the label's colour there (4.5:1 and black wins), so it is left out: the next best is white.
        var labelled = ShadeMarker(SgrColor.Yellow, SgrColor.BrightWhite, "55%");
        labelled.BackAt(5, 0).Glyph.ShouldBe('┃');
        labelled.BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());
        for (var x = 0; x < 3; x++)
        {
            labelled.BackAt(x, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
        }

        ShadeMarker(SgrColor.Yellow, SgrColor.BrightWhite, null).BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());
    }

    [Fact]
    public void Shade_AWhiteMarkerOnGreenAndRed_KeepsWhite()
    {
        // Campbell green #13A10E: white 3.06:1. Red #C50F1F: white 5.42:1. Both pass, so the caller's colour stays.
        ShadeMarker(SgrColor.Green, SgrColor.BrightWhite, "55%").BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());
        ShadeMarker(SgrColor.Red, SgrColor.BrightWhite, "55%").BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());
    }

    [Fact]
    public void Shade_ABlackMarkerOnYellow_KeepsBlackThoughItIsTheLabelsColour()
    {
        // Black on #C19C00 is 7.5:1, it passes, so it stays whatever the label takes.
        ShadeMarker(SgrColor.Yellow, SgrColor.Black, "55%").BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
    }

    [Theory]
    [InlineData(SgrColor.Yellow)]
    [InlineData(SgrColor.BrightGreen)]
    [InlineData(SgrColor.Cyan)]
    public void Shade_WhereOnlyTheLabelsColourReaches3_TheMarkerTakesTheNextBest(SgrColor fill)
    {
        // On these Campbell fills only black reaches 3:1 (white 2.3:1 on yellow, under 3:1 on the others) and black is the
        // label's colour, so the marker takes the best of the rest, which is under 3:1.
        var marker = ShadeMarker(fill, SgrColor.BrightWhite, "55%").BackAt(5, 0).Style.Foreground;
        marker.ShouldNotBe(SgrColor.Black.ToRgba());
        marker.ShouldBe(SgrColor.BrightWhite.ToRgba());
    }

    [Fact]
    public void Background_ABlackTrack_NoLongerGivesTheMarkerTheLabelsColour()
    {
        // Yellow fill #C19C00, track black: white is 2.3:1 so the marker falls back; it used to take the track (black, 7.5:1),
        // which is the label's colour on the fill. Now it is white.
        var buffer = Paint(TerminalPaletteTests.Campbell(), ColorMode.Sgr16, 1, 0.55, "55%", YellowFill, BlackTrack,
            CellMeterTrack.Background, new VtStyle(SgrColor.BrightWhite, default));
        buffer.BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.BrightWhite.ToRgba());
        buffer.BackAt(0, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
    }

    [Theory]
    [InlineData("55%")]
    [InlineData(null)]
    public void Background_ABlackMarkerOnYellow_KeepsBlackThoughItIsTheLabelsColour(string? label)
    {
        // Black on #C19C00 is 7.5:1, it passes, so it stays black with or without a label.
        var buffer = Paint(TerminalPaletteTests.Campbell(), ColorMode.Sgr16, 1, 0.55, label, YellowFill, BlackTrack,
            CellMeterTrack.Background, new VtStyle(SgrColor.Black, default));
        buffer.BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
    }

    [Fact]
    public void Background_ALabelLessNominalMeter_KeepsAMarkerThatPasses()
    {
        // Black on bright green #55ff55 is 15.82:1 (nominal palette): kept, as in 5.51.
        var buffer = Paint(TerminalPalette.Nominal, ColorMode.Sgr16, 1, 0.55, null, new VtStyle(SgrColor.BrightGreen, SgrColor.Black),
            new VtStyle(SgrColor.Blue, SgrColor.Black), CellMeterTrack.Background, new VtStyle(SgrColor.Black, default));
        buffer.BackAt(5, 0).Style.Foreground.ShouldBe(SgrColor.Black.ToRgba());
    }

    [Theory]
    [InlineData(SgrColor.Yellow, SgrColor.Black, 7.5, 2.3)]
    [InlineData(SgrColor.Green, SgrColor.Black, 5.7, 3.1)]
    [InlineData(SgrColor.Red, SgrColor.BrightWhite, 5.4, 3.2)]
    public void Assumed_TheLabelOnAFullFill_IsJudgedOnCampbell(SgrColor fill, SgrColor ink, double chosen, double other)
    {
        var assumed = TerminalPalette.AssumedBecause("test");
        var cell = Paint(assumed, ColorMode.Sgr16, 1, null, "90%", new VtStyle(fill, SgrColor.Black), BlackTrack).BackAt(0, 0);
        cell.Style.Foreground.ShouldBe(ink.ToRgba());
        cell.Style.Background.ShouldBe(fill.ToRgba(), "the escape still names the fill's own slot");

        var shown = assumed[fill];
        var rival = ink == SgrColor.Black ? SgrColor.BrightWhite : SgrColor.Black;
        RGBAColor32.ContrastRatio(assumed[ink], shown).ShouldBe((float)chosen, 0.1f);
        if (fill != SgrColor.Red)
        {
            RGBAColor32.ContrastRatio(assumed[rival], shown).ShouldBe((float)other, 0.1f);
        }
    }

    [Fact]
    public void Assumed_ALabelAndAMarkerOnABlueShadeTrack_KeepTheTracksColour()
    {
        var fill = new VtStyle(SgrColor.Blue, default);
        var track = new VtStyle(SgrColor.Blue, SgrColor.Blue);

        // Campbell's blue #0037DA on its own background #0C0C0C is 2.4:1, so the known palette changes both colours.
        var campbell = TerminalPaletteTests.Campbell();
        RGBAColor32.ContrastRatio(campbell[SgrColor.Blue], campbell.Background!.Value).ShouldBe(2.4f, 0.1f);
        var known = Paint(campbell, ColorMode.Sgr16, 0, 0.6, "0%", fill, track, CellMeterTrack.Shade, default);
        known.BackAt(1, 0).Style.Foreground.ShouldNotBe(SgrColor.Blue.ToRgba());
        known.BackAt(6, 0).Style.Foreground.ShouldNotBe(SgrColor.Blue.ToRgba());

        var assumed = Paint(TerminalPalette.AssumedBecause("test"), ColorMode.Sgr16, 0, 0.6, "0%", fill, track,
            CellMeterTrack.Shade, default);
        assumed.BackAt(1, 0).Glyph.ShouldBe('0');
        assumed.BackAt(1, 0).Style.Foreground.ShouldBe(SgrColor.Blue.ToRgba());
        assumed.BackAt(6, 0).Glyph.ShouldBe('\u2503');
        assumed.BackAt(6, 0).Style.Foreground.ShouldBe(SgrColor.Blue.ToRgba());
    }

    [Fact]
    public void Assumed_AStatusLinesYellowBar_HasABlackLabel_WhereNominalHadAWhiteOne()
    {
        string Line(TerminalPalette palette)
        {
            var line = new LineViewport(10, ColorMode.Sgr16, palette);
            CellMeter.Paint(line, new Rect<int>(0, 0, 10, 1), 1, null, YellowFill, BlackTrack, default, "30%", default,
                CellMeterTrack.Background);
            return line.ToString();
        }

        var assumed = Line(TerminalPalette.AssumedBecause("test"));
        var nominal = Line(TerminalPalette.Nominal);
        TestContext.Current.SendDiagnosticMessage($"assumed: {assumed.Replace("\e", "ESC")}");
        TestContext.Current.SendDiagnosticMessage($"nominal: {nominal.Replace("\e", "ESC")}");
        assumed.ShouldContain("30;43");
        assumed.ShouldNotContain("97;43");
        nominal.ShouldContain("97;43");
        nominal.ShouldNotContain("30;43");
    }

    [Fact]
    public void ALineViewport_CarriesItsPalette()
    {
        var line = new LineViewport(10, ColorMode.Sgr16, TerminalPaletteTests.Campbell());
        line.Palette.Background.ShouldBe(new RGBAColor32(0x0c, 0x0c, 0x0c, 0xff));
        new LineViewport(10).Palette.ShouldBeSameAs(TerminalPalette.Nominal);
        new TerminalViewport(line, 0, 0, 5, 1).Palette.ShouldBeSameAs(line.Palette);
    }
}
