using DIR.Lib;

namespace Console.Lib;

/// <summary>The three glyphs of a <see cref="CellGauge"/>. Defaults are distinct by shape, so they read under <see cref="ColorMode.None"/>.</summary>
public readonly record struct CellGaugeGlyphs
{
    // A zero-initialised struct (default(CellGaugeGlyphs), an unset field) holds NUL; each getter reads NUL as "the
    // default glyph", so a default value paints the same as new().
    private readonly char _track;
    private readonly char _centre;
    private readonly char _needle;

    /// <summary>The track cell. Default U+2500 (light horizontal).</summary>
    public char Track { get => _track == '\0' ? '\u2500' : _track; init => _track = value; }

    /// <summary>The centre tick. Default U+253C (light cross).</summary>
    public char Centre { get => _centre == '\0' ? '\u253C' : _centre; init => _centre = value; }

    /// <summary>The needle cell. Default U+2588 (full block).</summary>
    public char Needle { get => _needle == '\0' ? '\u2588' : _needle; init => _needle = value; }

    /// <summary>'-', '|' and '#', for a terminal that swallows the rich glyphs.</summary>
    public static CellGaugeGlyphs Ascii => new() { Track = '-', Centre = '|', Needle = '#' };
}

/// <summary>
/// A zero-centred cell gauge: a signed value in -1..1 drawn as a needle left or right of a centre tick on a track.
/// <para>
/// <b>Value.</b> The caller scales it (TianWen divides arcmin by its full scale of 30); it is clamped to -1..1 and
/// NaN reads as 0. The centre cell is <c>width / 2</c>: for an odd width the middle one, for an even width the
/// right one of the middle two. The needle is at <c>centre + round(value * (width / 2))</c>, clamped inside the bar,
/// and replaces the centre tick when it lands on it. At width 21 that is exactly TianWen's
/// <c>round(clamped / fullScale * 10)</c>.
/// </para>
/// <para>
/// <b>Colour.</b> Only the caller's styles are used (track, centre and needle each a full <see cref="VtStyle"/>);
/// the type has no colour of its own. The brackets and the style picked by magnitude stay the caller's: TianWen
/// composes them as text leaves either side of the Fill leaf (<c>[</c> and <c>]</c>) and passes the needle style
/// chosen from |value| (good under 1', warn under 5', else error).
/// </para>
/// <para>
/// <b>Glyph coverage</b> (checked 2026-12-12 with fontTools against C:\Windows\Fonts): Cascadia Mono, Cascadia
/// Code, Consolas, Lucida Console and Courier New all have U+2500, U+253C and U+2588.
/// </para>
/// One static <see cref="Paint"/> serves a Layout Fill leaf (<c>drawFill</c>) and the <see cref="CellGauge"/> widget.
/// </summary>
public class CellGauge(ITerminalViewport viewport) : Widget(viewport)
{
    private double _value;
    private VtStyle _track;
    private VtStyle _centre;
    private VtStyle _needle;
    private CellGaugeGlyphs _glyphs = new();

    public CellGauge Value(double value) { _value = value; return this; }

    public CellGauge Track(VtStyle style) { _track = style; return this; }

    public CellGauge Centre(VtStyle style) { _centre = style; return this; }

    public CellGauge Needle(VtStyle style) { _needle = style; return this; }

    public CellGauge Glyphs(CellGaugeGlyphs glyphs) { _glyphs = glyphs; return this; }

    public override void Render()
    {
        var (w, h) = Viewport.Size;
        Paint(Viewport, new Rect<int>(0, 0, w, h), _value, _track, _centre, _needle, _glyphs);
    }

    /// <summary>
    /// Paints the gauge into <paramref name="rect"/>, every row of it, clipped to the viewport. Paints nothing at width 0.
    /// <paramref name="glyphs"/> null means the defaults.
    /// </summary>
    public static void Paint(ITerminalViewport viewport, Rect<int> rect, double value,
        VtStyle track, VtStyle centre, VtStyle needle, CellGaugeGlyphs? glyphs = null)
    {
        var width = rect.Right - rect.X;
        if (width <= 0)
        {
            return;
        }

        var g = glyphs ?? new CellGaugeGlyphs();
        var mode = viewport.ColorMode;
        var v = double.IsNaN(value) ? 0 : Math.Clamp(value, -1, 1);
        var half = width / 2;
        var centreCell = half;
        var needleCell = Math.Clamp(centreCell + (int)Math.Round(v * half), 0, width - 1);

        var trackPen = track.Apply(mode);
        var centrePen = centre.Apply(mode);
        var needlePen = needle.Apply(mode);

        CellRows.Write(viewport, rect, i =>
            i == needleCell ? (needlePen, g.Needle)
            : i == centreCell ? (centrePen, g.Centre)
            : (trackPen, g.Track));
    }
}
