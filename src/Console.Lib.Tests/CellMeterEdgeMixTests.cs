using System.Text;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// The edge cell of <see cref="CellMeter"/>'s background track (#154): under TrueColor a label or marker cell on the
/// fill's edge takes the track mixed toward the fill by the eighths covered. Sgr16 and None keep the half rule, pinned
/// here against strings recorded before the rule changed.
/// </summary>
public class CellMeterEdgeMixTests
{
    private static readonly string PinnedPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeterEdgeMix.pinned.txt");

    private static RGBAColor32 Rgb(int r, int g, int b) => new((byte)r, (byte)g, (byte)b, 0xff);

    private static string Escaped(string s) => s.Replace("\u001b", "\\e");

    /// <summary>Sgr16 and None, label over the edge cell for every rest 0..7 and a marker alone on it.</summary>
    private static string PinnedLines()
    {
        var fill = Rgb(0xd9, 0x77, 0x57);
        var track = Rgb(0x3a, 0x3a, 0x4c);
        var sb = new StringBuilder();
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.None })
        {
            for (var rest = 0; rest < 8; rest++)
            {
                var line = new LineViewport(10, mode);
                CellMeter.Paint(line, new Rect<int>(0, 0, 10, 1), (8 + rest) / 80.0, null,
                    new VtStyle(fill, track), new VtStyle(track, track), new VtStyle(Rgb(0xff, 0xff, 0xff), track),
                    "13%", new VtStyle(Rgb(0xf2, 0xf2, 0xf2), default));
                sb.Append($"{mode} label rest {rest}: {Escaped(line.ToString())}\n");

                var marked = new LineViewport(10, mode);
                CellMeter.Paint(marked, new Rect<int>(0, 0, 10, 1), (8 + rest) / 80.0, 0.15,
                    new VtStyle(fill, track), new VtStyle(track, track), new VtStyle(Rgb(0xff, 0xff, 0xff), track));
                sb.Append($"{mode} marker rest {rest}: {Escaped(marked.ToString())}\n");
            }
        }

        return sb.ToString();
    }

    [Fact]
    public void Sgr16AndNone_PaintAsBeforeTheEdgeMix()
    {
        var actual = PinnedLines();
        var expected = File.Exists(PinnedPath) ? File.ReadAllText(PinnedPath) : "";
        if (expected.ReplaceLineEndings("\n") != actual)
        {
            var actualPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeterEdgeMix.pinned.actual.txt");
            File.WriteAllText(actualPath, actual);
            Assert.Fail($"Sgr16 and None edge cells no longer match the strings recorded at c75b377; today's are in {actualPath}");
        }
    }

    // ----- TrueColor: the edge cell takes the mix (#154) -----

    private sealed record Pair(string Name, RGBAColor32 Fill, RGBAColor32 Track, RGBAColor32 Marker, RGBAColor32 Ink);

    private static readonly Pair Dark = new("dark", Rgb(0xd9, 0x77, 0x57), Rgb(0x3a, 0x3a, 0x4c), Rgb(0xff, 0xff, 0xff), Rgb(0xf2, 0xf2, 0xf2));
    private static readonly Pair Light = new("light", Rgb(0xc4, 0x50, 0x2f), Rgb(0xdc, 0xdc, 0xe4), Rgb(0x1a, 0x1a, 0x1a), Rgb(0x1a, 0x1a, 0x1a));

    public static TheoryData<string> Pairs() => new() { "dark", "light" };

    private static Pair PairNamed(string name) => name == "dark" ? Dark : Light;

    private static CellBuffer PaintTrue(Pair p, double fraction, double? marker, string? label,
        VtStyle? track = null, CellMeterTrack form = CellMeterTrack.Background)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(10, 1);
        var viewport = new CellBufferViewport(buffer, 10, 1, ColorMode.TrueColor);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), fraction, marker, new VtStyle(p.Fill, p.Track),
            track ?? new VtStyle(p.Track, p.Track), new VtStyle(p.Marker, p.Track), label, new VtStyle(p.Ink, default), form);
        return buffer;
    }

    private static double Ratio(RGBAColor32 a, RGBAColor32 b) => RGBAColor32.ContrastRatio(a, b);

    [Theory]
    [MemberData(nameof(Pairs))]
    public void ALabelCellOnTheEdge_TakesTheMix_AtFourAndAHalfToOne(string name)
    {
        var p = PairNamed(name);
        for (var rest = 1; rest < 8; rest++)
        {
            var b = PaintTrue(p, (8 + rest) / 80.0, null, "13%");
            var edge = b.BackAt(1, 0);
            edge.Glyph.ShouldBe('3');
            edge.Style.Background.ShouldBe(RGBAColor32.Mix(p.Track, p.Fill, rest / 8f), $"{name} rest {rest}");
            Ratio(edge.Style.Foreground, edge.Style.Background).ShouldBeGreaterThanOrEqualTo(4.5, $"{name} rest {rest} ink");

            b.BackAt(0, 0).Style.Background.ShouldBe(p.Fill);
            b.BackAt(0, 0).Glyph.ShouldBe('1');
            b.BackAt(2, 0).Style.Background.ShouldBe(p.Track);
            b.BackAt(2, 0).Glyph.ShouldBe('%');
            for (var x = 3; x < 10; x++)
            {
                b.BackAt(x, 0).Glyph.ShouldBe(' ');
                b.BackAt(x, 0).Style.Background.ShouldBe(p.Track);
            }
        }
    }

    /// <summary>
    /// Paints a marker on the edge cell for every rest 1..7 and asserts the cell; returns how many rests took the
    /// black-or-white fallback because the caller's colour has under 3:1 on the mix.
    /// </summary>
    private static int AssertMarkerOnTheEdge(Pair p)
    {
        var fallbacks = 0;
        for (var rest = 1; rest < 8; rest++)
        {
            var b = PaintTrue(p, (8 + rest) / 80.0, 0.15, null);
            var edge = b.BackAt(1, 0);
            var mix = RGBAColor32.Mix(p.Track, p.Fill, rest / 8f);
            edge.Glyph.ShouldBe('\u2503');
            edge.Style.Background.ShouldBe(mix, $"{p.Name} rest {rest}");
            if (Ratio(p.Marker, mix) >= 3.0)
            {
                edge.Style.Foreground.ShouldBe(p.Marker, $"{p.Name} rest {rest}: the caller's colour clears 3:1");
            }
            else
            {
                fallbacks++;
                var black = Rgb(0, 0, 0);
                var white = Rgb(0xff, 0xff, 0xff);
                edge.Style.Foreground.ShouldBe(Ratio(black, mix) >= Ratio(white, mix) ? black : white, $"{p.Name} rest {rest}: the better of black and white");
            }

            Ratio(edge.Style.Foreground, mix).ShouldBeGreaterThanOrEqualTo(3.0, $"{p.Name} rest {rest} ink");

            var whole = b.BackAt(0, 0);
            whole.Glyph.ShouldBe('\u2588');
            whole.Style.Foreground.ShouldBe(p.Fill);
            whole.Style.Background.ShouldBe(p.Track);
            for (var x = 2; x < 10; x++)
            {
                b.BackAt(x, 0).Glyph.ShouldBe(' ');
                b.BackAt(x, 0).Style.Background.ShouldBe(p.Track);
            }
        }

        return fallbacks;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void AMarkerCellOnTheEdge_TakesTheMix_KeepsTheCallersColourAtThreeToOne(string name)
    {
        // Both palette markers clear 3:1 on every mix, so here the caller's colour is kept throughout.
        AssertMarkerOnTheEdge(PairNamed(name)).ShouldBe(0, $"{name}: the palette's marker clears 3:1 on every mix");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void AMarkerInTheFillColour_FallsBackToBlackOrWhite_WhereTheMixNearsTheFill(string name)
    {
        // The fill colour as the marker colour: it has under 3:1 on the mixes close to the fill, so those rests must
        // take the better of black and white. At least one rest has to, or this branch has gone untested.
        var p = PairNamed(name);
        var fallbacks = AssertMarkerOnTheEdge(p with { Marker = p.Fill });
        fallbacks.ShouldBeGreaterThan(0, $"{name}: no rest took the black-or-white fallback");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void RestZero_IsTheWholeCellRule_NoMix(string name)
    {
        var p = PairNamed(name);
        var b = PaintTrue(p, 8 / 80.0, 0.15, null);
        b.BackAt(1, 0).Style.Background.ShouldBe(p.Track);
        var l = PaintTrue(p, 8 / 80.0, null, "13%");
        l.BackAt(1, 0).Style.Background.ShouldBe(p.Track);
        l.BackAt(0, 0).Style.Background.ShouldBe(p.Fill);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void AnUnstatedTrack_KeepsTheHalfRule(string name)
    {
        var p = PairNamed(name);
        var bare = new VtStyle(default(RGBAColor32), default(RGBAColor32));
        var low = PaintTrue(p, (8 + 2) / 80.0, null, "13%", bare);
        low.BackAt(1, 0).Style.Background.Alpha.ShouldBe((byte)0);
        var high = PaintTrue(p, (8 + 6) / 80.0, null, "13%", bare);
        high.BackAt(1, 0).Style.Background.ShouldBe(p.Fill);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void TheShadeTrack_DrawsNoMixedBackground(string name)
    {
        var p = PairNamed(name);
        for (var q = 1; q < 4; q++)
        {
            var b = PaintTrue(p, (4 + q) / 40.0, null, "13%", new VtStyle(p.Fill, p.Fill), CellMeterTrack.Shade);
            for (var x = 0; x < 10; x++)
            {
                var bg = b.BackAt(x, 0).Style.Background;
                (bg.Alpha == 0 || bg.Equals(p.Fill)).ShouldBeTrue($"{name} quarter {q} cell {x}");
            }
        }
    }
}
