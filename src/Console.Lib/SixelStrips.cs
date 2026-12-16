using System.Buffers;

namespace Console.Lib;

/// <summary>
/// A photograph, or any picture with more than a few colours, as sixel in close to true colour: one sixel image for each row
/// of terminal cells.
/// <para>
/// One sixel image has 255 colours here (<see cref="SixelEncoder"/>). That is a limit of the image and not of the screen: a
/// terminal turns an image into pixels as it arrives, so images under one another each have 255 of their own. Cut into strips
/// of one row of cells, a picture has that many for every 20 or so pixel rows, chosen for those rows, with the rest dithered
/// (checked in Windows Terminal 1.25, where the cuts do not show; a palette defined anew WITHIN one image there recolours all
/// of it).
/// </para>
/// <para>
/// A strip is also one row of text to whoever prints it, so a picture can be indented, scrolled and clipped by rows, where one
/// tall image covers rows its writer does not know of.
/// </para>
/// <para>
/// For a drawn surface (flat colours, text, a board) <see cref="SixelEncoder"/> is the one to use: it is exact there, faster, and
/// can write part of a surface.
/// </para>
/// </summary>
public static class SixelStrips
{
    /// <summary>
    /// Encodes a picture into one sixel image for each <paramref name="cellHeight"/> pixel rows, top to bottom; the last may be
    /// lower. Each entry is a whole escape sequence without a line break. To show them, write each at the same column of the next
    /// row, for instance joined by <c>"\r\n"</c>.
    /// </summary>
    /// <param name="rgba">The picture, 4 bytes a pixel, row by row. A pixel with alpha 0 is not painted; other alpha is ignored.</param>
    /// <param name="cellHeight">The height of a terminal row in pixels (<see cref="ITerminalViewport.CellSize"/>). A strip of another
    /// height leaves gaps or overlaps.</param>
    public static string[] Encode(ReadOnlyMemory<byte> rgba, int width, int height, int cellHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellHeight);
        if (rgba.Length < (long)width * height * 4)
        {
            throw new ArgumentException($"{width}x{height} pixels take {(long)width * height * 4} bytes, not {rgba.Length}.", nameof(rgba));
        }

        if (width == 0 || height == 0) return [];

        var strips = new string[(height - 1) / cellHeight + 1];
        Parallel.For(0, strips.Length, () => new Worker(width, Math.Min(cellHeight, height)), (i, _, worker) =>
        {
            var top = i * cellHeight;
            var rows = Math.Min(cellHeight, height - top);
            strips[i] = worker.Encode(rgba.Span.Slice(top * width * 4, rows * width * 4), rows);
            return worker;
        }, static worker => worker.Dispose());
        return strips;
    }

    private sealed class Worker(int width, int rows) : IDisposable
    {
        private readonly SixelQuantizer _quantizer = new();
        private readonly byte[] _index = ArrayPool<byte>.Shared.Rent(width * rows);
        private readonly int[] _palette = new int[SixelQuantizer.MaxColors];

        public string Encode(ReadOnlySpan<byte> strip, int height)
        {
            var colours = _quantizer.Map(strip, width, _index, _palette);
            return SixelEncoder.EncodeIndexedToString(_index, _palette, colours, width, height);
        }

        public void Dispose()
        {
            _quantizer.Dispose();
            ArrayPool<byte>.Shared.Return(_index);
        }
    }
}
