namespace Console.Lib;

public interface ITerminalViewport
{
    (int Column, int Row) Offset { get; }
    (int Width, int Height) Size { get; }
    void SetCursorPosition(int left, int top);
    void Write(string text);
    void WriteLine(string? text = null);
    TermCell CellSize { get; }

    /// <summary>
    /// Prepares for RAW bytes about to be written to <see cref="OutputStream"/> — a Sixel blit — by
    /// flushing any buffered cell output and positioning the terminal's real cursor.
    /// <para>
    /// Needed because raw bytes bypass <see cref="Write"/> entirely, so on a buffered terminal
    /// <see cref="SetCursorPosition"/> moves only the BUFFER's cursor and the blit would land wherever the
    /// real cursor was left. The default is today's behaviour, so an unbuffered terminal is unaffected.
    /// </para>
    /// </summary>
    void BeginRawOutput(int column, int row) => SetCursorPosition(column, row);

    /// <summary>
    /// Declares that raw output owns this cell region, so a diffing terminal never paints a glyph over it —
    /// which would punch a hole in the picture. No-op unless the terminal is buffered.
    /// </summary>
    void MarkRawRegion(int column, int row, int width, int height) { }

    /// <summary>
    /// Parks the terminal's REAL cursor at a viewport cell as the text caret, applied at the end of the
    /// next <see cref="Flush"/>. The terminal draws — and blinks — the caret itself, which is what buys the
    /// thin editor bar (<see cref="CaretStyle.BlinkingBar"/>): a painted caret can never be thinner than a
    /// cell, nor blink without repaint traffic. Sticky until <see cref="HideCaret"/> — the caller that owns
    /// focus decides when the caret goes away, because an on-demand painter may not re-render (and so could
    /// not re-request it) every frame. Default no-op, so surfaces without a real cursor (test fakes,
    /// capture buffers) ignore it.
    /// </summary>
    void SetCaret(int column, int row, CaretStyle style) { }

    /// <summary>Withdraws a caret parked by <see cref="SetCaret"/>: the real cursor hides again at the end
    /// of the next <see cref="Flush"/>. Default no-op.</summary>
    void HideCaret() { }

    /// <summary>
    /// Sets the terminal window title (OSC 2). The first title pushes the user's current one onto the xterm
    /// title stack, and disposing the terminal pops it, so the previous title comes back on exit. Control
    /// characters are stripped. Two edge cases: <c>null</c> is ignored (it does not reset the title; the pop on
    /// dispose does), and a title that is empty after stripping (for example <c>""</c> or only control
    /// characters) is a real title, so it sets an empty window title. Default no-op, so surfaces without a title
    /// (test fakes, capture buffers) ignore it.
    /// </summary>
    string? Title { set { } }

    /// <summary>Viewport size in pixels (columns * cellWidth, rows * cellHeight).</summary>
    (uint Width, uint Height) PixelSize
    {
        get
        {
            var (cols, rows) = Size;
            var cell = CellSize;
            return ((uint)cols * cell.Width, (uint)rows * cell.Height);
        }
    }
    void Flush();
    Stream OutputStream { get; }

    /// <summary>Color mode supported by this terminal. Defaults to SGR-16.</summary>
    ColorMode ColorMode => ColorMode.Sgr16;

    /// <summary>
    /// The colours this terminal shows, which a painter judges contrast on (<see cref="CellMeter"/>). Defaults to
    /// <see cref="TerminalPalette.Nominal"/>, not known, which judges as Console.Lib did before 5.51.
    /// </summary>
    TerminalPalette Palette => TerminalPalette.Nominal;

    /// <summary>
    /// How this terminal spells a named icon. Defaults to <see cref="CellIconStyle.Plain"/>; a host that knows its terminal
    /// draws emoji two cells wide may choose <see cref="CellIconStyle.Emoji"/> (<see cref="VirtualTerminal.IconStyle"/>).
    /// </summary>
    CellIconStyle IconStyle => CellIconStyle.Plain;
}

public static class TerminalViewportExtensions
{
    /// <summary>
    /// Overwrites the current line with <paramref name="text"/> using carriage return,
    /// padding with spaces to erase any previous content. Does not advance to the next line.
    /// </summary>
    public static void WriteInPlace(this ITerminalViewport terminal, string text)
    {
        var padding = Math.Max(0, terminal.Size.Width - text.Length);
        terminal.Write($"\r{text}{new string(' ', padding)}\r{text}");
    }
}
