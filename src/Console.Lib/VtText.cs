using System.Buffers;
using System.Globalization;
using System.Text;

namespace Console.Lib;

/// <summary>
/// The width of text as a terminal draws it, and a clip to a width, for text that carries its own escape sequences:
/// a line an app builds and writes whole (a status line, a log line, a prompt) rather than painting into cells.
/// <para>
/// <b>Escapes take no columns.</b> CSI (<c>\e[</c> to its final byte: colours, cursor moves), OSC (<c>\e]</c> to BEL or
/// ST: hyperlinks, titles), the string escapes DCS, SOS, PM and APC (<c>\eP</c>, <c>\eX</c>, <c>\e^</c>, <c>\e_</c> to ST,
/// Sixel images among them) and the short escapes (<c>\e7</c>, <c>\e(B</c>) are skipped whole, as are the other C0
/// controls and DEL.
/// </para>
/// <para>
/// <b>Columns per character</b> (<see cref="RuneWidth"/>): two for East Asian Wide and Fullwidth characters, which
/// include the emoji drawn in emoji presentation by default (so ⏳ U+23F3 is two columns while ⏱ U+23F1 is one);
/// none for combining marks, format characters (the zero-width joiner among them) and variation selectors; one for
/// everything else, East Asian Ambiguous included, as a terminal outside a CJK locale draws it. There is no grapheme
/// clustering: each emoji of a ZWJ sequence counts its own two columns, and variation selector 16 does not widen a
/// character whose default is text, which is how wcwidth counts them too.
/// </para>
/// </summary>
public static class VtText
{
    /// <summary>
    /// <paramref name="text"/> as words that somebody wrote, for a painter that states every escape itself: each control
    /// character, one that begins a sequence among them, is a blank, so nothing in it is acted on by the terminal and it
    /// keeps its length. In a text of several <paramref name="lines"/> a tab and a line end stay; a carriage return that
    /// ends a line by itself becomes a line feed, as a terminal would write the next line over the one it ends.
    /// </summary>
    internal static string Words(string text, bool lines = false)
    {
        var words = text.AsSpan();
        return words.IndexOfAnyInRange('\u0000', '\u001f') < 0 && words.IndexOfAnyInRange('\u007f', '\u009f') < 0
            ? text
            : string.Create(text.Length, (text, lines), static (to, from) =>
            {
                var (text, lines) = from;
                for (var i = 0; i < to.Length; i++)
                {
                    to[i] = text[i] switch
                    {
                        '\n' or '\t' when lines => text[i],
                        '\r' when lines => i + 1 < text.Length && text[i + 1] == '\n' ? '\r' : '\n',
                        var c => char.IsControl(c) ? ' ' : c,
                    };
                }
            });
    }

    /// <summary>The columns <paramref name="rune"/> takes: 0, 1 or 2 (see <see cref="VtText"/>).</summary>
    public static int RuneWidth(Rune rune)
    {
        var v = rune.Value;
        if (v < 0x20 || v is >= 0x7F and < 0xA0)
        {
            return 0;
        }

        if (v == 0xAD)
        {
            return 1;   // soft hyphen: a format character, but terminals draw it, as wcwidth counts it
        }

        if (v is >= 0x1160 and <= 0x11FF)
        {
            return 0;   // Hangul medial vowels and final consonants join the syllable before them
        }

        if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Format)
        {
            return 0;
        }

        return IsWide(v) ? 2 : 1;
    }

    /// <summary>The columns <paramref name="text"/> takes on screen: its escape sequences take none (see <see cref="VtText"/>).</summary>
    public static int Width(ReadOnlySpan<char> text)
    {
        var width = 0;
        for (var i = 0; i < text.Length;)
        {
            if (text[i] == '\e')
            {
                i = SkipEscape(text, i);
                continue;
            }

            if (Rune.DecodeFromUtf16(text[i..], out var rune, out var used) != OperationStatus.Done)
            {
                i++;   // a lone surrogate takes no column
                continue;
            }

            width += RuneWidth(rune);
            i += used;
        }

        return width;
    }

    /// <summary>
    /// <paramref name="text"/> as it is when it is at most <paramref name="columns"/> wide; otherwise cut so that it and
    /// <paramref name="ellipsis"/> fit in <paramref name="columns"/>, then the ellipsis, so the cut shows.
    /// <para>
    /// The cut lands on a character boundary outside any escape sequence, and a wide character that would straddle the
    /// limit is left out whole, so the result can be a column short of <paramref name="columns"/>. Escapes before the
    /// cut are kept, so the ellipsis takes the colour in force there. After it come an SGR reset if a style was in force
    /// at the cut, and an OSC 8 close if a hyperlink was open there (<see cref="Osc8"/>): a cut inside a coloured run
    /// would otherwise colour the rest of the row, and a cut inside a link's text would leave the rest of the row
    /// clickable. An ellipsis wider than <paramref name="columns"/> is dropped; 0 columns or fewer gives an empty string.
    /// </para>
    /// </summary>
    public static string Clip(string text, int columns, string ellipsis = "…")
    {
        ArgumentNullException.ThrowIfNull(text);
        ellipsis ??= "";
        if (columns <= 0)
        {
            return "";
        }

        if (Width(text) <= columns)
        {
            return text;
        }

        var room = columns - Width(ellipsis);
        if (room < 0)
        {
            room = columns;
            ellipsis = "";
        }

        var width = 0;
        var cut = text.Length;
        var styled = false;
        var linkOpen = false;
        for (var i = 0; i < text.Length;)
        {
            if (text[i] == '\e')
            {
                var end = SkipEscape(text, i);
                var sequence = text.AsSpan(i, end - i);
                if (sequence.Length >= 3 && sequence[1] == '[' && sequence[^1] == 'm')
                {
                    styled = !IsReset(sequence[2..^1]);
                }
                else if (sequence.Length >= 2 && sequence[1] == ']' && Osc8.IsHyperlink(sequence.ToString(), out var opens))
                {
                    linkOpen = opens;
                }

                i = end;
                continue;
            }

            if (Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var used) != OperationStatus.Done)
            {
                i++;
                continue;
            }

            var w = RuneWidth(rune);
            if (width + w > room)
            {
                cut = i;
                break;
            }

            width += w;
            i += used;
        }

        var clipped = new StringBuilder(cut + ellipsis.Length + 16);
        clipped.Append(text, 0, cut).Append(ellipsis);
        if (styled)
        {
            clipped.Append(VtStyle.Reset);
        }

        if (linkOpen)
        {
            clipped.Append(Osc8.Close);
        }

        return clipped.ToString();
    }

    /// <summary>The index just past the escape sequence that starts at <paramref name="i"/>, where <c>text[i]</c> is ESC.</summary>
    private static int SkipEscape(ReadOnlySpan<char> text, int i)
    {
        var j = i + 1;
        if (j >= text.Length)
        {
            return j;
        }

        switch (text[j])
        {
            case '[':
                // CSI: parameter and intermediate bytes (all below '@'), then one final byte in @..~.
                j++;
                while (j < text.Length && (text[j] < '@' || text[j] > '~'))
                {
                    j++;
                }

                return Math.Min(j + 1, text.Length);
            case ']':
                return SkipString(text, j + 1, belEnds: true);
            case 'P' or 'X' or '^' or '_':
                return SkipString(text, j + 1, belEnds: false);
            default:
                // A short escape: intermediate bytes (space to '/'), then one final character.
                while (j < text.Length && text[j] is >= ' ' and <= '/')
                {
                    j++;
                }

                return Math.Min(j + 1, text.Length);
        }
    }

    /// <summary>The index just past a control string's terminator: ST (<c>\e\\</c>), or BEL too for OSC.</summary>
    private static int SkipString(ReadOnlySpan<char> text, int j, bool belEnds)
    {
        for (; j < text.Length; j++)
        {
            if (belEnds && text[j] == '\a')
            {
                return j + 1;
            }

            if (text[j] == '\e' && j + 1 < text.Length && text[j + 1] == '\\')
            {
                return j + 2;
            }
        }

        return text.Length;
    }

    /// <summary>Whether an SGR's parameters only reset (<c>\e[m</c>, <c>\e[0m</c>, <c>\e[0;0m</c>), leaving no style in force.</summary>
    private static bool IsReset(ReadOnlySpan<char> parameters)
    {
        foreach (var c in parameters)
        {
            if (c is not ('0' or ';'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWide(int v)
    {
        if (v < Wide[0].Start)
        {
            return false;
        }

        int lo = 0, hi = Wide.Length - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >>> 1;
            if (v < Wide[mid].Start)
            {
                hi = mid - 1;
            }
            else if (v > Wide[mid].End)
            {
                lo = mid + 1;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// East Asian Wide (W) and Fullwidth (F) ranges of Unicode 15.1's EastAsianWidth.txt, sorted. The emoji drawn in
    /// emoji presentation by default are W there, which is what puts them here; the text-default pictographs between
    /// them (🌡 U+1F321, 🕯 U+1F56F) are N and stay one column. A range may span unassigned code points, as the file's
    /// own ranges do; every assigned code point in it is W or F, and every assigned W or F code point is in one (checked
    /// against Python 3.13's unicodedata, which is 15.1, on 2026-12-12). Unicode 16 widened the Yijing and Tai Xuan Jing
    /// symbols; they are not here, since a terminal on older data draws them one column wide.
    /// </summary>
    private static readonly (int Start, int End)[] Wide =
    [
        (0x1100, 0x115F), (0x231A, 0x231B), (0x2329, 0x232A), (0x23E9, 0x23EC), (0x23F0, 0x23F0), (0x23F3, 0x23F3),
        (0x25FD, 0x25FE), (0x2614, 0x2615), (0x2648, 0x2653), (0x267F, 0x267F),
        (0x2693, 0x2693), (0x26A1, 0x26A1), (0x26AA, 0x26AB), (0x26BD, 0x26BE), (0x26C4, 0x26C5), (0x26CE, 0x26CE),
        (0x26D4, 0x26D4), (0x26EA, 0x26EA), (0x26F2, 0x26F3), (0x26F5, 0x26F5), (0x26FA, 0x26FA), (0x26FD, 0x26FD),
        (0x2705, 0x2705), (0x270A, 0x270B), (0x2728, 0x2728), (0x274C, 0x274C), (0x274E, 0x274E), (0x2753, 0x2755),
        (0x2757, 0x2757), (0x2795, 0x2797), (0x27B0, 0x27B0), (0x27BF, 0x27BF), (0x2B1B, 0x2B1C), (0x2B50, 0x2B50),
        (0x2B55, 0x2B55), (0x2E80, 0x303E), (0x3041, 0x3247), (0x3250, 0x33FF), (0x3400, 0x4DBF), (0x4E00, 0x9FFF), (0xA000, 0xA4CF),
        (0xA960, 0xA97F), (0xAC00, 0xD7A3), (0xF900, 0xFAFF), (0xFE10, 0xFE19), (0xFE30, 0xFE6F), (0xFF00, 0xFF60),
        (0xFFE0, 0xFFE6), (0x16FE0, 0x16FE4), (0x16FF0, 0x16FF1), (0x17000, 0x18CFF), (0x18D00, 0x18D08),
        (0x1AFF0, 0x1AFFE), (0x1B000, 0x1B2FF), (0x1F004, 0x1F004), (0x1F0CF, 0x1F0CF),
        (0x1F18E, 0x1F18E), (0x1F191, 0x1F19A), (0x1F200, 0x1F202), (0x1F210, 0x1F23B), (0x1F240, 0x1F248),
        (0x1F250, 0x1F251), (0x1F260, 0x1F265), (0x1F300, 0x1F320), (0x1F32D, 0x1F335), (0x1F337, 0x1F37C),
        (0x1F37E, 0x1F393), (0x1F3A0, 0x1F3CA), (0x1F3CF, 0x1F3D3), (0x1F3E0, 0x1F3F0), (0x1F3F4, 0x1F3F4),
        (0x1F3F8, 0x1F43E), (0x1F440, 0x1F440), (0x1F442, 0x1F4FC), (0x1F4FF, 0x1F53D), (0x1F54B, 0x1F54E),
        (0x1F550, 0x1F567), (0x1F57A, 0x1F57A), (0x1F595, 0x1F596), (0x1F5A4, 0x1F5A4), (0x1F5FB, 0x1F64F),
        (0x1F680, 0x1F6C5), (0x1F6CC, 0x1F6CC), (0x1F6D0, 0x1F6D2), (0x1F6D5, 0x1F6D7), (0x1F6DC, 0x1F6DF),
        (0x1F6EB, 0x1F6EC), (0x1F6F4, 0x1F6FC), (0x1F7E0, 0x1F7EB), (0x1F7F0, 0x1F7F0), (0x1F90C, 0x1F93A),
        (0x1F93C, 0x1F945), (0x1F947, 0x1F9FF), (0x1FA70, 0x1FA7C), (0x1FA80, 0x1FA89), (0x1FA8F, 0x1FAC6),
        (0x1FACE, 0x1FADC), (0x1FADF, 0x1FAE9), (0x1FAF0, 0x1FAF8), (0x20000, 0x2FFFD), (0x30000, 0x3FFFD),
    ];
}
