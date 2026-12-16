using System.Text;
using Console.Lib;
using DIR.Lib;

namespace ImgCat;

/// <summary>Draws a placed picture into an area of cells: a sixel image, or half blocks where the terminal has no sixel.</summary>
internal sealed class Frame(VirtualTerminal terminal, int columns, int rows)
{
    private readonly bool _sixel = terminal.HasSixelSupport;

    // A half block is one pixel wide and half a cell high.
    private (int Width, int Height) Cell => _sixel ? (terminal.CellSize.Width, terminal.CellSize.Height) : (1, 2);

    public int Columns => columns;
    public int Rows => rows;
    public bool Sixel => _sixel;
    public int PixelWidth => columns * Cell.Width;
    public int PixelHeight => rows * Cell.Height;

    /// <summary>The cells a placement covers, centred in the area.</summary>
    public (int Column, int Row, int Columns, int Rows) CellsOf(Placement place)
    {
        var (w, h) = ((place.Width + Cell.Width - 1) / Cell.Width, (place.Height + Cell.Height - 1) / Cell.Height);
        return ((columns - w) / 2, (rows - h) / 2, w, h);
    }

    /// <summary>Writes the picture from the cursor on; half-block rows after the first start at <paramref name="column"/>.</summary>
    public void Paint(Picture picture, Placement place, TextWriter output, int? column = null)
    {
        var backdrop = terminal.Palette.Background ?? new RGBAColor32(0, 0, 0, 255);
        var pixels = ImageResampler.Paint(picture.Pixels, picture.Width, picture.Height, place.Left, place.Top, place.Zoom,
            place.Width, place.Height, backdrop);
        if (_sixel)
        {
            SixelQuantizer.Reduce(pixels, place.Width, place.Height);
            output.Write(SixelEncoder.EncodeToString(pixels, place.Width, place.Height, channels: 4));
            return;
        }

        var blocks = new StringWriter { NewLine = "\n" };
        BoxRenderer.EncodeHalfBlock(pixels, place.Width, place.Height, blocks);
        var next = column is { } c ? new StringBuilder("\e[0m\r\n").Append(c > 0 ? $"\e[{c}C" : "").ToString() : "\r\n";
        output.Write(string.Join(next, blocks.ToString().TrimEnd('\n').Split('\n')));
    }
}
