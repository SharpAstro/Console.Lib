using System;
using System.Text;
using DIR.Lib;

namespace Console.Lib;

/// <summary>What a cell is, which decides whether the diff may touch it.</summary>
public enum CellKind : byte
{
    /// <summary>Ordinary text, fully modelled: diffable, and only re-emitted when it changes.</summary>
    Text,

    /// <summary>
    /// Written while the pen could not be modelled — an escape sequence this buffer does not understand
    /// (a cursor move, an erase, an SGR attribute outside <see cref="VtStyle"/>'s vocabulary). Always
    /// re-emitted, never diffed, so anything we cannot reason about degrades to the immediate-mode
    /// behaviour it had before rather than being modelled wrongly.
    /// <para>
    /// An OSC 8 hyperlink used to land here and no longer does — see <see cref="Cell.Link"/>.
    /// </para>
    /// </summary>
    Opaque,

    /// <summary>
    /// Covered by an image the buffer does not own the pixels of (a Sixel blit). The diff must never write
    /// a glyph here, because doing so punches a hole in the picture. Writing text to the cell reclaims it
    /// as <see cref="Text"/>, which is what lets a shrinking image give its cells back.
    /// </summary>
    Image,
}

/// <summary>One character cell: a glyph, the pen it was written in, and what kind of cell it is.</summary>
/// <param name="Glyph">The character. Space for an unwritten cell.</param>
/// <param name="Style">Foreground/background pair as parsed back out of the SGR stream.</param>
/// <param name="Reverse">Reverse video (<c>\e[7m</c>), which is a pen attribute rather than a colour.</param>
/// <param name="Kind">See <see cref="CellKind"/>.</param>
/// <param name="Link">
/// The OSC 8 hyperlink target this cell was written under, or null for ordinary text.
/// <para>
/// <b>A hyperlink is cell state, not a run of escapes, for the same reason a colour is.</b> An OSC 8 pair
/// wrapping a write used to make the pen unmodellable, so every linked cell became
/// <see cref="CellKind.Opaque"/> and was re-emitted every single frame. That is invisible on a link or two
/// and ruinous on a list whose every row carries one -- the diff is silently bypassed for the whole column
/// while the emitted-cell count still looks small (exactly what <see cref="CellBuffer.LastFlushOpaqueCells"/>
/// exists to expose). Modelling the link per cell instead means a linked row diffs like any other, and a
/// link appearing, changing, or going away is a change the diff can see.
/// </para>
/// <para>
/// Held as the URL itself rather than an id into a side table: the diff's comparison is then
/// <see cref="string"/> equality, whose reference-equality fast path hits on every unchanged cell because
/// the row handed the buffer the same instance it did last frame. An id table would save a pointer per cell
/// and cost a table whose lifetime nothing bounds.
/// </para>
/// </param>
public readonly record struct Cell(char Glyph, VtStyle Style, bool Reverse, CellKind Kind, string? Link = null)
{
    /// <summary>Bold (<c>ESC[1m</c>), a pen attribute beside <see cref="Reverse"/>. An init property so the positional constructor is unchanged.</summary>
    public bool Bold { get; init; }

    public static readonly Cell Blank = new(' ', default, false, CellKind.Text);
}

/// <summary>
/// Where a <see cref="CellBuffer"/> flush emits to. Deliberately not the terminal: the diff is pure
/// arithmetic over two grids, so it is worth being able to assert on the emitted calls directly.
/// </summary>
public interface ICellSink
{
    /// <summary>Place the cursor at an absolute cell position.</summary>
    void MoveTo(int column, int row);

    /// <summary>Select the pen for subsequent <see cref="Write"/> calls.</summary>
    void SetPen(VtStyle style, bool reverse);

    /// <summary>
    /// <see cref="SetPen(VtStyle, bool)"/> plus bold. A default body so an existing sink keeps compiling (it just
    /// never sees bold); <see cref="CellBuffer.Flush"/> always calls this overload.
    /// </summary>
    void SetPen(VtStyle style, bool reverse, bool bold) => SetPen(style, reverse);

    /// <summary>
    /// Select the OSC 8 hyperlink for subsequent <see cref="Write"/> calls; null closes the open one.
    /// <para>
    /// Deliberately a required member rather than one with a no-op default: a sink that silently dropped it
    /// would emit a frame that looks complete and has lost every link in it, and the omission would only
    /// show up as "the paths stopped being clickable" long after the sink was written.
    /// </para>
    /// </summary>
    void SetLink(string? url);

    /// <summary>Emit a run of glyphs at the current position in the current pen.</summary>
    void Write(ReadOnlySpan<char> run);
}

/// <summary>
/// A front/back character-cell buffer with a diffing flush: writes land in the back buffer, and
/// <see cref="Flush"/> emits only the cells that actually changed.
///
/// <para><b>Why.</b> Console.Lib was immediate-mode — every widget wrote its whole region straight to the
/// terminal, as one string of SGR plus padded text. That is invisible for a redraw the user asked for and
/// very visible for one on a clock: a ticking row repainted every cell every second, including the padding
/// spaces, which reads as a flash. With a diff, a clock tick emits the two digits that changed.</para>
///
/// <para><b>How writes get in.</b> <see cref="Write"/> parses the SGR that Console.Lib itself generates
/// (<see cref="VtStyle.Apply"/> / <see cref="VtStyle.ApplyFg"/> / <see cref="VtStyle.Reset"/> /
/// <see cref="VtStyle.ReverseOn"/> — a closed vocabulary) back into a pen, and printable runes become cells.
/// This is NOT a terminal emulator and does not try to be: anything outside that vocabulary makes the pen
/// unmodellable, and cells written under it are <see cref="CellKind.Opaque"/> — always re-emitted, never
/// diffed. Being wrong about a pen would show up as a missing repaint, so the buffer declines to guess.</para>
///
/// <para><b>Images.</b> A Sixel blit writes pixels over a cell region through a channel this buffer never
/// sees (<c>ITerminalViewport.OutputStream</c>). <see cref="MarkImage"/> is how the owner declares that
/// region, and those cells are then excluded from the diff entirely — see <see cref="CellKind.Image"/>.
/// The blit must happen AFTER the flush for that frame, so the cell diff can never paint over the picture.
/// </para>
/// </summary>
public sealed class CellBuffer
{
    private Cell[] _front = [];
    private Cell[] _back = [];
    private int _width;
    private int _height;

    private int _column;
    private int _row;

    private VtStyle _pen;
    private bool _reverse;
    private bool _bold;

    /// <summary>The OSC 8 target currently open, or null. See <see cref="Cell.Link"/>.</summary>
    private string? _link;

    /// <summary>True once an escape we cannot model has been seen: cells written now are Opaque.</summary>
    private bool _penUnmodellable;

    /// <summary>The colour mode the pen parser should read SGR-16 codes against.</summary>
    public ColorMode ColorMode { get; set; } = ColorMode.Sgr16;

    public int Width => _width;

    public int Height => _height;

    /// <summary>
    /// Resizes the grid, discarding both buffers' contents. The front buffer is filled with a sentinel that
    /// cannot equal any real cell, so the first flush after a resize repaints everything — a resized
    /// terminal has no relationship to what was on screen before it.
    /// </summary>
    public void Resize(int width, int height)
    {
        _width = Math.Max(0, width);
        _height = Math.Max(0, height);
        var count = _width * _height;

        _back = new Cell[count];
        _front = new Cell[count];
        Array.Fill(_back, Cell.Blank);
        // '\0' never appears in a written cell, so every cell reads as changed on the next flush.
        Array.Fill(_front, new Cell('\0', default, false, CellKind.Text));

        _column = 0;
        _row = 0;
        _pen = default;
        _reverse = false;
        _bold = false;
        _link = null;
        _penUnmodellable = false;
    }

    /// <summary>Moves the write cursor. Out-of-range positions are clamped, matching the terminal.</summary>
    public void MoveTo(int column, int row)
    {
        _column = Math.Clamp(column, 0, Math.Max(0, _width - 1));
        _row = Math.Clamp(row, 0, Math.Max(0, _height - 1));
    }

    /// <summary>The back buffer's current cell, for tests and for the inspector's cell plane.</summary>
    public Cell BackAt(int column, int row) => InBounds(column, row) ? _back[row * _width + column] : Cell.Blank;

    /// <summary>
    /// The FRONT buffer's cell — what was last actually emitted, i.e. what is on screen. This is what the
    /// debug inspector reports: it is not a parallel model that could drift from the terminal, it is the
    /// record of what was sent.
    /// </summary>
    public Cell FrontAt(int column, int row) => InBounds(column, row) ? _front[row * _width + column] : Cell.Blank;

    /// <summary>Reads a row of the front buffer as text — the plain-text view of the screen.</summary>
    public string FrontRowText(int row)
    {
        if (row < 0 || row >= _height) return "";
        var sb = new StringBuilder(_width);
        for (var c = 0; c < _width; c++)
        {
            var cell = _front[row * _width + c];
            sb.Append(cell.Glyph == '\0' ? ' ' : cell.Glyph);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Declares that an image owns this cell region, so the diff will not write glyphs into it. Idempotent,
    /// and re-declaring after a re-blit is harmless. Cells outside a later, smaller region return to text
    /// automatically the moment anything writes to them.
    /// </summary>
    public void MarkImage(int column, int row, int width, int height)
    {
        for (var r = row; r < row + height; r++)
        {
            for (var c = column; c < column + width; c++)
            {
                if (!InBounds(c, r)) continue;
                var i = r * _width + c;
                _back[i] = _back[i] with { Kind = CellKind.Image };
            }
        }
    }

    /// <summary>
    /// Writes <paramref name="text"/> at the cursor, interpreting the SGR sequences Console.Lib emits and
    /// treating everything else as unmodellable (see the class remarks). Advances the cursor; wraps to the
    /// next row at the right edge and stops at the bottom, as a terminal would.
    /// </summary>
    public void Write(ReadOnlySpan<char> text)
    {
        if (WriteObserver is null)
        {
            WriteCore(text);
            return;
        }

        _observed.Clear();
        WriteCore(text);
        ReportRuns();
    }

    /// <summary>
    /// Told of every run of cells <see cref="Write"/> puts in the back buffer: column, row, the glyphs, the pen and
    /// whether it is reversed. A run is contiguous on one row under one pen. Null (the default) costs nothing.
    /// Recording hangs here (see <c>CellWireframe</c>) because every painter, hosted widgets included, ends at this write.
    /// </summary>
    public Action<int, int, string, VtStyle, bool>? WriteObserver { get; set; }

    private readonly List<(int Column, int Row, char Glyph, VtStyle Pen, bool Reverse, bool Bold)> _observed = [];

    private void ReportRuns()
    {
        if ((WriteObserver is null && WriteObserverWithBold is null) || _observed.Count == 0)
        {
            return;
        }

        var sb = new StringBuilder();
        var start = _observed[0];
        var next = start.Column;
        foreach (var c in _observed)
        {
            if (c.Row != start.Row || c.Column != next || c.Pen != start.Pen || c.Reverse != start.Reverse || c.Bold != start.Bold)
            {
                Report(start, sb.ToString());
                sb.Clear();
                start = c;
            }

            sb.Append(c.Glyph);
            next = c.Column + 1;
        }

        Report(start, sb.ToString());
    }

    /// <summary>
    /// <see cref="WriteObserver"/> with the bold attribute as a trailing argument; runs also break where bold changes.
    /// Kept beside it so the existing observer's signature does not change.
    /// </summary>
    public Action<int, int, string, VtStyle, bool, bool>? WriteObserverWithBold { get; set; }

    private void Report((int Column, int Row, char Glyph, VtStyle Pen, bool Reverse, bool Bold) start, string text)
    {
        WriteObserver?.Invoke(start.Column, start.Row, text, start.Pen, start.Reverse);
        WriteObserverWithBold?.Invoke(start.Column, start.Row, text, start.Pen, start.Reverse, start.Bold);
    }

    private void WriteCore(ReadOnlySpan<char> text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch == '\e')
            {
                i += ConsumeEscape(text[i..]) - 1;
                continue;
            }

            if (ch == '\n') { _row++; _column = 0; continue; }
            if (ch == '\r') { _column = 0; continue; }
            if (char.IsControl(ch)) continue;

            if (_row >= _height) return;
            if (_column >= _width) { _column = 0; _row++; if (_row >= _height) return; }

            _back[_row * _width + _column] = new Cell(
                ch, _pen, _reverse, _penUnmodellable ? CellKind.Opaque : CellKind.Text, _link) { Bold = _bold };
            if (WriteObserver is not null || WriteObserverWithBold is not null) _observed.Add((_column, _row, ch, _pen, _reverse, _bold));
            _column++;
        }
    }

    /// <summary>
    /// Emits the difference between the back and front buffers and swaps them.
    ///
    /// <para>Runs are coalesced per row: a maximal span of changed cells sharing one pen becomes a single
    /// <see cref="ICellSink.MoveTo"/> + <see cref="ICellSink.SetPen"/> + <see cref="ICellSink.Write"/>.
    /// <see cref="CellKind.Image"/> cells break a run and are never written. <see cref="CellKind.Opaque"/>
    /// cells always count as changed.</para>
    ///
    /// <para>A run never starts or ends inside a surrogate pair (#47). A cell holds one UTF-16 char, so a
    /// non-BMP glyph is a high-half cell then a low-half cell, and the diff compares cell by cell: when only
    /// one half changed (U+1F4CB to U+1F534 keeps the high half), a run of just that half would reach the
    /// terminal, which draws a lone surrogate as U+FFFD. So a run that would start on a low half is widened
    /// back to its high half, and one that would end on a high half is widened forward to its low half,
    /// within the row and never into an <see cref="CellKind.Image"/> cell or across a pen or link change.
    /// The widened clean cell is re-sent and counted, but is not Opaque.</para>
    /// </summary>
    /// <returns>How many cells were emitted — zero meaning the screen was already correct, which is the
    /// whole point and what a test asserts on.</returns>
    /// <summary>
    /// When set, <see cref="Flush"/> records each emitted run as <c>(row,col)'text'</c> into
    /// <see cref="LastFlushRuns"/>. Opt-in because it allocates: this exists for the moment a host's paint
    /// accounting says cells are going out that should not be, and the question becomes WHICH cells — the
    /// question that cannot be answered after the fact, because the front buffer only ever shows the final
    /// state and the final state always looks right.
    /// </summary>
    public bool CollectFlushDiagnostics { get; set; }

    /// <inheritdoc cref="CollectFlushDiagnostics"/>
    public string LastFlushRuns { get; private set; } = "";

    public int Flush(ICellSink sink)
    {
        var emitted = 0;
        LastFlushOpaqueCells = 0;
        var diagnostics = CollectFlushDiagnostics ? new StringBuilder() : null;
        var run = new StringBuilder();

        for (var r = 0; r < _height; r++)
        {
            var c = 0;
            while (c < _width)
            {
                var i = r * _width + c;
                var back = _back[i];

                // An image owns its pixels; writing a glyph here would punch a hole in the picture. Still
                // reconcile the front buffer, or the cell would read as dirty forever.
                if (back.Kind == CellKind.Image)
                {
                    _front[i] = back;
                    c++;
                    continue;
                }

                if (!IsDirty(back, _front[i]))
                {
                    c++;
                    continue;
                }

                // Start a run: same pen, same link, contiguous, all dirty, no image in the way.
                var pen = back.Style;
                var reverse = back.Reverse;
                var bold = back.Bold;
                var link = back.Link;
                var start = c;
                run.Clear();

                // A run never starts inside a surrogate pair: a lone low half is drawn as U+FFFD, so when
                // only the low half changed the run is widened back to its (clean) high half.
                if (c > 0 && char.IsLowSurrogate(back.Glyph))
                {
                    var hj = i - 1;
                    var high = _back[hj];
                    if (char.IsHighSurrogate(high.Glyph) && SamePen(high, back))
                    {
                        start = c - 1;
                        run.Append(high.Glyph);
                        _front[hj] = high;
                    }
                }

                // The run is extended until it stops for good: after a forward widen (below) the cells past the
                // re-sent low half may still be dirty with the same pen, and they join this run rather than
                // start a second one with its own cursor move.
                var extending = true;
                while (extending)
                {
                    extending = false;
                    while (c < _width)
                    {
                        var j = r * _width + c;
                        var cell = _back[j];
                        if (cell.Kind == CellKind.Image) break;
                        if (!IsDirty(cell, _front[j])) break;
                        if (cell.Style != pen || cell.Reverse != reverse || cell.Bold != bold) break;

                        // A link boundary breaks the run for the same reason a pen change does: the sink can
                        // only state one target for the glyphs it is about to write.
                        if (cell.Link != link) break;

                        run.Append(cell.Glyph == '\0' ? ' ' : cell.Glyph);
                        if (cell.Kind == CellKind.Opaque)
                        {
                            LastFlushOpaqueCells++;
                        }
                        _front[j] = cell;
                        c++;
                    }

                    // Nor does a run end inside one: if it stopped on a high half, the clean low half after it
                    // (same pen and link, not an image) is re-sent so the terminal gets the pair whole. It is
                    // not Opaque, so it is not counted in LastFlushOpaqueCells.
                    if (c < _width && run.Length > 0 && char.IsHighSurrogate(run[run.Length - 1]))
                    {
                        var lj = r * _width + c;
                        var low = _back[lj];
                        if (char.IsLowSurrogate(low.Glyph)
                            && low.Kind != CellKind.Image
                            && low.Style == pen && low.Reverse == reverse && low.Bold == bold && low.Link == link)
                        {
                            run.Append(low.Glyph);
                            _front[lj] = low;
                            c++;
                            extending = true;
                        }
                    }
                }

                sink.MoveTo(start, r);
                sink.SetPen(pen, reverse, bold);
                sink.SetLink(link);
                foreach (var chunk in run.GetChunks())
                {
                    sink.Write(chunk.Span);
                }
                emitted += run.Length;

                diagnostics?.Append(diagnostics.Length > 0 ? " | " : "")
                    .Append('(').Append(r).Append(',').Append(start).Append(")'").Append(run).Append('\'');
            }
        }

        if (diagnostics is not null)
        {
            LastFlushRuns = diagnostics.ToString();
        }

        return emitted;
    }

    /// <summary>
    /// How many of the cells the last <see cref="Flush"/> emitted were <see cref="CellKind.Opaque"/>, i.e.
    /// re-sent because their pen could not be modelled rather than because they changed.
    /// <para>
    /// This is the number that distinguishes "the diff is working" from "the diff is being bypassed". A
    /// region written with an SGR outside the modelled vocabulary re-emits in full on every single frame
    /// while the emitted-cell count still looks small, so it reads as a working diff right up until you ask
    /// how much of it was unavoidable.
    /// </para>
    /// </summary>
    public int LastFlushOpaqueCells { get; private set; }

    /// <summary>Whether two cells can share one emitted run: same pen, reverse, bold and link, and neither an image.</summary>
    private static bool SamePen(Cell a, Cell b)
        => a.Kind != CellKind.Image && b.Kind != CellKind.Image
           && a.Style == b.Style && a.Reverse == b.Reverse && a.Bold == b.Bold && a.Link == b.Link;

    /// <summary>An Opaque cell is always dirty — that is what "we could not model this" buys.</summary>
    private static bool IsDirty(in Cell back, in Cell front)
        => back.Kind == CellKind.Opaque || back != front;

    private bool InBounds(int column, int row)
        => column >= 0 && row >= 0 && column < _width && row < _height;

    /// <summary>
    /// Interprets one escape sequence starting at <paramref name="text"/>[0] == ESC and returns how many
    /// chars it consumed. Recognised: SGR (CSI … 'm') carrying only parameters <see cref="VtStyle"/> emits.
    /// Anything else — a different CSI final byte, an OSC, a bare escape — leaves the pen unmodellable, so
    /// subsequent cells are <see cref="CellKind.Opaque"/> and always re-emitted.
    /// </summary>
    private int ConsumeEscape(ReadOnlySpan<char> text)
    {
        // CSI: ESC '[' params final
        if (text.Length >= 2 && text[1] == '[')
        {
            var end = 2;
            while (end < text.Length && !char.IsBetween(text[end], '@', '~')) end++;
            if (end >= text.Length)
            {
                _penUnmodellable = true;
                return text.Length;
            }

            var final = text[end];
            var pars = text[2..end];
            var consumed = end + 1;

            if (final == 'm' && TryApplySgr(pars))
            {
                return consumed;
            }

            // A CSI we do not model — cursor addressing, erase, scroll region. The buffer's idea of where
            // the cursor is and what is on screen is now untrustworthy for these cells.
            _penUnmodellable = true;
            return consumed;
        }

        // OSC: ESC ']' … BEL or ST. Hyperlinks and titles land here (CellLayout and mdcat emit them).
        if (text.Length >= 2 && text[1] == ']')
        {
            var end = 2;
            var terminator = 0;
            while (end < text.Length)
            {
                if (text[end] == '\a') { terminator = 1; break; }
                if (text[end] == '\e' && end + 1 < text.Length && text[end + 1] == '\\') { terminator = 2; break; }
                end++;
            }

            var consumed = terminator == 0 ? text.Length : end + terminator;
            if (TryApplyHyperlink(text[2..end]))
            {
                return consumed;
            }

            // Some other OSC — a window title, a clipboard write. Nothing about it is modelled, so the
            // cells written after it keep the conservative treatment OSC has always had here.
            _penUnmodellable = true;
            return consumed;
        }

        // A string escape, ESC P (DCS, a Sixel image), X, '^' or '_' to ST. A cell cannot hold an image, so it is left out, but
        // whole: its data used to be written into the cells as text. It says nothing about the pen.
        if (text.Length >= 2 && text[1] is 'P' or 'X' or '^' or '_')
        {
            var end = text[2..].IndexOf("\e\\");
            return end < 0 ? text.Length : end + 4;
        }

        _penUnmodellable = true;
        return Math.Min(2, text.Length);
    }

    /// <summary>
    /// Applies an OSC 8 hyperlink body — <c>8;params;URI</c>, the part between <c>ESC ]</c> and the
    /// terminator — to <see cref="_link"/>. An empty URI closes the open link, which is how OSC 8 says so.
    /// False when the body is some other OSC, leaving the caller to treat it as unmodellable.
    /// <para>
    /// <c>params</c> is parsed only far enough to skip it. Its one defined key is <c>id=</c>, whose purpose
    /// is to tell a terminal that two DISCONTIGUOUS runs are one link — and here that is already implied by
    /// the runs carrying equal URLs, because the link lives on the cell rather than on the write that
    /// produced it. (The emitter still sends an id; see <c>ConsoleCellSink.SetLink</c> for why it must.)
    /// </para>
    /// </summary>
    private bool TryApplyHyperlink(ReadOnlySpan<char> body)
    {
        if (!body.StartsWith("8;"))
        {
            return false;
        }

        var rest = body[2..];
        var semicolon = rest.IndexOf(';');
        if (semicolon < 0)
        {
            // "8;" with no second separator is malformed: the URI field is not optional. Refusing it here
            // rather than reading the params as a URI keeps a broken sequence from binding every following
            // cell to a nonsense target.
            return false;
        }

        var uri = rest[(semicolon + 1)..];
        _link = uri.IsEmpty ? null : uri.ToString();
        return true;
    }

    /// <summary>
    /// Applies an SGR parameter list to the pen. False when ANY parameter is outside the vocabulary
    /// <see cref="VtStyle"/> emits — the caller then marks the pen unmodellable rather than silently
    /// carrying a pen that is only mostly right, because a wrong pen shows up as a MISSING repaint.
    /// </summary>
    private bool TryApplySgr(ReadOnlySpan<char> pars)
    {
        // A bare "\e[m" means reset, as does "\e[0m".
        if (pars.IsEmpty)
        {
            ResetPen();
            return true;
        }

        Span<int> codes = stackalloc int[16];
        var n = 0;
        var value = 0;
        var any = false;

        foreach (var ch in pars)
        {
            if (char.IsAsciiDigit(ch)) { value = value * 10 + (ch - '0'); any = true; continue; }
            if (ch != ';') return false;
            if (n >= codes.Length) return false;
            codes[n++] = any ? value : 0;
            value = 0;
            any = false;
        }
        if (n >= codes.Length) return false;
        codes[n++] = any ? value : 0;

        for (var i = 0; i < n; i++)
        {
            switch (codes[i])
            {
                case 0: ResetPen(); break;
                case 1: _bold = true; break;
                case 22: _bold = false; break;
                case 7: _reverse = true; break;
                case 27: _reverse = false; break;

                // Truecolor: 38;2;r;g;b and 48;2;r;g;b — the only extended forms VtStyle produces.
                case 38 or 48 when i + 4 < n && codes[i + 1] == 2:
                    {
                        var colour = new RGBAColor32((byte)codes[i + 2], (byte)codes[i + 3], (byte)codes[i + 4], 0xff);
                        _pen = codes[i] == 38 ? _pen with { Foreground = colour } : _pen with { Background = colour };
                        i += 4;
                        break;
                    }

                // Default fg / bg. These have to round-trip as a MODELLED pen rather than fall through to
                // unmodellable: they are how a caller says "the terminal's own colour here", which is the
                // only way a cell can mean that at all (alpha zero — see VtStyle.IsUnstated). Treating them
                // as unparseable would make every such cell Opaque and defeat the diff on entire rows.
                case 39: _pen = _pen with { Foreground = default }; break;
                case 49: _pen = _pen with { Background = default }; break;

                case >= 30 and <= 37: _pen = _pen with { Foreground = ((SgrColor)(codes[i] - 30)).ToRgba() }; break;
                case >= 90 and <= 97: _pen = _pen with { Foreground = ((SgrColor)(codes[i] - 82)).ToRgba() }; break;
                case >= 40 and <= 47: _pen = _pen with { Background = ((SgrColor)(codes[i] - 40)).ToRgba() }; break;
                case >= 100 and <= 107: _pen = _pen with { Background = ((SgrColor)(codes[i] - 92)).ToRgba() }; break;

                default: return false;
            }
        }

        return true;
    }

    private void ResetPen()
    {
        _pen = default;
        _reverse = false;
        _bold = false;
        // A reset is something we DO understand, so it also clears the unmodellable state: whatever we
        // could not parse, the pen is now known again.
        _penUnmodellable = false;

        // _link is deliberately NOT cleared. SGR and OSC 8 are separate state in a real terminal — \e[0m
        // resets colour and attributes and leaves an open hyperlink open; only OSC 8 with an empty URI
        // closes one. Clearing it here would also break the natural way to write a linked run, which is
        // to state the pen inside the link (see CellLayout.DrawText).
    }
}
