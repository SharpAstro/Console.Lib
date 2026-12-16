using DIR.Lib;

namespace Console.Lib;

/// <summary>
/// Paints a part of an RGBA image (8 bits a channel, row-major, straight alpha) at a zoom, over a solid backdrop. Below
/// 1:1 every destination pixel is the mean of the source pixels it covers, weighted by their alpha, so a small star keeps
/// its light instead of falling between samples; at 1:1 and above it is the nearest source pixel, so a pixel stays a
/// square that can be judged.
/// </summary>
internal static class ImageResampler
{
    /// <param name="left">The source column the destination's left edge shows.</param>
    /// <param name="top">The source row the destination's top edge shows.</param>
    /// <param name="zoom">Destination pixels a source pixel.</param>
    /// <returns><paramref name="width"/> by <paramref name="height"/> opaque RGBA pixels.</returns>
    public static byte[] Paint(byte[] source, int sourceWidth, int sourceHeight, double left, double top, double zoom,
        int width, int height, RGBAColor32 backdrop)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(zoom);
        var destination = new byte[width * height * 4];
        var columns = Spans(left, zoom, width, sourceWidth);
        var rows = Spans(top, zoom, height, sourceHeight);

        Parallel.For(0, height, y =>
        {
            var (firstRow, endRow) = rows[y];
            var at = y * width * 4;
            for (var x = 0; x < width; x++, at += 4)
            {
                var (firstColumn, endColumn) = columns[x];
                long red = 0, green = 0, blue = 0, alpha = 0;
                for (var sy = firstRow; sy < endRow; sy++)
                {
                    var from = ((long)sy * sourceWidth + firstColumn) * 4;
                    for (var sx = firstColumn; sx < endColumn; sx++, from += 4)
                    {
                        int a = source[from + 3];
                        red += source[from] * a;
                        green += source[from + 1] * a;
                        blue += source[from + 2] * a;
                        alpha += a;
                    }
                }

                var whole = 255L * (endRow - firstRow) * (endColumn - firstColumn);
                var bare = whole - alpha;
                destination[at] = (byte)((red + backdrop.Red * bare + whole / 2) / whole);
                destination[at + 1] = (byte)((green + backdrop.Green * bare + whole / 2) / whole);
                destination[at + 2] = (byte)((blue + backdrop.Blue * bare + whole / 2) / whole);
                destination[at + 3] = 255;
            }
        });

        return destination;
    }

    /// <summary>The source pixels [First, End) each destination pixel covers along one axis: at least one, and all inside the source.</summary>
    private static (int First, int End)[] Spans(double start, double zoom, int length, int sourceLength)
    {
        var spans = new (int, int)[length];
        for (var i = 0; i < length; i++)
        {
            var first = Math.Clamp((int)Math.Floor(start + i / zoom), 0, sourceLength - 1);
            var end = zoom >= 1 ? first + 1 : (int)Math.Floor(start + (i + 1) / zoom);
            spans[i] = (first, Math.Clamp(end, first + 1, sourceLength));
        }

        return spans;
    }
}
