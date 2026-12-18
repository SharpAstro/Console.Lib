using DIR.Lib;

namespace Console.Lib;

/// <summary>How a <see cref="CellMeter"/> draws its track, and so its fill's edge.</summary>
public enum CellMeterTrack : byte
{
    /// <summary>
    /// The track is a background colour, and the fill's edge is an eighth block (U+258F..U+2589) of the fill colour on
    /// it: the finest edge, but the track colour must be opaque. 5.49's meter, and the default.
    /// </summary>
    Background,

    /// <summary>
    /// The track is a light shade ░ (U+2591) in the track colour on the terminal's own background, and the fill's edge
    /// is a quarter shade in the fill colour: ░ ▒ ▓ for one, two and three quarters of a cell. No cell needs a
    /// background colour except where a marker or label sits on the fill, so the bar reads on a dark and a light palette
    /// alike in the theme's own 16 colours, where a background track needs an opaque colour chosen for one palette. The
    /// edge is a quarter of a cell rather than an eighth because an eighth block leaves the rest of its cell as bare
    /// terminal background, which beside the dotted track reads as a gap; a shade fades into it. The usage bars of the
    /// owner's Claude Code status line, moved in (5.50).
    /// </summary>
    Shade,
}

/// <summary>
/// A cell progress bar: a fraction (0..1) over a width in cells, with an optional pace marker and an optional label.
/// <para>
/// <b>Fill.</b> The edge is rounded to an eighth of a cell (<c>round(fraction * width * 8)</c>). Each whole
/// cell is the full block U+2588 in the fill colour over the track background, so the bar still reads under
/// <see cref="ColorMode.None"/>; the remainder is the left-eighth block U+258F..U+2589 (fill foreground, track
/// background); the rest is a space on the track background. The fraction is clamped to 0..1 and NaN reads as 0.
/// (Under <see cref="CellMeterTrack.Shade"/> the track and the edge are drawn otherwise: see there and below.)
/// </para>
/// <para>
/// <b>Marker.</b> When a marker fraction is given, the cell holding <c>marker * width</c> (clamped to
/// [0, width - 1], so it stays inside the bar at 0 and at 1) is drawn as U+2503 (heavy vertical), on its own
/// cell so it does not depend on colour. That cell drops the fill's eighth when they share a cell. Its
/// background is what lies under it: the fill colour when the fill covers at least half of that cell, else the
/// track. Its foreground is the caller's marker colour unless that has under 3:1 contrast against that
/// background, in which case it is the other of the two (the track colour on the fill, the fill colour on the
/// track), so the marker reads on both whenever the fill reads against the track. On the fill (5.52) the track colour
/// is passed over when it is the label's colour there: the more contrasting of black and white that is not takes its place.
/// </para>
/// <para>
/// <b>Edge mix (7.1).</b> Under <see cref="ColorMode.TrueColor"/> the fill's edge cell is the exception to the half rule:
/// with the fill and track colours both stated, a marker or label cell there has as background the track mixed toward
/// the fill by the eighths covered (<c>RGBAColor32.Mix(track, fill, rest / 8f)</c>), because where a glyph takes the edge
/// cell the eighth block is lost and the colour has to carry the edge (22 % and 12 % read as two cells and one). A marker
/// there keeps the caller's colour at 3:1 on the mix, else takes the more contrasting of black and white. Under Sgr16 a
/// mix is none of the 16 slots and would be snapped, so the half rule stays; the Shade track has no track background to
/// mix, and <see cref="ColorMode.None"/> states no colour.
/// </para>
/// <para>
/// <b>Label</b> (5.50, optional: no label paints exactly as 5.49, bar and marker fallback aside, see Marker). The value as text inside the bar, "33%", since a
/// bar alone cannot tell 90 % from 97 %. One character per cell, so a label of characters that are not one column
/// wide (<see cref="VtText.RuneWidth"/>) is not drawn, nor one longer than the bar. It starts on the bar's first cell;
/// if the marker falls inside that span it goes just past the marker; where it fits nowhere clear of the marker it is
/// not drawn, rather than cut. Each label cell keeps what lies under it, by the marker's one rule (the fill colour where
/// the fill covers at least half of the cell, else the track; the mix on the edge cell under TrueColor, 7.1), and its glyph gives way to the label's character as the
/// fill's edge gives way to the marker. Its text colour is the label style's foreground where that has at least 4.5:1
/// against the cell, else whichever of the fill colour, the track colour, black and white has the most, so a label
/// across the fill's edge can change colour there and read on both sides. One of black and white always clears 4.5:1.
/// No bold: Windows Terminal draws a bold 16-colour foreground as its bright variant, too pale to read in a light
/// palette (One Half Light's bright green and yellow).
/// </para>
/// <para>
/// <b>Shade track</b> (<see cref="CellMeterTrack.Shade"/>, 5.50). Whole cells are U+2588 in the fill colour on the
/// terminal's background; the edge is rounded to a quarter cell (<c>round(fraction * width * 4)</c>) and drawn as
/// ░ ▒ ▓; the track is ░ in the track colour (the track style's background, drawn as the glyph's colour). "On the fill"
/// means at least two quarters covered. The marker on the fill has the fill colour as background and the marker
/// colour at 3:1 or better, else the most contrasting of the fill colour, the track colour, black and white that is not
/// the colour a label takes on the fill (5.52; resolved for a fill cell whether or not a label is drawn, so the marker
/// never changes with the label). A marker in the label's colour beside it reads as a second item, "55%" then the bar,
/// not a mark on the bar; the next best may be under 3:1. On the track it has no background
/// and the marker colour (the track colour if the marker style states none). A label goes on the fill if its whole span lies on whole cells (from the first
/// cell, else just past the marker); else on the track, one plain ░ past the fill and the marker, so it reads as sitting
/// in the track rather than as a caption pressed against the fill; else at the first span clear of the marker from the
/// fill's edge (never the first cell), touching what is before it. On the fill its colour follows the label rule above;
/// on the track it takes the track colour, as the ░ cells around it do. On the track nothing is judged unless the
/// viewport's palette knows the terminal's background (below); then a marker under 3:1 on it takes the most
/// contrasting of the track colour, black and white, and a label under 4.5:1 the most contrasting of the fill colour,
/// the track colour, black and white.
/// </para>
/// <para>
/// <b>Contrast is judged on the colours the terminal shows</b> (5.51): the viewport's <see cref="ITerminalViewport.Palette"/>.
/// Under <see cref="ColorMode.Sgr16"/> a colour is written as its nearest nominal colour, since the escape names one of
/// the 16 slots, and judged as the terminal's palette shows that slot: Windows Terminal's Campbell shows yellow as
/// #C19C00, where black text (slot Black, #0C0C0C) has 7.5:1, not the nominal #AA5500, where it has 4.0:1. With
/// <see cref="TerminalPalette.Nominal"/>, the default, the two are the same and the meter paints as in 5.50. An
/// <see cref="TerminalPaletteSource.Assumed"/> palette (what <see cref="TerminalPalette.FromEnvironment"/> returns where
/// the terminal's colours are not known) judges the fill on Campbell's 16 colours and nothing on the track, as it has no
/// background.
/// </para>
/// <para>
/// <b>Glyph coverage</b> (checked 2026-12-12 with fontTools against C:\Windows\Fonts): Cascadia Mono and
/// Cascadia Code have every glyph used. Consolas lacks the eighth blocks U+2589..U+258F (it has U+2588 and
/// U+2503). Lucida Console and Courier New lack the eighth blocks and U+2503; the terminal substitutes
/// another face for them, so there the edge may look off, and the marker falls back to a substituted glyph.
/// </para>
/// <para>
/// <b>The track needs a real background colour</b> (under <see cref="CellMeterTrack.Background"/>). The eighth-block
/// edge is the fill foreground over the track background; a track style with no background (alpha 0, the terminal
/// default, or <see cref="ColorMode.None"/>) leaves the empty part of the edge cell as bare terminal background, a gap
/// between fill and track, and a track that cannot be seen. Give the track an opaque colour, or use
/// <see cref="CellMeterTrack.Shade"/>.
/// </para>
/// <para>
/// <b>The marker means an even pace</b>: where the bar would be if the window were spent at a steady rate. A caller
/// that also colours the fill by severity should derive the marker and the colour from the same model, so that
/// "fill past the marker" and "red" always agree.
/// </para>
/// Colours come only from the caller's styles. The static <c>Paint</c> serves a Layout Fill leaf (<c>drawFill</c>), the
/// <see cref="CellMeter"/> widget, and a line built as a string (paint into a <see cref="LineViewport"/>).
/// </summary>
public class CellMeter(ITerminalViewport viewport) : Widget(viewport)
{
    /// <summary>Under this contrast the marker swaps to a fallback colour that is not the label's colour on the fill (5.52).</summary>
    private const double MarkerContrast = 3.0;

    /// <summary>Under this contrast a label cell's text takes the most contrasting of fill, track, black and white.</summary>
    private const double LabelContrast = 4.5;

    private static readonly RGBAColor32 BlackC = new(0x00, 0x00, 0x00, 0xff);
    private static readonly RGBAColor32 WhiteC = new(0xff, 0xff, 0xff, 0xff);

    /// <summary>The shade track's edge glyph, by quarters of the cell filled (0 is never drawn).</summary>
    private const string Shades = " ░▒▓";

    private double _fraction;
    private double? _marker;
    private VtStyle _fill;
    private VtStyle _track;
    private VtStyle _markerStyle;
    private string? _label;
    private VtStyle _labelStyle;
    private CellMeterTrack _trackForm;

    public CellMeter Fraction(double fraction) { _fraction = fraction; return this; }

    /// <summary>The pace marker's position, or null for none.</summary>
    public CellMeter Marker(double? marker) { _marker = marker; return this; }

    /// <summary>Fill style: its foreground is the fill colour.</summary>
    public CellMeter Fill(VtStyle style) { _fill = style; return this; }

    /// <summary>Track style: its background is the track colour (drawn as the ░'s colour under <see cref="CellMeterTrack.Shade"/>).</summary>
    public CellMeter Track(VtStyle style) { _track = style; return this; }

    /// <summary>Marker style: its foreground is the preferred marker colour.</summary>
    public CellMeter MarkerStyle(VtStyle style) { _markerStyle = style; return this; }

    /// <summary>The label written inside the bar, such as "33%", or null for none (see <see cref="CellMeter"/>).</summary>
    public CellMeter Label(string? label) { _label = label; return this; }

    /// <summary>Label style: its foreground is the preferred text colour.</summary>
    public CellMeter LabelStyle(VtStyle style) { _labelStyle = style; return this; }

    /// <summary>How the track is drawn: a background colour (the default) or a ░ shade.</summary>
    public CellMeter TrackForm(CellMeterTrack form) { _trackForm = form; return this; }

    public override void Render()
    {
        var (w, h) = Viewport.Size;
        Paint(Viewport, new Rect<int>(0, 0, w, h), _fraction, _marker, _fill, _track, _markerStyle, _label, _labelStyle, _trackForm);
    }

    /// <summary>
    /// Paints the meter into <paramref name="rect"/>, every row of it, clipped to the viewport. Paints nothing at width 0.
    /// Only the fill style's foreground, the track style's background and the marker style's foreground are read.
    /// </summary>
    public static void Paint(ITerminalViewport viewport, Rect<int> rect, double fraction, double? marker,
        VtStyle fill, VtStyle track, VtStyle markerStyle)
        => Paint(viewport, rect, fraction, marker, fill, track, markerStyle, label: null);

    /// <summary>
    /// Paints the meter into <paramref name="rect"/>, every row of it, clipped to the viewport, with an optional
    /// <paramref name="label"/> and the track drawn as <paramref name="trackForm"/> (see <see cref="CellMeter"/>).
    /// Paints nothing at width 0. Only the fill style's foreground, the track style's background, and the marker and
    /// label styles' foregrounds are read. With no label and the background track it paints what the 5.49 overload does.
    /// </summary>
    public static void Paint(ITerminalViewport viewport, Rect<int> rect, double fraction, double? marker,
        VtStyle fill, VtStyle track, VtStyle markerStyle, string? label, VtStyle labelStyle = default,
        CellMeterTrack trackForm = CellMeterTrack.Background)
    {
        var width = rect.Right - rect.X;
        if (width <= 0)
        {
            return;
        }

        var judge = new Judge(viewport.Palette, viewport.ColorMode);
        var cells = trackForm == CellMeterTrack.Shade
            ? ShadeCells(width, fraction, marker, fill, track, markerStyle, label, labelStyle, judge)
            : BackgroundCells(width, fraction, marker, fill, track, markerStyle, label, labelStyle, judge);
        CellRows.Write(viewport, rect, i => cells[i]);
    }

    /// <summary>
    /// Colours as written and as shown. Under Sgr16 a colour is written as its nearest of the 16 nominal colours (the
    /// escape names a slot), and the terminal shows its palette's colour for that slot, so contrast is judged on
    /// <see cref="TerminalPalette.Shown"/> while the cells keep the written colour. With
    /// <see cref="TerminalPalette.Nominal"/> the two are the same, which is how the meter judged before 5.51.
    /// </summary>
    private readonly struct Judge(TerminalPalette palette, ColorMode mode)
    {
        public ColorMode Mode => mode;

        /// <summary>The terminal's background where a cell states none, when it is known.</summary>
        public RGBAColor32? Screen => palette.Background;

        /// <summary>The colour as an escape in this mode carries it.</summary>
        public RGBAColor32 Written(RGBAColor32 c)
            => mode == ColorMode.Sgr16 && c.Alpha != 0 ? SgrColorExtensions.NearestSgrColor(c).ToRgba() : c;

        /// <summary>Contrast of two written colours, as the terminal shows them.</summary>
        public double Contrast(RGBAColor32 a, RGBAColor32 b)
            => RGBAColor32.ContrastRatio(palette.Shown(a, mode), palette.Shown(b, mode));

        /// <summary>Contrast of a written colour on the terminal's own background.</summary>
        public double ContrastOn(RGBAColor32 ink, RGBAColor32 screen) => RGBAColor32.ContrastRatio(palette.Shown(ink, mode), screen);

        /// <summary>Black and white as written in this mode.</summary>
        public RGBAColor32 Black => Written(BlackC);

        /// <inheritdoc cref="Black"/>
        public RGBAColor32 White => Written(WhiteC);
    }

    private static (string Pen, char Glyph)[] BackgroundCells(int width, double fraction, double? marker,
        VtStyle fill, VtStyle track, VtStyle markerStyle, string? label, VtStyle labelStyle, Judge judge)
    {
        var mode = judge.Mode;
        var fillColor = judge.Written(fill.Foreground);
        var trackColor = judge.Written(track.Background);

        var eighths = (int)Math.Round(Clamp01(fraction) * width * 8, MidpointRounding.AwayFromZero);
        var whole = eighths / 8;
        var rest = eighths % 8;

        var fillPen = new VtStyle(fillColor, trackColor).Apply(mode);
        var trackPen = new VtStyle(trackColor, trackColor).Apply(mode);
        var cells = new (string Pen, char Glyph)[width];
        for (var i = 0; i < width; i++)
        {
            cells[i] = i < whole ? (fillPen, '\u2588')
                : i == whole && rest > 0 ? (fillPen, BlockGlyphs.LeftEighths(rest))
                : (trackPen, ' ');
        }

        var markerCell = MarkerCell(marker, width);
        if (markerCell >= 0)
        {
            var (bg, mixed) = UnderCell(judge, eighths, markerCell, fillColor, trackColor);
            var preferred = judge.Written(markerStyle.Foreground);
            var passes = judge.Contrast(preferred, bg) >= MarkerContrast;
            RGBAColor32 fg;
            if (mixed)
            {
                // A colour that is neither fill nor track: the caller's at 3:1, else the more contrasting of black and white.
                fg = passes ? preferred : MostContrasting(judge, bg, judge.Black, judge.White);
            }
            else
            {
                var onFill = bg.Equals(fillColor);
                var other = onFill ? trackColor : fillColor;
                fg = passes ? preferred : other;
                if (!passes && onFill && fg.Equals(LabelInk(judge, judge.Written(labelStyle.Foreground), fillColor, fillColor, trackColor)))
                {
                    // The track is the label's colour on the fill: the more contrasting of black and white that is not.
                    fg = MostContrastingExcept(judge, fillColor, fg, judge.Black, judge.White);
                }
            }

            cells[markerCell] = (new VtStyle(fg, bg).Apply(mode), '\u2503');
        }

        var at = PlaceLabel(label, width, markerCell, CellMeterTrack.Background, whole, trackStart: 0);
        if (at >= 0)
        {
            var ink = judge.Written(labelStyle.Foreground);
            for (var k = 0; k < label!.Length; k++)
            {
                var (bg, _) = UnderCell(judge, eighths, at + k, fillColor, trackColor);
                cells[at + k] = (new VtStyle(LabelInk(judge, ink, bg, fillColor, trackColor), bg).Apply(mode), label[k]);
            }
        }

        return cells;
    }

    /// <summary>
    /// The background under a marker or label cell (the one rule for both). Under TrueColor, on the fill's edge cell (cell
    /// whole, rest above 0) with the track and fill colours both stated, it is the track mixed toward the fill by the
    /// eighths covered (7.1), since the glyph there takes the place of the eighth block and the colour must carry the
    /// edge. Otherwise the half rule: the fill where it covers at least half the cell, else the track (Sgr16 would snap
    /// a mix to one of 16 slots, so it keeps this).
    /// </summary>
    private static (RGBAColor32 Background, bool Mixed) UnderCell(Judge judge, int eighths, int cell, RGBAColor32 fill, RGBAColor32 track)
    {
        var covered = Covered(eighths, cell, 8);
        if (judge.Mode == ColorMode.TrueColor && covered is > 0 and < 8 && fill.Alpha != 0 && track.Alpha != 0)
        {
            return (RGBAColor32.Mix(track, fill, covered / 8f), true);
        }

        return (covered >= 4 ? fill : track, false);
    }

    private static (string Pen, char Glyph)[] ShadeCells(int width, double fraction, double? marker,
        VtStyle fill, VtStyle track, VtStyle markerStyle, string? label, VtStyle labelStyle, Judge judge)
    {
        var mode = judge.Mode;
        var fillColor = judge.Written(fill.Foreground);
        var trackColor = judge.Written(track.Background);

        var quarters = (int)Math.Round(Clamp01(fraction) * width * 4, MidpointRounding.AwayFromZero);
        var whole = quarters / 4;
        var part = quarters % 4;

        // No background: the terminal's own shows between the shade's dots, on a dark and a light palette alike.
        var fillPen = new VtStyle(fillColor, default).Apply(mode);
        var trackPen = new VtStyle(trackColor, default).Apply(mode);
        var cells = new (string Pen, char Glyph)[width];
        for (var i = 0; i < width; i++)
        {
            cells[i] = i < whole ? (fillPen, '\u2588')
                : i == whole && part > 0 ? (fillPen, Shades[part])
                : (trackPen, '\u2591');
        }

        var markerCell = MarkerCell(marker, width);
        if (markerCell >= 0)
        {
            var preferred = judge.Written(markerStyle.Foreground);
            VtStyle pen;
            if (Covered(quarters, markerCell, 4) >= 2)
            {
                // The label's colour on the fill, whether or not a label is drawn: the marker never takes it.
                var labelOnFill = LabelInk(judge, judge.Written(labelStyle.Foreground), fillColor, fillColor, trackColor);
                var fg = preferred.Alpha != 0 && judge.Contrast(preferred, fillColor) >= MarkerContrast
                    ? preferred
                    : MostContrastingExcept(judge, fillColor, labelOnFill, fillColor, trackColor, judge.Black, judge.White);
                pen = new VtStyle(fg, fillColor);
            }
            else
            {
                // On the track the terminal's background is under it: judged when the palette knows it.
                var wanted = preferred.Alpha != 0 ? preferred : trackColor;
                var fg = judge.Screen is not { } screen || judge.ContrastOn(wanted, screen) >= MarkerContrast
                    ? wanted
                    : MostContrastingOnScreen(judge, screen, trackColor, judge.Black, judge.White);
                pen = new VtStyle(fg, default);
            }

            cells[markerCell] = (pen.Apply(mode), '\u2503');
        }

        var at = PlaceLabel(label, width, markerCell, CellMeterTrack.Shade, whole, trackStart: whole + (part > 0 ? 1 : 0));
        if (at >= 0)
        {
            var ink = judge.Written(labelStyle.Foreground);
            for (var k = 0; k < label!.Length; k++)
            {
                VtStyle pen;
                if (Covered(quarters, at + k, 4) >= 2)
                {
                    pen = new VtStyle(LabelInk(judge, ink, fillColor, fillColor, trackColor), fillColor);
                }
                else
                {
                    // On the track: the track's colour, as the ░ around it, unless the palette knows the background
                    // and the track's colour has under 4.5:1 on it.
                    var fg = judge.Screen is not { } screen || judge.ContrastOn(trackColor, screen) >= LabelContrast
                        ? trackColor
                        : MostContrastingOnScreen(judge, screen, fillColor, trackColor, judge.Black, judge.White);
                    pen = new VtStyle(fg, default);
                }

                cells[at + k] = (pen.Apply(mode), label[k]);
            }
        }

        return cells;
    }

    /// <summary>
    /// Where <paramref name="label"/> starts, or -1 where it is not drawn (see <see cref="CellMeter"/>). Under the shade
    /// track, <paramref name="whole"/> is the cells the fill covers whole and <paramref name="trackStart"/> the first cell
    /// past the fill's edge.
    /// </summary>
    private static int PlaceLabel(string? label, int width, int markerCell, CellMeterTrack form, int whole, int trackStart)
    {
        if (string.IsNullOrEmpty(label) || label.Length > width || !OneColumnEach(label))
        {
            return -1;
        }

        var length = label.Length;
        bool Clear(int from) => from >= 0 && from + length <= width && (markerCell < from || markerCell >= from + length);

        if (form == CellMeterTrack.Background)
        {
            // The first cell; else just past the marker. (#130's third rule, directly before the marker, cannot hold
            // once the first has failed: that failed because the marker is inside the label's first span, so no span
            // ends before it.)
            ReadOnlySpan<int> starts = [0, markerCell + 1];
            foreach (var from in starts)
            {
                if (Clear(from))
                {
                    return from;
                }
            }

            return -1;
        }

        ReadOnlySpan<int> onFill = [0, markerCell + 1];
        foreach (var from in onFill)
        {
            if (Clear(from) && from + length <= whole)
            {
                return from;
            }
        }

        for (var from = trackStart + 1; from + length <= width; from++)
        {
            if (from - 1 != markerCell && Clear(from))
            {
                return from;
            }
        }

        for (var from = Math.Max(trackStart, 1); from + length <= width; from++)
        {
            if (Clear(from))
            {
                return from;
            }
        }

        return -1;
    }

    private static bool OneColumnEach(string label)
    {
        foreach (var c in label)
        {
            if (char.IsSurrogate(c) || VtText.RuneWidth(new System.Text.Rune(c)) != 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The label's text colour on <paramref name="background"/>: the preferred colour at 4.5:1, else the most contrasting.</summary>
    private static RGBAColor32 LabelInk(Judge judge, RGBAColor32 preferred, RGBAColor32 background, RGBAColor32 fill, RGBAColor32 track)
        => preferred.Alpha != 0 && judge.Contrast(preferred, background) >= LabelContrast
            ? preferred
            : MostContrasting(judge, background, fill, track, judge.Black, judge.White);

    /// <summary>Of <paramref name="candidates"/>, the one with the most contrast against <paramref name="background"/> as shown.</summary>
    private static RGBAColor32 MostContrasting(Judge judge, RGBAColor32 background, params ReadOnlySpan<RGBAColor32> candidates)
    {
        var best = candidates[0];
        var bestRatio = -1.0;
        foreach (var c in candidates)
        {
            var ratio = judge.Contrast(c, background);
            if (ratio > bestRatio)
            {
                best = c;
                bestRatio = ratio;
            }
        }

        return best;
    }

    /// <summary>
    /// <see cref="MostContrasting"/> leaving out every candidate equal (as written) to <paramref name="excluded"/>; the
    /// first candidate if that leaves none.
    /// </summary>
    private static RGBAColor32 MostContrastingExcept(Judge judge, RGBAColor32 background, RGBAColor32 excluded, params ReadOnlySpan<RGBAColor32> candidates)
    {
        var best = candidates[0];
        var bestRatio = -1.0;
        foreach (var c in candidates)
        {
            if (c.Equals(excluded))
            {
                continue;
            }

            var ratio = judge.Contrast(c, background);
            if (ratio > bestRatio)
            {
                best = c;
                bestRatio = ratio;
            }
        }

        return best;
    }

    /// <summary>Of <paramref name="candidates"/>, the one with the most contrast on the terminal's own background.</summary>
    private static RGBAColor32 MostContrastingOnScreen(Judge judge, RGBAColor32 screen, params ReadOnlySpan<RGBAColor32> candidates)
    {
        var best = candidates[0];
        var bestRatio = -1.0;
        foreach (var c in candidates)
        {
            var ratio = judge.ContrastOn(c, screen);
            if (ratio > bestRatio)
            {
                best = c;
                bestRatio = ratio;
            }
        }

        return best;
    }

    private static int MarkerCell(double? marker, int width)
        => marker is { } m ? Math.Clamp((int)Math.Floor(Clamp01(m) * width), 0, width - 1) : -1;

    /// <summary>How much of <paramref name="cell"/> the fill covers, in <paramref name="perCell"/>ths of a cell.</summary>
    private static int Covered(int units, int cell, int perCell) => Math.Clamp(units - cell * perCell, 0, perCell);

    private static double Clamp01(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
}
