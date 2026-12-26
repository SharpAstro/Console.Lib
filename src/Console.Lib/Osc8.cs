namespace Console.Lib;

/// <summary>
/// The OSC 8 hyperlink sequences, in one place because three callers emit them and they have to agree:
/// <see cref="CellLayout"/> (a linked text leaf), <c>VirtualTerminal.ConsoleCellSink</c> (a diffed run), and
/// <see cref="MarkdownRenderer"/> (an inline link). <see cref="CellBuffer"/> parses the same shape back.
/// <para>
/// Public since 5.50, for an app that writes its own lines rather than painting a viewport (a status line, a
/// log line), so its links take the same shape as the library's and <see cref="VtText.Clip"/> can close them.
/// </para>
/// <para>
/// BEL-terminated rather than ST-terminated (<c>\e\\</c>). The two are equivalent per the spec and BEL has
/// the wider terminal support — notably Windows Terminal before 1.18. The parser accepts both, because an
/// app is free to write its own.
/// </para>
/// </summary>
public static class Osc8
{
    /// <summary>Closes the open hyperlink. An empty URI field is what OSC 8 defines as "no link".</summary>
    public const string Close = "\e]8;;\a";

    /// <summary>
    /// Opens a hyperlink to <paramref name="url"/>, for text emitted as one contiguous run. A target is often what a
    /// document says, so a control character in it, which would end the sequence there, is percent-encoded.
    /// </summary>
    public static string Open(string url) => $"\e]8;;{Target(url)}\a";

    /// <summary>
    /// Opens a hyperlink carrying an <c>id=</c>, which is how OSC 8 says "these separate runs are one link".
    /// <para>
    /// A diffing flush needs this and a direct write does not. The diff emits only the cells that changed,
    /// so one link's text routinely reaches the terminal as several runs split by unchanged cells, by a pen
    /// change, or by a cursor move — and a terminal receiving them without an id treats each as its own
    /// link. Visibly: hovering underlines only the fragment under the pointer instead of the whole path.
    /// </para>
    /// </summary>
    public static string Open(string url, string id) => $"\e]8;id={id};{Target(url)}\a";

    private static string Target(string url) =>
        url.Any(char.IsControl) ? string.Concat(url.Select(c => char.IsControl(c) ? Uri.EscapeDataString(c.ToString()) : c.ToString())) : url;

    /// <summary>
    /// Whether <paramref name="sequence"/>, one whole escape sequence, is an OSC 8, and if so whether it
    /// opens a link (<paramref name="opens"/>) or closes one. For code that carries a link across a line
    /// break, which has to know what is open without interpreting anything else. Either terminator is
    /// accepted, like <see cref="CellBuffer"/> accepts it.
    /// </summary>
    public static bool IsHyperlink(string sequence, out bool opens)
    {
        opens = false;
        if (!sequence.StartsWith("\e]8;", StringComparison.Ordinal))
        {
            return false;
        }

        // 8;params;URI then the terminator. An empty URI is how OSC 8 closes a link.
        var body = sequence.AsSpan(4);
        body = body.EndsWith("\a") ? body[..^1] : body.EndsWith("\e\\") ? body[..^2] : body;
        var semicolon = body.IndexOf(';');
        opens = semicolon >= 0 && semicolon < body.Length - 1;
        return true;
    }

    /// <summary>
    /// A stable id for <paramref name="url"/> — FNV-1a, hex. Deterministic on purpose: <see cref="string.GetHashCode()"/>
    /// is randomised per process, which is sufficient at runtime and makes the emitted bytes unassertable in
    /// a test.
    /// <para>
    /// Two distinct links sharing a URL therefore share an id, and a terminal will treat them as one link.
    /// That is the right answer — they point at the same place — and it is also the only one available
    /// without the cell carrying an identity beyond its target.
    /// </para>
    /// </summary>
    public static string IdFor(string url)
    {
        const uint offsetBasis = 2166136261;
        const uint prime = 16777619;

        var hash = offsetBasis;
        foreach (var ch in url)
        {
            hash = (hash ^ ch) * prime;
        }

        return hash.ToString("x8");
    }
}
