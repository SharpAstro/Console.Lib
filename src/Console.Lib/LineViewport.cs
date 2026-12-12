using System.Text;

namespace Console.Lib;

/// <summary>
/// A one-row <see cref="ITerminalViewport"/> that collects what is painted into it as a string, for an app that
/// builds its own line rather than drawing a screen: paint a <see cref="CellMeter"/> (or any one-row painter) into
/// it and take <see cref="ToString"/>, escapes and all, to write as part of a status line or a log line.
/// <para>
/// A string has no cells to go back to, so writes go left to right on row 0. Moving the cursor ahead pads the gap
/// with spaces; moving it back, or to another row, throws, as does <see cref="WriteLine"/>. The column the next
/// write lands at is counted with <see cref="VtText.Width"/>, so escapes take none.
/// </para>
/// <para>
/// <see cref="CellSize"/> is nominal (10 x 20 pixels): a line has no pixels, and a painter that asks for them
/// (a Sixel image) has nothing real to size against here.
/// </para>
/// </summary>
public sealed class LineViewport : ITerminalViewport
{
    private readonly StringBuilder _line = new();
    private readonly int _width;
    private int _column;

    /// <param name="width">The viewport's width in cells, which a painter lays out against.</param>
    /// <param name="colorMode">The escapes the painters write: <see cref="ColorMode.Sgr16"/> by default, the theme's own 16 colours.</param>
    public LineViewport(int width, ColorMode colorMode = ColorMode.Sgr16)
        : this(width, colorMode, palette: null)
    {
    }

    /// <param name="width">The viewport's width in cells, which a painter lays out against.</param>
    /// <param name="colorMode">The escapes the painters write, such as <see cref="ColorMode.Sgr16"/>, the theme's own 16 colours.</param>
    /// <param name="palette">
    /// The colours the terminal shows, which painters judge contrast on; null is <see cref="TerminalPalette.Nominal"/>.
    /// A program that cannot ask its terminal passes <see cref="TerminalPalette.FromEnvironment"/>.
    /// </param>
    public LineViewport(int width, ColorMode colorMode, TerminalPalette? palette)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        _width = width;
        ColorMode = colorMode;
        Palette = palette ?? TerminalPalette.Nominal;
    }

    public (int Column, int Row) Offset => (0, 0);

    public (int Width, int Height) Size => (_width, 1);

    public TermCell CellSize => new(10, 20);

    public ColorMode ColorMode { get; }

    public TerminalPalette Palette { get; }

    public void SetCursorPosition(int left, int top)
    {
        if (top != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(top), top, "A LineViewport has one row, row 0.");
        }

        if (left < _column)
        {
            throw new InvalidOperationException(
                $"A LineViewport is written left to right: the cursor is at column {_column} and cannot go back to {left}.");
        }

        _line.Append(' ', left - _column);
        _column = left;
    }

    public void Write(string text)
    {
        _line.Append(text);
        _column += VtText.Width(text);
    }

    public void WriteLine(string? text = null)
        => throw new NotSupportedException("A LineViewport has one row; there is no next line to move to.");

    public void Flush()
    {
    }

    public Stream OutputStream => Stream.Null;

    /// <summary>What was painted, escapes included.</summary>
    public override string ToString() => _line.ToString();
}
