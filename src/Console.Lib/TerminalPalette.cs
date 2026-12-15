using System.Globalization;
using DIR.Lib;

namespace Console.Lib;

/// <summary>Where a <see cref="TerminalPalette"/>'s colours came from.</summary>
public enum TerminalPaletteSource : byte
{
    /// <summary>
    /// Not known, and nothing assumed: the nominal VGA colours Console.Lib maps 16-colour escapes with
    /// (<see cref="SgrColorExtensions.ToRgba"/>), and no foreground or background. It is what a viewport given no
    /// palette has. <see cref="TerminalPalette.FromEnvironment"/> answers <see cref="Assumed"/> where it knows nothing.
    /// </summary>
    Nominal,

    /// <summary>The terminal answered (OSC 4, 10 and 11 queries); what it did not answer stays nominal.</summary>
    Terminal,

    /// <summary>Read from Windows Terminal's settings for the profile this process runs in.</summary>
    WindowsTerminalSettings,

    /// <summary>Not known: Campbell's 16 colours are assumed, and there is no foreground or background.</summary>
    Assumed,
}

/// <summary>
/// The colours a terminal actually shows: its 16 colours, which a theme sets (Windows Terminal's Campbell shows SGR 33
/// as #C19C00, not the nominal #AA5500), and its default foreground and background. Contrast judged on the nominal
/// colours can pick the wrong side: black text on yellow has 4.0:1 against #AA5500, so white wins there, but against
/// Campbell's #C19C00 slot Black (#0C0C0C) has 7.5:1 and slot BrightWhite (#F2F2F2) 2.3:1.
/// <para>
/// A painter writes 16-colour escapes by the nominal colours as before (an escape names a slot, not a colour) and
/// judges contrast on <see cref="Shown"/>, what the terminal draws for that slot. With <see cref="Nominal"/> that is
/// what Console.Lib did before 5.51, so a viewport that knows no palette paints as it did.
/// </para>
/// <para>
/// <b>Getting one.</b> A full-screen app's <see cref="VirtualTerminal"/> asks the terminal at start (OSC 4, 10 and 11,
/// in the round trip it already makes for DA1) and falls back to <see cref="FromEnvironment"/> when nothing answers.
/// A program that cannot ask, because its input and output are pipes (a status line, a git hook, a build step), takes
/// <see cref="FromEnvironment"/>: under Windows Terminal that reads the settings of the profile this process runs in,
/// and where the palette is not known it is Campbell's 16 colours as a guess (<see cref="TerminalPaletteSource.Assumed"/>).
/// </para>
/// </summary>
public sealed class TerminalPalette
{
    private readonly RGBAColor32[] _colors;

    private TerminalPalette(RGBAColor32[] colors, RGBAColor32? foreground, RGBAColor32? background,
        TerminalPaletteSource source, string description)
    {
        _colors = colors;
        Foreground = foreground;
        Background = background;
        Source = source;
        Description = description;
    }

    /// <summary>The nominal colours, no foreground or background: what a viewport that knows no palette has.</summary>
    public static TerminalPalette Nominal { get; } = new(NominalColors(), null, null, TerminalPaletteSource.Nominal,
        "not known: the nominal 16 colours");

    /// <summary>The terminal's default text colour, or null where it is not known.</summary>
    public RGBAColor32? Foreground { get; }

    /// <summary>The terminal's default background, which shows wherever a cell states none; null where it is not known.</summary>
    public RGBAColor32? Background { get; }

    /// <summary>Where the colours came from.</summary>
    public TerminalPaletteSource Source { get; }

    /// <summary>A line saying where the colours came from, or why they are not known, for an app's log.</summary>
    public string Description { get; }

    /// <summary>The colour the terminal shows for one of the 16.</summary>
    public RGBAColor32 this[SgrColor color] => _colors[(int)color];

    /// <summary>
    /// The colour the terminal shows for <paramref name="color"/> written in <paramref name="mode"/>: under
    /// <see cref="ColorMode.Sgr16"/> this palette's colour for the slot the escape names (the nominal colour nearest
    /// <paramref name="color"/>); otherwise <paramref name="color"/> itself. An unstated colour (alpha 0) stays unstated:
    /// the terminal's default shows there, which is <see cref="Foreground"/> or <see cref="Background"/>.
    /// </summary>
    public RGBAColor32 Shown(RGBAColor32 color, ColorMode mode)
        => mode == ColorMode.Sgr16 && color.Alpha != 0 ? _colors[(int)SgrColorExtensions.NearestSgrColor(color)] : color;

    /// <summary>
    /// The palette of the terminal this process runs in, without asking it: under Windows Terminal (WT_SESSION and
    /// WT_PROFILE_ID set) the colour scheme of this profile, read from the terminal's settings and its built-in
    /// defaults, following a light/dark scheme pair by the terminal's theme and, where that follows the system, by
    /// the desktop's app mode. Anything else is Campbell's 16 colours as a guess (<see cref="TerminalPaletteSource.Assumed"/>),
    /// with the reason in its <see cref="Description"/>. Why Campbell: its better text colour on yellow, green and red
    /// (black, black, white) is the majority answer of Windows Terminal's built-in schemes, where the nominal colours
    /// give the minority answer on yellow. <see cref="Foreground"/> and <see cref="Background"/> stay null there,
    /// because whether the terminal is dark or light is not known.
    /// Reads two small files; no window, no console, no input.
    /// </summary>
    public static TerminalPalette FromEnvironment()
    {
        try
        {
            return WindowsTerminalPalette.FromEnvironment(out var reason) ?? AssumedBecause(reason);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return AssumedBecause($"Windows Terminal's settings could not be read: {ex.Message}");
        }
    }

    internal static TerminalPalette AssumedBecause(string reason)
        => new(WindowsTerminalPalette.CampbellColors(), null, null, TerminalPaletteSource.Assumed,
            $"not known: {reason}; Windows Terminal's Campbell 16 colours are assumed");

    internal static TerminalPalette Create(ReadOnlySpan<RGBAColor32> colors16, RGBAColor32? foreground,
        RGBAColor32? background, TerminalPaletteSource source, string description)
    {
        if (colors16.Length != 16)
        {
            throw new ArgumentException("A terminal palette has 16 colours.", nameof(colors16));
        }

        return new TerminalPalette(colors16.ToArray(), foreground, background, source, description);
    }

    private static RGBAColor32[] NominalColors()
    {
        var colors = new RGBAColor32[16];
        for (var i = 0; i < 16; i++)
        {
            colors[i] = ((SgrColor)i).ToRgba();
        }

        return colors;
    }

    /// <summary>
    /// The queries a full-screen app sends to learn the palette: the foreground (OSC 10), the background (OSC 11)
    /// and each of the 16 colours (OSC 4), ST-terminated. A terminal that does not know one sends nothing for it.
    /// </summary>
    internal static string Queries { get; } = BuildQueries();

    private static string BuildQueries()
    {
        var queries = new System.Text.StringBuilder("\e]10;?\e\\\e]11;?\e\\");
        for (var i = 0; i < 16; i++)
        {
            queries.Append(CultureInfo.InvariantCulture, $"\e]4;{i};?\e\\");
        }

        return queries.ToString();
    }

    /// <summary>
    /// Takes the answers to <see cref="Queries"/> out of <paramref name="reply"/>: OSC 4 (<c>ESC ] 4 ; n ; spec</c>),
    /// OSC 10 and OSC 11, each ended by BEL or ST, with spec <c>rgb:R/G/B</c> (one to four hex digits a component, as
    /// xterm answers) or <c>#RGB</c> forms. Returns null when nothing usable was answered; <paramref name="remainder"/>
    /// is <paramref name="reply"/> without those answers, so what else rode in the same round trip parses as before.
    /// </summary>
    internal static TerminalPalette? FromReplies(string reply, out string remainder)
    {
        var colors = NominalColors();
        RGBAColor32? foreground = null, background = null;
        var answered = 0;
        var rest = new System.Text.StringBuilder(reply.Length);
        var i = 0;
        while (i < reply.Length)
        {
            var start = reply.IndexOf("\e]", i, StringComparison.Ordinal);
            if (start < 0)
            {
                rest.Append(reply, i, reply.Length - i);
                break;
            }

            rest.Append(reply, i, start - i);
            var (bodyEnd, next) = FindTerminator(reply, start + 2);
            if (bodyEnd < 0)
            {
                rest.Append(reply, start, reply.Length - start);   // an unfinished OSC: leave it for whoever reads on
                break;
            }

            var body = reply.AsSpan(start + 2, bodyEnd - start - 2);
            if (!TryTakeAnswer(body, colors, ref foreground, ref background, ref answered))
            {
                rest.Append(reply, start, next - start);   // some other OSC: not ours to remove
            }

            i = next;
        }

        remainder = rest.ToString();
        if (answered == 0 && foreground is null && background is null)
        {
            return null;
        }

        var parts = new List<string>(3);
        if (background is not null) parts.Add("background");
        if (foreground is not null) parts.Add("foreground");
        parts.Add($"{answered} of 16 colours");
        return new TerminalPalette(colors, foreground, background, TerminalPaletteSource.Terminal,
            $"asked the terminal (OSC 4, 10, 11): {string.Join(", ", parts)}");
    }

    private static (int BodyEnd, int Next) FindTerminator(string s, int from)
    {
        for (var j = from; j < s.Length; j++)
        {
            if (s[j] == '\a')
            {
                return (j, j + 1);
            }

            if (s[j] == '\e')
            {
                return j + 1 < s.Length && s[j + 1] == '\\' ? (j, j + 2) : (-1, -1);
            }
        }

        return (-1, -1);
    }

    private static bool TryTakeAnswer(ReadOnlySpan<char> body, RGBAColor32[] colors, ref RGBAColor32? foreground,
        ref RGBAColor32? background, ref int answered)
    {
        var semi = body.IndexOf(';');
        if (semi < 0)
        {
            return false;
        }

        var command = body[..semi];
        var args = body[(semi + 1)..];
        if (command.SequenceEqual("10") || command.SequenceEqual("11"))
        {
            if (!TryParseColor(args, out var c))
            {
                return false;
            }

            if (command[1] == '0') foreground = c;
            else background = c;
            return true;
        }

        if (!command.SequenceEqual("4"))
        {
            return false;
        }

        var semi2 = args.IndexOf(';');
        if (semi2 < 0 || !int.TryParse(args[..semi2], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || !TryParseColor(args[(semi2 + 1)..], out var color))
        {
            return false;
        }

        if (index is >= 0 and < 16)
        {
            colors[index] = color;
            answered++;
        }

        return true;   // an answer for a colour past 15 is still an answer, and still not text
    }

    /// <summary>
    /// Parses an X11 colour spec as terminals answer it: <c>rgb:R/G/B</c> with one to four hex digits a component
    /// (scaled to 8 bits), or <c>#RGB</c>, <c>#RRGGBB</c>, <c>#RRRGGGBBB</c>, <c>#RRRRGGGGBBBB</c>.
    /// </summary>
    internal static bool TryParseColor(ReadOnlySpan<char> spec, out RGBAColor32 color)
    {
        color = default;
        if (spec.StartsWith("rgb:", StringComparison.OrdinalIgnoreCase))
        {
            var rest = spec[4..];
            var first = rest.IndexOf('/');
            if (first < 0)
            {
                return false;
            }

            var red = rest[..first];
            rest = rest[(first + 1)..];
            var second = rest.IndexOf('/');
            if (second < 0)
            {
                return false;
            }

            if (TryScaleHex(red, out var r) && TryScaleHex(rest[..second], out var g)
                && TryScaleHex(rest[(second + 1)..], out var b))
            {
                color = new RGBAColor32(r, g, b, 0xff);
                return true;
            }

            return false;
        }

        if (spec.Length > 1 && spec[0] == '#' && (spec.Length - 1) % 3 == 0 && spec.Length - 1 <= 12)
        {
            var n = (spec.Length - 1) / 3;
            if (TryScaleHex(spec.Slice(1, n), out var r) && TryScaleHex(spec.Slice(1 + n, n), out var g)
                && TryScaleHex(spec.Slice(1 + 2 * n, n), out var b))
            {
                color = new RGBAColor32(r, g, b, 0xff);
                return true;
            }
        }

        return false;
    }

    private static bool TryScaleHex(ReadOnlySpan<char> hex, out byte value)
    {
        value = 0;
        if (hex.Length is < 1 or > 4
            || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v))
        {
            return false;
        }

        var max = (1u << (4 * hex.Length)) - 1;
        value = (byte)((v * 255 + max / 2) / max);
        return true;
    }
}
