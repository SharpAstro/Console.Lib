using DIR.Lib;

namespace Console.Lib;

/// <summary>
/// A cell progress bar: a fraction (0..1) over a width in cells, with an optional pace marker.
/// <para>
/// <b>Fill.</b> The edge is rounded to an eighth of a cell (<c>round(fraction * width * 8)</c>). Each whole
/// cell is the full block U+2588 in the fill colour over the track background, so the bar still reads under
/// <see cref="ColorMode.None"/>; the remainder is the left-eighth block U+258F..U+2589 (fill foreground, track
/// background); the rest is a space on the track background. The fraction is clamped to 0..1 and NaN reads as 0.
/// </para>
/// <para>
/// <b>Marker.</b> When a marker fraction is given, the cell holding <c>marker * width</c> (clamped to
/// [0, width - 1], so it stays inside the bar at 0 and at 1) is drawn as U+2503 (heavy vertical), on its own
/// cell so it does not depend on colour. That cell drops the fill's eighth when they share a cell. Its
/// background is what lies under it: the fill colour when the fill covers at least half of that cell, else the
/// track. Its foreground is the caller's marker colour unless that has under 3:1 contrast against that
/// background, in which case it is the other of the two (the track colour on the fill, the fill colour on the
/// track), so the marker reads on both whenever the fill reads against the track.
/// </para>
/// <para>
/// <b>Glyph coverage</b> (checked 2026-12-12 with fontTools against C:\Windows\Fonts): Cascadia Mono and
/// Cascadia Code have every glyph used. Consolas lacks the eighth blocks U+2589..U+258F (it has U+2588 and
/// U+2503). Lucida Console and Courier New lack the eighth blocks and U+2503; the terminal substitutes
/// another face for them, so there the edge may look off, and the marker falls back to a substituted glyph.
/// </para>
/// <para>
/// <b>The track needs a real background colour.</b> The eighth-block edge is the fill foreground over the track
/// background; a track style with no background (alpha 0, the terminal default, or <see cref="ColorMode.None"/>)
/// leaves the empty part of the edge cell as bare terminal background, a gap between fill and track, and a
/// track that cannot be seen. Give the track an opaque colour.
/// </para>
/// <para>
/// <b>The marker means an even pace</b>: where the bar would be if the window were spent at a steady rate. A caller
/// that also colours the fill by severity should derive the marker and the colour from the same model, so that
/// "fill past the marker" and "red" always agree.
/// </para>
/// Colours come only from the caller's styles. One static <see cref="Paint"/> serves a Layout Fill leaf
/// (<c>drawFill</c>) and the <see cref="CellMeter"/> widget.
/// </summary>
public class CellMeter(ITerminalViewport viewport) : Widget(viewport)
{
    /// <summary>Under this contrast the marker swaps to the other of fill and track.</summary>
    private const double MarkerContrast = 3.0;

    private double _fraction;
    private double? _marker;
    private VtStyle _fill;
    private VtStyle _track;
    private VtStyle _markerStyle;

    public CellMeter Fraction(double fraction) { _fraction = fraction; return this; }

    /// <summary>The pace marker's position, or null for none.</summary>
    public CellMeter Marker(double? marker) { _marker = marker; return this; }

    /// <summary>Fill style: its foreground is the fill colour.</summary>
    public CellMeter Fill(VtStyle style) { _fill = style; return this; }

    /// <summary>Track style: its background is the track colour.</summary>
    public CellMeter Track(VtStyle style) { _track = style; return this; }

    /// <summary>Marker style: its foreground is the preferred marker colour.</summary>
    public CellMeter MarkerStyle(VtStyle style) { _markerStyle = style; return this; }

    public override void Render()
    {
        var (w, h) = Viewport.Size;
        Paint(Viewport, new Rect<int>(0, 0, w, h), _fraction, _marker, _fill, _track, _markerStyle);
    }

    /// <summary>
    /// Paints the meter into <paramref name="rect"/>, every row of it, clipped to the viewport. Paints nothing at width 0.
    /// Only the fill style's foreground, the track style's background and the marker style's foreground are read.
    /// </summary>
    public static void Paint(ITerminalViewport viewport, Rect<int> rect, double fraction, double? marker,
        VtStyle fill, VtStyle track, VtStyle markerStyle)
    {
        var width = rect.Right - rect.X;
        if (width <= 0)
        {
            return;
        }

        var mode = viewport.ColorMode;
        // Judge contrast on the colours the terminal will show: under Sgr16 each colour is snapped to its nearest
        // of the 16, so a pair that clears 3:1 as written can fall under it once shown (and the reverse).
        var fillColor = Shown(fill.Foreground, mode);
        var trackColor = Shown(track.Background, mode);

        var eighths = (int)Math.Round(Clamp01(fraction) * width * 8, MidpointRounding.AwayFromZero);
        var whole = eighths / 8;
        var rest = eighths % 8;

        var markerCell = -1;
        var markerPen = default(VtStyle);
        if (marker is { } m)
        {
            markerCell = Math.Clamp((int)Math.Floor(Clamp01(m) * width), 0, width - 1);
            var covered = Math.Clamp(eighths - markerCell * 8, 0, 8);
            var onFill = covered >= 4;
            var bg = onFill ? fillColor : trackColor;
            var other = onFill ? trackColor : fillColor;
            var preferred = Shown(markerStyle.Foreground, mode);
            var fg = RGBAColor32.ContrastRatio(preferred, bg) >= MarkerContrast ? preferred : other;
            markerPen = new VtStyle(fg, bg);
        }

        var fillPen = new VtStyle(fillColor, trackColor).Apply(mode);
        var trackPen = new VtStyle(trackColor, trackColor).Apply(mode);
        var markerPenText = markerCell >= 0 ? markerPen.Apply(mode) : "";

        CellRows.Write(viewport, rect, i =>
        {
            if (i == markerCell)
            {
                return (markerPenText, '\u2503');
            }

            if (i < whole)
            {
                return (fillPen, '\u2588');
            }

            if (i == whole && rest > 0)
            {
                return (fillPen, BlockGlyphs.LeftEighths(rest));
            }

            return (trackPen, ' ');
        });
    }

    /// <summary>The colour a terminal in <paramref name="mode"/> shows for <paramref name="c"/>; unstated (alpha 0) stays as is.</summary>
    private static RGBAColor32 Shown(RGBAColor32 c, ColorMode mode)
        => mode == ColorMode.Sgr16 && c.Alpha != 0 ? SgrColorExtensions.NearestSgrColor(c).ToRgba() : c;

    private static double Clamp01(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
}
