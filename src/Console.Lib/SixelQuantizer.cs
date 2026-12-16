using System.Runtime.InteropServices;

namespace Console.Lib;

/// <summary>
/// Reduces a picture to colours a sixel image can carry, before <see cref="SixelEncoder"/> encodes it. The encoder keeps the
/// 255 most FREQUENT colours and moves every other pixel to the nearest of them, which suits a drawn surface (a few flat
/// colours and their antialiasing). In a photograph the frequent colours are all alike, so its rare ones (the colour of a
/// star, a highlight) are lost and its gradients turn into bands.
/// <para>
/// Here the palette comes from splitting the colours where they vary most (each split takes the box with the largest summed
/// squared deviation and cuts it at its mean, on its widest channel), with a colour counting by the square root of its
/// pixels, so a small but distant colour gets a slot of its own.
/// What is left over is spread to the neighbouring pixels (Floyd and Steinberg), which keeps a gradient smooth. A picture
/// that already has at most 255 colours is left as it is.
/// </para>
/// <para>
/// <b>Strips.</b> The 255 are a limit of one sixel image, not of the screen: a terminal turns an image into pixels as it
/// arrives, so images under one another each have 255 of their own. Cut into strips of one row of cells, a picture has that
/// many for every 20 pixel rows, which is close to true colour (checked in Windows Terminal 1.25, 2026-12-16; a palette
/// redefined WITHIN one image there recolours all of it). Each strip gets its palette here and the spread runs on from one to
/// the next, so the cut does not show. The caller encodes the strips as images of their own.
/// </para>
/// <para>
/// A sixel palette states a channel as a whole percentage, so there are 101 levels, not 256. The palette is chosen on those
/// levels, and the error spread is measured against what the terminal will show, so that loss is dithered as well.
/// </para>
/// </summary>
internal static class SixelQuantizer
{
    /// <summary>The colours <see cref="SixelEncoder"/> keeps without a loss.</summary>
    internal const int MaxColors = 255;

    private const int BinBits = 6;
    private const int BinShift = 8 - BinBits;
    private const int BinCount = 1 << (3 * BinBits);

    private struct Bin
    {
        public long Count;
        public double Red, Green, Blue;       // summed while the pixels are counted, then the mean
        public double Weight;
    }

    private sealed class Box(int start, int length)
    {
        public readonly int Start = start;
        public readonly int Length = length;
        public double Red, Green, Blue;       // the weighted mean
        public double Deviation;              // weighted, summed squared, over all three channels
        public int Axis;                      // the channel with the most of it
    }

    /// <summary>Rewrites opaque RGBA <paramref name="pixels"/> in place, to at most <see cref="MaxColors"/> colours in every strip
    /// of <paramref name="stripHeight"/> rows, counted from the top.</summary>
    public static void Reduce(byte[] pixels, int width, int height, int stripHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stripHeight);
        var palettes = new (byte Red, byte Green, byte Blue)[]?[(height + stripHeight - 1) / stripHeight];
        // The histogram is 10 MB and a strip touches little of it, so each worker keeps one and clears only what it used.
        Parallel.For(0, palettes.Length, static () => new Bin[BinCount], (strip, _, histogram) =>
        {
            var first = strip * stripHeight;
            var rows = pixels.AsSpan(first * width * 4, Math.Min(stripHeight, height - first) * width * 4);
            palettes[strip] = FewColors(rows) ? null : BuildPalette(rows, histogram);
            return histogram;
        }, static _ => { });

        Dither(pixels, width, height, stripHeight, palettes);
    }

    private static bool FewColors(ReadOnlySpan<byte> pixels)
    {
        var seen = new HashSet<int>(MaxColors + 1);
        var last = -1;
        foreach (var pixel in MemoryMarshal.Cast<byte, int>(pixels))
        {
            if (pixel == last) continue;
            last = pixel;
            if (seen.Add(pixel) && seen.Count > MaxColors) return false;
        }

        return true;
    }

    private static int BinOf(int red, int green, int blue)
        => (red >> BinShift) << (2 * BinBits) | (green >> BinShift) << BinBits | blue >> BinShift;

    /// <param name="histogram">All zero, and all zero again afterwards.</param>
    private static (byte Red, byte Green, byte Blue)[] BuildPalette(ReadOnlySpan<byte> pixels, Bin[] histogram)
    {
        var used = new List<int>();
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var at = BinOf(pixels[i], pixels[i + 1], pixels[i + 2]);
            ref var bin = ref histogram[at];
            if (bin.Count++ == 0) used.Add(at);
            bin.Red += pixels[i];
            bin.Green += pixels[i + 1];
            bin.Blue += pixels[i + 2];
        }

        var bins = new Bin[used.Count];
        for (var i = 0; i < bins.Length; i++)
        {
            bins[i] = histogram[used[i]];
            histogram[used[i]] = default;
            ref var bin = ref bins[i];
            (bin.Red, bin.Green, bin.Blue) = (bin.Red / bin.Count, bin.Green / bin.Count, bin.Blue / bin.Count);
            // Not the count itself: a background of a million pixels would take most of the slots for shades the dither
            // makes anyway, and leave a star of fifty pixels without its colour, which no mix of the others can make.
            bin.Weight = Math.Sqrt(bin.Count);
        }

        var boxes = new List<Box>(MaxColors) { Measure(bins, 0, bins.Length) };
        while (boxes.Count < MaxColors)
        {
            var widest = -1;
            for (var i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Length > 1 && (widest < 0 || boxes[i].Deviation > boxes[widest].Deviation)) widest = i;
            }

            if (widest < 0 || boxes[widest].Deviation <= 0) break;

            var box = boxes[widest];
            var cut = Split(bins, box);
            boxes[widest] = Measure(bins, box.Start, cut - box.Start);
            boxes.Add(Measure(bins, cut, box.Start + box.Length - cut));
        }

        var palette = new HashSet<(byte, byte, byte)>(boxes.Count);
        foreach (var box in boxes) palette.Add((OnPercent(box.Red), OnPercent(box.Green), OnPercent(box.Blue)));
        return [.. palette];
    }

    private static double Channel(in Bin bin, int axis) => axis switch { 0 => bin.Red, 1 => bin.Green, _ => bin.Blue };

    private static Box Measure(Bin[] bins, int start, int length)
    {
        var box = new Box(start, length);
        double weight = 0, red = 0, green = 0, blue = 0;
        foreach (ref readonly var bin in bins.AsSpan(start, length))
        {
            weight += bin.Weight;
            red += bin.Red * bin.Weight;
            green += bin.Green * bin.Weight;
            blue += bin.Blue * bin.Weight;
        }

        (box.Red, box.Green, box.Blue) = (red / weight, green / weight, blue / weight);
        Span<double> deviation = stackalloc double[3];
        foreach (ref readonly var bin in bins.AsSpan(start, length))
        {
            var (r, g, b) = (bin.Red - box.Red, bin.Green - box.Green, bin.Blue - box.Blue);
            deviation[0] += r * r * bin.Weight;
            deviation[1] += g * g * bin.Weight;
            deviation[2] += b * b * bin.Weight;
        }

        box.Deviation = deviation[0] + deviation[1] + deviation[2];
        box.Axis = deviation[0] >= deviation[1] && deviation[0] >= deviation[2] ? 0 : deviation[1] >= deviation[2] ? 1 : 2;
        return box;
    }

    /// <summary>Moves the box's bins at or under its mean, on its widest channel, to the front; returns where the rest start.
    /// Both sides get at least one bin, since the channel varies there.</summary>
    private static int Split(Bin[] bins, Box box)
    {
        var mean = box.Axis switch { 0 => box.Red, 1 => box.Green, _ => box.Blue };
        var end = box.Start + box.Length;
        var cut = box.Start;
        for (var i = box.Start; i < end; i++)
        {
            if (Channel(bins[i], box.Axis) > mean) continue;
            (bins[cut], bins[i]) = (bins[i], bins[cut]);
            cut++;
        }

        return Math.Clamp(cut, box.Start + 1, end - 1);
    }

    /// <summary>The 8-bit value that <see cref="SixelEncoder"/> writes as the whole percentage nearest <paramref name="value"/>:
    /// it writes the percentage rounded down, so this is the smallest value that reaches it.</summary>
    internal static byte OnPercent(double value)
    {
        var percent = (int)Math.Round(Math.Clamp(value, 0, 255) * 100 / 255);
        return (byte)((percent * 255 + 99) / 100);
    }

    /// <summary>What a terminal shows for a value <see cref="OnPercent"/> gave.</summary>
    internal static float Shown(byte value) => value * 100 / 255 * 2.55f;

    private static void Dither(byte[] pixels, int width, int height, int stripHeight, (byte Red, byte Green, byte Blue)[]?[] palettes)
    {
        (byte Red, byte Green, byte Blue)[]? palette = null;
        (float Red, float Green, float Blue)[] shown = [];
        var nearest = new short[BinCount];

        // One pixel of margin on each side, so the spread needs no edge test.
        var row = new float[(width + 2) * 3];
        var below = new float[(width + 2) * 3];
        for (var y = 0; y < height; y++)
        {
            if (y % stripHeight == 0 && (palette = palettes[y / stripHeight]) is not null)
            {
                shown = Array.ConvertAll(palette, static c => (Shown(c.Red), Shown(c.Green), Shown(c.Blue)));
                Array.Fill(nearest, (short)-1);
            }

            if (palette is null)
            {
                // A strip that is kept as it is takes no spread and leaves none.
                Array.Clear(row);
                continue;
            }

            // Every other row runs backwards: always in one direction the spread draws diagonal worms in flat areas.
            var step = (y & 1) == 0 ? 1 : -1;
            var x = step > 0 ? 0 : width - 1;
            for (var n = 0; n < width; n++, x += step)
            {
                var at = (y * width + x) * 4;
                var e = (x + 1) * 3;
                var red = Math.Clamp(pixels[at] + row[e], 0, 255);
                var green = Math.Clamp(pixels[at + 1] + row[e + 1], 0, 255);
                var blue = Math.Clamp(pixels[at + 2] + row[e + 2], 0, 255);

                ref var found = ref nearest[BinOf((int)red, (int)green, (int)blue)];
                if (found < 0) found = (short)Nearest(shown, (int)red, (int)green, (int)blue);
                var c = palette[found];
                (pixels[at], pixels[at + 1], pixels[at + 2]) = (c.Red, c.Green, c.Blue);

                var s = shown[found];
                Spread(row, below, e, step * 3, red - s.Red, green - s.Green, blue - s.Blue);
            }

            (row, below) = (below, row);
            Array.Clear(below);
        }
    }

    private static void Spread(float[] row, float[] below, int at, int step, float red, float green, float blue)
    {
        Add(row, at + step, 7f / 16);
        Add(below, at - step, 3f / 16);
        Add(below, at, 5f / 16);
        Add(below, at + step, 1f / 16);

        void Add(float[] line, int to, float share)
        {
            line[to] += red * share;
            line[to + 1] += green * share;
            line[to + 2] += blue * share;
        }
    }

    /// <summary>The palette colour nearest the middle of the bin (<paramref name="red"/>, ...) falls in.</summary>
    private static int Nearest((float Red, float Green, float Blue)[] shown, int red, int green, int blue)
    {
        const float half = (1 << BinShift) / 2f - 0.5f;
        var (r, g, b) = ((red >> BinShift << BinShift) + half, (green >> BinShift << BinShift) + half, (blue >> BinShift << BinShift) + half);
        var best = 0;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < shown.Length; i++)
        {
            var (dr, dg, db) = (shown[i].Red - r, shown[i].Green - g, shown[i].Blue - b);
            var distance = dr * dr + dg * dg + db * db;
            if (distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }

        return best;
    }
}
