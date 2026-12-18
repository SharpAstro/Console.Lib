using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// Claude Code's /usage screen (two meters, each with the number beside it and a caption below, one pace
/// marker on the fill and one on the track) and TianWen's Az/Alt polar-alignment gauge rows, composed as a
/// Layout tree and painted through <see cref="CellWireframe.RecordCells(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, CellBuffer?, Action{Layout.Content.Fill, Rect{int}}?, bool)"/>
/// at 40 and 100 cells, in Sgr16 and TrueColor, with a short and a long caption. Contrast is measured from the
/// colours the buffer recorded, never from the palette, and the whole capture is kept as
/// <c>Golden/CellMeter.capture.md</c> so a change to what the meter paints shows in a PR's diff.
/// </summary>
public sealed class CellMeterCaptureTests
{
    private static readonly string GoldenPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeter.capture.md");

    private const string ShortCaption = "Resets 10:50am (Australia/Sydney) · 2h 43m of 5h";

    private const string LongCaption = "Resets 10:50am (Australia/Sydney) · 2h 43m of 5h · the marker is where an even burn would be by now; "
        + "a bar past it means the window is being spent faster than it refills";

    private sealed record Palette(
        RGBAColor32 Screen, RGBAColor32 Ink, RGBAColor32 Caption,
        RGBAColor32 Fill, RGBAColor32 Track, RGBAColor32 Marker,
        RGBAColor32 GaugeTrack, RGBAColor32 GaugeCentre, RGBAColor32 Good, RGBAColor32 Warn);

    private static RGBAColor32 Rgb(int r, int g, int b) => new((byte)r, (byte)g, (byte)b, 0xff);

    private static Palette PaletteFor(ColorMode mode) => mode == ColorMode.Sgr16
        ? new Palette(
            SgrColor.Black.ToRgba(), SgrColor.BrightWhite.ToRgba(), SgrColor.White.ToRgba(),
            SgrColor.BrightGreen.ToRgba(), SgrColor.Blue.ToRgba(), SgrColor.BrightWhite.ToRgba(),
            SgrColor.White.ToRgba(), SgrColor.BrightWhite.ToRgba(), SgrColor.BrightGreen.ToRgba(), SgrColor.BrightYellow.ToRgba())
        : new Palette(
            Rgb(0x1e, 0x1e, 0x2e), Rgb(0xf2, 0xf2, 0xf2), Rgb(0xb8, 0xb8, 0xc4),
            Rgb(0xd9, 0x77, 0x57), Rgb(0x3a, 0x3a, 0x4c), Rgb(0xff, 0xff, 0xff),
            Rgb(0x8a, 0x8a, 0x9c), Rgb(0xd0, 0xd0, 0xdc), Rgb(0x6c, 0xd0, 0x7e), Rgb(0xf0, 0xc0, 0x50));

    private sealed record Meter(string Key, double Fraction, double Marker, string Number, string MarkerOn);

    private static readonly Meter[] Meters =
    [
        new("session", 0.33, 0.55, "33% used", "track"),
        new("week", 0.62, 0.40, "62% used", "fill"),
    ];

    private sealed record Gauge(string Key, string Label, double Value, string Number);

    private static readonly Gauge[] Gauges =
    [
        new("az", "Az ", 0.4, "+12.0'"),
        new("alt", "Alt ", -0.1, "-3.0'"),
    ];

    private sealed record Measure(string What, RGBAColor32 A, RGBAColor32 B, double Threshold)
    {
        public double Ratio => RGBAColor32.ContrastRatio(A, B);
    }

    private sealed record Frame(int Width, ColorMode Mode, string CaptionName, List<string> Rows, List<Measure> Measures,
        CellWireframeResult Check, Dictionary<string, Rect<int>> Fills, CellBuffer Buffer);

    private static Layout.Node Row(params Layout.Node[] cells) => Layout.Builder.HStack(cells).RowH(1).WStar();

    private static Frame Render(int width, ColorMode mode, string captionName, string caption)
    {
        var p = PaletteFor(mode);
        var rows = new List<Layout.Node>();
        foreach (var m in Meters)
        {
            rows.Add(Row(
                Layout.Builder.Fill(1f, 1f, key: m.Key).WStar().HStar(),
                Layout.Builder.Text(" " + m.Number, 1f, p.Ink).WFixed(10)));
            rows.Add(Row(Layout.Builder.Text(caption, 1f, p.Caption).WStar()));
        }
        foreach (var g in Gauges)
        {
            rows.Add(Row(
                Layout.Builder.Text(g.Label, 1f, p.Ink).WFixed(4),
                Layout.Builder.Text("[", 1f, p.Ink).WFixed(1),
                Layout.Builder.Fill(1f, 1f, key: g.Key).WStar().HStar(),
                Layout.Builder.Text("]", 1f, p.Ink).WFixed(1),
                Layout.Builder.Text(" " + g.Number, 1f, p.Ink).WFixed(8)));
        }

        var height = rows.Count;
        var tree = Layout.Builder.VStack([.. rows]).Bg(p.Screen).WStar().HStar();
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, height);
        var viewport = new CellBufferViewport(buffer, width, height, mode);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, width, height), new CellMeasureContext());

        var fillStyle = new VtStyle(p.Fill, p.Track);
        var trackStyle = new VtStyle(p.Track, p.Track);
        var markerStyle = new VtStyle(p.Marker, p.Track);
        var gaugeTrack = new VtStyle(p.GaugeTrack, p.Screen);
        var gaugeCentre = new VtStyle(p.GaugeCentre, p.Screen);
        var fills = new Dictionary<string, Rect<int>>();

        var frame = CellWireframe.RecordCells(viewport, arranged, buffer, (fill, rect) =>
        {
            fills[fill.Key ?? ""] = rect;
            if (Meters.FirstOrDefault(m => m.Key == fill.Key) is { } m)
            {
                CellMeter.Paint(viewport, rect, m.Fraction, m.Marker, fillStyle, trackStyle, markerStyle);
            }
            else if (Gauges.FirstOrDefault(g => g.Key == fill.Key) is { } g)
            {
                var needle = new VtStyle(Math.Abs(g.Value) < 0.2 ? p.Good : p.Warn, p.Screen);
                CellGauge.Paint(viewport, rect, g.Value, gaugeTrack, gaugeCentre, needle);
            }
        });
        var check = CellWireframe.CheckCells(frame);

        var text = Enumerable.Range(0, height)
            .Select(y => string.Concat(Enumerable.Range(0, width).Select(x => buffer.BackAt(x, y).Glyph)).TrimEnd())
            .ToList();
        return new Frame(width, mode, captionName, text, ReadPairs(buffer, fills, width, height), check, fills, buffer);
    }

    /// <summary>Reads the pairs to judge from the cells the buffer holds, so what is judged is what a terminal is told.</summary>
    private static List<Measure> ReadPairs(CellBuffer buffer, Dictionary<string, Rect<int>> fills, int width, int height)
    {
        var list = new List<Measure>();
        foreach (var m in Meters)
        {
            var r = fills[m.Key];
            var full = Enumerable.Range(r.X, r.Width).Select(x => buffer.BackAt(x, r.Y)).First(c => c.Glyph == '█');
            list.Add(new Measure($"{m.Key} fill against track", full.Style.Foreground, full.Style.Background, 3.0));

            var cell = Enumerable.Range(r.X, r.Width).Select(x => buffer.BackAt(x, r.Y)).Single(c => c.Glyph == '┃');
            list.Add(new Measure($"{m.Key} marker on the {m.MarkerOn}", cell.Style.Foreground, cell.Style.Background, 3.0));
        }
        foreach (var g in Gauges)
        {
            var r = fills[g.Key];
            var cells = Enumerable.Range(r.X, r.Width).Select(x => buffer.BackAt(x, r.Y)).ToList();
            var needle = cells.First(c => c.Glyph == '█');
            list.Add(new Measure($"{g.Key} needle against its track", needle.Style.Foreground, needle.Style.Background, 3.0));
            var centre = cells.Single(c => c.Glyph == '┼');
            list.Add(new Measure($"{g.Key} centre tick against its background", centre.Style.Foreground, centre.Style.Background, 3.0));
            var track = cells.First(c => c.Glyph == '─');
            list.Add(new Measure($"{g.Key} track line against its background", track.Style.Foreground, track.Style.Background, 3.0));
        }

        for (var y = 0; y < height; y++)
        {
            var inFill = fills.Values.Where(f => f.Y == y).ToList();
            Measure? worst = null;
            for (var x = 0; x < width; x++)
            {
                var c = buffer.BackAt(x, y);
                if (c.Glyph == ' ' || inFill.Any(f => x >= f.X && x < f.X + f.Width))
                {
                    continue;
                }
                var cand = new Measure($"{TextRole(y)} (row {y})", c.Style.Foreground, c.Style.Background, 4.5);
                if (worst is null || cand.Ratio < worst.Ratio)
                {
                    worst = cand;
                }
            }
            if (worst is not null)
            {
                list.Add(worst);
            }
        }
        return list;
    }

    /// <summary>What a text row is, so the table names a thing a reader can find on the screen.</summary>
    private static string TextRole(int y) => y switch
    {
        0 => "session number", 1 => "session caption", 2 => "week number", 3 => "week caption",
        _ => "gauge label and number",
    };

    private static string Hex(RGBAColor32 c) => $"#{c.Red:x2}{c.Green:x2}{c.Blue:x2}";

    public static TheoryData<int, ColorMode, string> Cases()
    {
        var data = new TheoryData<int, ColorMode, string>();
        foreach (var width in new[] { 40, 100 })
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor })
        foreach (var caption in new[] { "short", "long" })
            data.Add(width, mode, caption);
        return data;
    }

    private static Frame Render(int width, ColorMode mode, string captionName)
        => Render(width, mode, captionName, captionName == "short" ? ShortCaption : LongCaption);

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheScreen_MeetsContrast_AndCutsNothingSilently(int width, ColorMode mode, string captionName)
    {
        var frame = Render(width, mode, captionName);

        foreach (var m in frame.Measures)
        {
            m.Ratio.ShouldBeGreaterThanOrEqualTo(m.Threshold, $"{m.What}: {Hex(m.A)} on {Hex(m.B)} at {width} {mode}");
        }

        var caption = captionName == "short" ? ShortCaption : LongCaption;
        foreach (var y in new[] { 1, 3 })
        {
            var row = frame.Rows[y];
            if (caption.Length > width)
            {
                row.Length.ShouldBe(width, $"the caption fills row {y}");
                row.EndsWith('…').ShouldBeTrue($"a caption wider than {width} cells ends in an ellipsis: {row}");
            }
            else
            {
                row.ShouldBe(caption);
            }
        }

        frame.Check.IsEmpty.ShouldBeTrue(CellWireframe.Describe(frame.Check));
    }

    /// <summary>One meter, 10 cells wide, its marker in cell 5 with the fill covering <paramref name="covered"/> eighths of that cell. Under TrueColor that edge cell takes the track mixed toward the fill by those eighths (7.1); the flip at 4/8 is Sgr16's half rule.</summary>
    private static (string Row, List<Measure> Measures) RenderEdge(bool light, int covered)
    {
        const int width = 10;
        var dark = PaletteFor(ColorMode.TrueColor);
        var fill = light ? Rgb(0xc4, 0x50, 0x2f) : dark.Fill;
        var track = light ? Rgb(0xdc, 0xdc, 0xe4) : dark.Track;
        var ink = light ? Rgb(0x1a, 0x1a, 0x1a) : dark.Marker;
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(width, 1);
        var viewport = new CellBufferViewport(buffer, width, 1, ColorMode.TrueColor);
        CellMeter.Paint(viewport, new Rect<int>(0, 0, width, 1), (5 * 8 + covered) / (width * 8.0), 0.55,
            new VtStyle(fill, track), new VtStyle(track, track), new VtStyle(ink, track));
        var row = string.Concat(Enumerable.Range(0, width).Select(x => buffer.BackAt(x, 0).Glyph));
        var m = buffer.BackAt(5, 0);
        var full = buffer.BackAt(0, 0);
        return (row, [
            new Measure("fill against track", full.Style.Foreground, full.Style.Background, 3.0),
            new Measure($"marker with {covered}/8 of its cell filled", m.Style.Foreground, m.Style.Background, 3.0),
        ]);
    }

    public static TheoryData<bool, int> EdgeCases() => new() { { false, 4 }, { false, 3 }, { true, 4 }, { true, 3 } };

    [Theory]
    [MemberData(nameof(EdgeCases))]
    public void TheMarkerAtTheFillEdge_ReadsOnBothBackgrounds(bool light, int covered)
    {
        foreach (var m in RenderEdge(light, covered).Measures)
        {
            m.Ratio.ShouldBeGreaterThanOrEqualTo(m.Threshold, $"{m.What}: {Hex(m.A)} on {Hex(m.B)}");
        }
    }

    // ----- labels (#130) and the shade track (5.50) -----

    private sealed record LabelPalette(string Name, RGBAColor32 Screen, RGBAColor32 Fill, RGBAColor32 Track, RGBAColor32 Marker, RGBAColor32 Ink);

    private static LabelPalette LabelPaletteFor(ColorMode mode, bool light) => (mode, light) switch
    {
        (ColorMode.Sgr16, false) => new("dark", SgrColor.Black.ToRgba(), SgrColor.BrightGreen.ToRgba(), SgrColor.Blue.ToRgba(),
            SgrColor.BrightWhite.ToRgba(), SgrColor.BrightWhite.ToRgba()),
        (ColorMode.Sgr16, true) => new("light", SgrColor.BrightWhite.ToRgba(), SgrColor.Blue.ToRgba(), SgrColor.White.ToRgba(),
            SgrColor.Black.ToRgba(), SgrColor.Black.ToRgba()),
        (_, false) => new("dark", Rgb(0x1e, 0x1e, 0x2e), Rgb(0xd9, 0x77, 0x57), Rgb(0x3a, 0x3a, 0x4c), Rgb(0xff, 0xff, 0xff), Rgb(0xf2, 0xf2, 0xf2)),
        _ => new("light", Rgb(0xfa, 0xfa, 0xfa), Rgb(0xc4, 0x50, 0x2f), Rgb(0xdc, 0xdc, 0xe4), Rgb(0x1a, 0x1a, 0x1a), Rgb(0x1a, 0x1a, 0x1a)),
    };

    private sealed record LabelCase(string Key, double Fraction, double? Marker, string Label);

    /// <summary>#130's three: on the fill, across the fill's edge (one whole cell and a quarter), on the track at 0 %.</summary>
    private static LabelCase[] LabelCases(int width)
    {
        var straddle = 1.25 / width;
        return
        [
            new("on the fill", 0.62, 0.4, "62%"),
            new("straddling the edge", straddle, null, $"{Math.Round(straddle * 100, MidpointRounding.AwayFromZero)}%"),
            new("on the track at 0 %", 0, null, "0%"),
        ];
    }

    /// <summary>The status line's bars: the pace marker in the first cell, a label pushed to the fill's edge, a label past a marker on the fill.</summary>
    private static readonly LabelCase[] ShadeCases =
    [
        new("4 %, marker in the first cell", 0.04, 0.0, "4%"),
        new("25 %, marker in the 7th cell", 0.25, 0.6, "25%"),
        new("62 %, marker on the fill", 0.62, 0.4, "62%"),
        new("97 %, marker on the fill", 0.97, 0.8, "97%"),
    ];

    private sealed record LabelMeasure(string What, RGBAColor32 Ink, RGBAColor32 Background, bool Judged)
    {
        public double Ratio => RGBAColor32.ContrastRatio(Ink, Background);
    }

    /// <summary>What a recorded background is: the fill, the track, or the track mixed n/8 toward the fill (7.1, TrueColor's edge cell).</summary>
    private static string UnderName(RGBAColor32 background, LabelPalette p)
    {
        if (background == p.Fill)
        {
            return "the fill";
        }

        if (background == p.Track)
        {
            return "the track";
        }

        for (var n = 1; n < 8; n++)
        {
            if (background == RGBAColor32.Mix(p.Track, p.Fill, n / 8f))
            {
                return $"the track mixed {n}/8 toward the fill";
            }
        }

        return "an unknown colour (wrong)";
    }

    private static (string Row, List<LabelMeasure> Measures) RenderLabel(int width, ColorMode mode, LabelPalette p, LabelCase c, CellMeterTrack form)
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, 1);
        var viewport = new CellBufferViewport(buffer, width, 1, mode);
        // The shade track as the status line draws it: the ░ in the fill's own colour.
        var (fill, track) = form == CellMeterTrack.Shade
            ? (new VtStyle(p.Fill, default), new VtStyle(p.Fill, p.Fill))
            : (new VtStyle(p.Fill, p.Track), new VtStyle(p.Track, p.Track));
        CellMeter.Paint(viewport, new Rect<int>(0, 0, width, 1), c.Fraction, c.Marker, fill, track,
            new VtStyle(p.Marker, default), c.Label, new VtStyle(p.Ink, default), form);
        var cells = Enumerable.Range(0, width).Select(x => buffer.BackAt(x, 0)).ToList();
        var row = string.Concat(cells.Select(x => x.Glyph));
        var start = row.IndexOf(c.Label, StringComparison.Ordinal);
        var measures = new List<LabelMeasure>();
        for (var k = 0; start >= 0 && k < c.Label.Length; k++)
        {
            var cell = cells[start + k];
            var bare = cell.Style.Background.Alpha == 0;
            var under = bare ? "the terminal's background (the palette's screen)" : UnderName(cell.Style.Background, p);
            measures.Add(new LabelMeasure($"{c.Key}: '{c.Label[k]}' on {under}", cell.Style.Foreground,
                bare ? p.Screen : cell.Style.Background, Judged: !bare));
        }

        return (row, measures);
    }

    public static TheoryData<int, ColorMode, bool> LabelFrames()
    {
        var data = new TheoryData<int, ColorMode, bool>();
        foreach (var width in new[] { 12, 40 })
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor })
        foreach (var light in new[] { false, true })
            data.Add(width, mode, light);
        return data;
    }

    [Theory]
    [MemberData(nameof(LabelFrames))]
    public void EveryLabelCell_Clears45_OnWhatLiesUnderIt(int width, ColorMode mode, bool light)
    {
        var p = LabelPaletteFor(mode, light);
        foreach (var c in LabelCases(width))
        {
            var (row, measures) = RenderLabel(width, mode, p, c, CellMeterTrack.Background);
            measures.Count.ShouldBe(c.Label.Length, $"the label '{c.Label}' is drawn whole: {row}");
            foreach (var m in measures)
            {
                m.Ratio.ShouldBeGreaterThanOrEqualTo(4.5, $"{m.What}: {Hex(m.Ink)} on {Hex(m.Background)} at {width} {mode} {p.Name}");
            }
        }
    }

    [Theory]
    [InlineData(ColorMode.Sgr16, false)]
    [InlineData(ColorMode.Sgr16, true)]
    [InlineData(ColorMode.TrueColor, false)]
    [InlineData(ColorMode.TrueColor, true)]
    public void TheShadeTrack_LabelCellsOnTheFill_Clear45(ColorMode mode, bool light)
    {
        var p = LabelPaletteFor(mode, light);
        foreach (var c in ShadeCases)
        {
            var (row, measures) = RenderLabel(10, mode, p, c, CellMeterTrack.Shade);
            measures.Count.ShouldBe(c.Label.Length, $"the label '{c.Label}' is drawn whole: {row}");
            foreach (var m in measures.Where(m => m.Judged))
            {
                m.Ratio.ShouldBeGreaterThanOrEqualTo(4.5, $"{m.What}: {Hex(m.Ink)} on {Hex(m.Background)} {mode} {p.Name}");
            }
        }
    }

    private static void AppendLabelTable(StringBuilder sb, IEnumerable<LabelMeasure> measures)
    {
        sb.Append("| label cell | ink | background | ratio | threshold |\n|---|---|---|---|---|\n");
        foreach (var m in measures)
        {
            sb.Append(CultureInfo.InvariantCulture,
                $"| {m.What} | {Hex(m.Ink)} | {Hex(m.Background)} | {m.Ratio:0.00} | {(m.Judged ? "4.5" : "not judged")} |\n");
        }
    }

    private static void AppendLabelCaptures(StringBuilder sb)
    {
        sb.Append("\n## Labels (#130)\n\nThe value written inside the bar, on the fill, across the fill's edge and on the track at 0 %, ")
          .Append("at 12 and 40 cells, in Sgr16 and TrueColor, in a dark and a light palette (background track). Each label cell's ")
          .Append("text colour is listed against what lies under it.\n");
        foreach (var width in new[] { 12, 40 })
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor })
        foreach (var light in new[] { false, true })
        {
            var p = LabelPaletteFor(mode, light);
            var frames = LabelCases(width).Select(c => RenderLabel(width, mode, p, c, CellMeterTrack.Background)).ToList();
            sb.Append($"\n### {width} cells, {mode}, {p.Name} palette\n\n```\n");
            foreach (var (row, _) in frames)
            {
                sb.Append(row.TrimEnd()).Append('\n');
            }

            sb.Append("```\n\n");
            AppendLabelTable(sb, frames.SelectMany(f => f.Measures));
        }

        sb.Append("\n## Shade track (5.50)\n\nThe status line's usage bars, 10 cells: ░ track in the fill's own colour on the terminal's ")
          .Append("background. A label cell on the fill is judged at 4.5:1; one on the track takes the track's colour on a background the ")
          .Append("terminal chooses, so it is listed against the palette's screen colour and not judged.\n");
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor })
        foreach (var light in new[] { false, true })
        {
            var p = LabelPaletteFor(mode, light);
            var frames = ShadeCases.Select(c => RenderLabel(10, mode, p, c, CellMeterTrack.Shade)).ToList();
            sb.Append($"\n### {mode}, {p.Name} palette\n\n```\n");
            foreach (var (row, _) in frames)
            {
                sb.Append(row.TrimEnd()).Append('\n');
            }

            sb.Append("```\n\n");
            AppendLabelTable(sb, frames.SelectMany(f => f.Measures));
            AppendShadeMarkerTable(sb, mode, p);
        }
    }

    /// <summary>
    /// The marker cells the shade cases put on the fill (5.52): it never takes the colour the label takes there. The
    /// last column says which rule decided the colour, since a marker is not held to a threshold the way a label is:
    /// the caller's colour is kept at 3:1 or better, and under that the next best is taken even when it is under 3:1 too.
    /// </summary>
    private static void AppendShadeMarkerTable(StringBuilder sb, ColorMode mode, LabelPalette p)
    {
        sb.Append("\n| marker on the fill | ink | background | ratio | colour |\n|---|---|---|---|---|\n");
        foreach (var c in ShadeCases)
        {
            var buffer = new CellBuffer { ColorMode = mode };
            buffer.Resize(10, 1);
            var viewport = new CellBufferViewport(buffer, 10, 1, mode);
            CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), c.Fraction, c.Marker, new VtStyle(p.Fill, default), new VtStyle(p.Fill, p.Fill),
                new VtStyle(p.Marker, default), c.Label, new VtStyle(p.Ink, default), CellMeterTrack.Shade);
            for (var x = 0; x < 10; x++)
            {
                var cell = buffer.BackAt(x, 0);
                if (cell.Glyph == '\u2503' && cell.Style.Background.Alpha != 0)
                {
                    var ink = cell.Style.Foreground;
                    var under = cell.Style.Background;
                    var callerRatio = RGBAColor32.ContrastRatio(p.Marker, under);
                    var decided = callerRatio >= 3.0
                        ? Hex(ink) == Hex(p.Marker) ? "the caller's, 3:1 met" : "replaced, though the caller's met 3:1 (wrong)"
                        : string.Create(CultureInfo.InvariantCulture,
                            $"next best: the caller's {Hex(p.Marker)} is {callerRatio:0.00}, under 3:1, so the most contrasting that is not the label's colour");
                    sb.Append(CultureInfo.InvariantCulture,
                        $"| {c.Key} | {Hex(ink)} | {Hex(under)} | {RGBAColor32.ContrastRatio(ink, under):0.00} | {decided} |\n");
                }
            }
        }
    }

    /// <summary>The cases of #154: a label over the fill's edge cell at 3 7 12 15 18 22 26 29 %, and 47 % with the pace at 45 %, which puts the marker on the edge cell.</summary>
    private static readonly LabelCase[] EdgeMixCases =
    [
        new("3 %", 0.03, null, "3%"), new("7 %", 0.07, null, "7%"), new("12 %", 0.12, null, "12%"), new("15 %", 0.15, null, "15%"),
        new("18 %", 0.18, null, "18%"), new("22 %", 0.22, null, "22%"), new("26 %", 0.26, null, "26%"), new("29 %", 0.29, null, "29%"),
        new("47 %, pace at 45 %", 0.47, 0.45, "47%"),
    ];

    private static void AppendEdgeMixCaptures(StringBuilder sb)
    {
        sb.Append("\n## Edge mix (7.1, #154)\n\n10 cells, TrueColor, background track. The cell on the fill's edge takes the track mixed toward the fill ")
          .Append("by the eighths covered, so 22 % and 12 % no longer read as two cells and one; each case lists its edge cell. A label is judged at ")
          .Append("4.5:1, a marker at 3:1.\n");
        foreach (var light in new[] { false, true })
        {
            var p = LabelPaletteFor(ColorMode.TrueColor, light);
            sb.Append($"\n### {p.Name} palette\n\n```\n");
            var rows = new List<(LabelCase Case, int Edge, RGBAColor32 Ink, RGBAColor32 Background, char Glyph)>();
            foreach (var c in EdgeMixCases)
            {
                var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
                buffer.Resize(10, 1);
                var viewport = new CellBufferViewport(buffer, 10, 1, ColorMode.TrueColor);
                CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), c.Fraction, c.Marker, new VtStyle(p.Fill, p.Track), new VtStyle(p.Track, p.Track),
                    new VtStyle(p.Marker, default), c.Label, new VtStyle(p.Ink, default));
                sb.Append(string.Concat(Enumerable.Range(0, 10).Select(x => buffer.BackAt(x, 0).Glyph)).TrimEnd()).Append('\n');
                var edge = (int)Math.Round(c.Fraction * 80, MidpointRounding.AwayFromZero) / 8;
                var cell = buffer.BackAt(edge, 0);
                rows.Add((c, edge, cell.Style.Foreground, cell.Style.Background, cell.Glyph));
            }

            sb.Append("```\n\n| case | edge cell | glyph | ink | background | ratio | threshold |\n|---|---|---|---|---|---|---|\n");
            foreach (var (c, edge, ink, bg, glyph) in rows)
            {
                var isMarker = glyph == '\u2503';
                sb.Append(CultureInfo.InvariantCulture,
                    $"| {c.Key} | {edge} ({UnderName(bg, p)}) | {glyph} | {Hex(ink)} | {Hex(bg)} | {RGBAColor32.ContrastRatio(ink, bg):0.00} | {(isMarker ? "3.0" : "4.5")} |\n");
            }
        }
    }

    [Fact]
    public void TheEdgeMixCases_ClearTheirThresholds()
    {
        foreach (var light in new[] { false, true })
        {
            var p = LabelPaletteFor(ColorMode.TrueColor, light);
            foreach (var c in EdgeMixCases)
            {
                var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
                buffer.Resize(10, 1);
                var viewport = new CellBufferViewport(buffer, 10, 1, ColorMode.TrueColor);
                CellMeter.Paint(viewport, new Rect<int>(0, 0, 10, 1), c.Fraction, c.Marker, new VtStyle(p.Fill, p.Track), new VtStyle(p.Track, p.Track),
                    new VtStyle(p.Marker, default), c.Label, new VtStyle(p.Ink, default));
                var edge = (int)Math.Round(c.Fraction * 80, MidpointRounding.AwayFromZero) / 8;
                var cell = buffer.BackAt(edge, 0);
                var threshold = cell.Glyph == '\u2503' ? 3.0 : 4.5;
                ((double)RGBAColor32.ContrastRatio(cell.Style.Foreground, cell.Style.Background))
                    .ShouldBeGreaterThanOrEqualTo(threshold, $"{c.Key} {p.Name}: edge cell {edge}");
            }
        }
    }

    [Fact]
    public void Capture_IsTheGolden()
    {
        var actual = Capture();
        var expected = File.Exists(GoldenPath) ? File.ReadAllLines(GoldenPath) : [];
        var rendered = actual.Split('\n');
        if (!expected.SequenceEqual(rendered.Length > 0 && rendered[^1].Length == 0 ? rendered[..^1] : rendered))
        {
            var actualPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeter.capture.actual.md");
            File.WriteAllText(actualPath, actual);
            Assert.Fail($"the meter and gauge capture no longer matches the golden; today's capture is in {actualPath}");
        }
    }

    private static string Capture()
    {
        var sb = new StringBuilder();
        sb.Append("# CellMeter and CellGauge capture\n\n");
        sb.Append("Claude Code's /usage screen (two meters, number beside, caption below) and TianWen's Az/Alt gauge rows, ")
          .Append("painted by `CellMeterCaptureTests`. Each section is one width x colour mode x caption; the table lists the ")
          .Append("colours the buffer recorded and their WCAG contrast ratio.\n");
        foreach (var width in new[] { 40, 100 })
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.TrueColor })
        foreach (var caption in new[] { "short", "long" })
        {
            var f = Render(width, mode, caption);
            sb.Append($"\n## {width} cells, {mode}, {caption} caption\n\n```\n");
            foreach (var row in f.Rows)
            {
                sb.Append(row.TrimEnd()).Append('\n');
            }
            sb.Append("```\n\n| pair | ink | background | ratio | threshold |\n|---|---|---|---|---|\n");
            foreach (var m in f.Measures)
            {
                sb.Append(CultureInfo.InvariantCulture, $"| {m.What} | {Hex(m.A)} | {Hex(m.B)} | {m.Ratio:0.00} | {m.Threshold:0.0} |\n");
            }
        }
        sb.Append("\n## Marker at the fill edge (10 cells, TrueColor)\n\nThe marker's cell is the fill's edge cell here, so its background is the track mixed toward the fill by the eighths covered (the flip between fill and track at 4/8 is Sgr16's half rule).\n");
        foreach (var light in new[] { false, true })
        foreach (var covered in new[] { 4, 3 })
        {
            var (row, measures) = RenderEdge(light, covered);
            sb.Append($"\n### {(light ? "light" : "dark")} palette, fill covers {covered}/8 of the marker's cell\n\n```\n{row.TrimEnd()}\n```\n\n| pair | ink | background | ratio | threshold |\n|---|---|---|---|---|\n");
            foreach (var m in measures)
            {
                sb.Append(CultureInfo.InvariantCulture, $"| {m.What} | {Hex(m.A)} | {Hex(m.B)} | {m.Ratio:0.00} | {m.Threshold:0.0} |\n");
            }
        }
        AppendLabelCaptures(sb);
        AppendEdgeMixCaptures(sb);
        return sb.ToString();
    }
}
