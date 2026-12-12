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

    [Fact]
    public void ALineViewport_CarriesItsPalette()
    {
        var line = new LineViewport(10, ColorMode.Sgr16, TerminalPaletteTests.Campbell());
        line.Palette.Background.ShouldBe(new RGBAColor32(0x0c, 0x0c, 0x0c, 0xff));
        new LineViewport(10).Palette.ShouldBeSameAs(TerminalPalette.Nominal);
        new TerminalViewport(line, 0, 0, 5, 1).Palette.ShouldBeSameAs(line.Palette);
    }
}
