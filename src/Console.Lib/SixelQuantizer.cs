using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Console.Lib;

/// <summary>
/// Turns one strip of a picture into at most 255 colours and an index for every pixel, for <see cref="SixelStrips"/>.
/// <see cref="SixelEncoder"/> keeps the 255 most FREQUENT colours and moves every other pixel to the nearest of them, which suits
/// a drawn surface (a few flat colours and their antialiasing). In a photograph the frequent colours are all alike, so its rare
/// ones (the colour of a star, a highlight) are lost and its gradients turn into bands.
/// <para>
/// Here the palette comes from splitting the colours where they vary most (each split takes the box with the largest summed
/// squared deviation and cuts it at its mean, on its widest channel), so a small but distant colour gets a slot of its own.
/// What is left over is spread to the neighbouring pixels (Floyd and Steinberg), which keeps a gradient smooth. A strip that
/// has at most 255 colours keeps them as they are.
/// </para>
/// <para>
/// A sixel palette states a channel as a whole percentage, so there are 101 levels, not 256. The palette is chosen on those
/// levels, and the error spread is measured against what the terminal will show, so that loss is dithered as well.
/// </para>
/// <para>
/// A strip is worked out from its own pixels alone, so strips can be done side by side. Handing the spread on from the strip
/// above was tried, and the rows beside a cut came no closer to the picture by it (star fields and gradients, 4x4 means).
/// </para>
/// <para>
/// An instance is one worker's tables, 1.5 MB of them and rented, so it is kept for many strips. It is not thread-safe.
/// </para>
/// </summary>
internal sealed class SixelQuantizer : IDisposable
{
    /// <summary>The colours one sixel image can have here: the index after the last one stands for a pixel not painted.</summary>
    internal const int MaxColors = SixelEncoder.MaxColors;

    private const int BinBits = 6;
    private const int BinShift = 8 - BinBits;
    private const int BinCount = 1 << (3 * BinBits);
    private const byte NotLookedUp = 0xFF;

    private struct Bin
    {
        public int Count;
        public double Red, Green, Blue;       // summed while the pixels are counted, then the mean
    }

    private sealed class Box(int start, int length)
    {
        public readonly int Start = start;
        public readonly int Length = length;
        public double Red, Green, Blue;       // the mean of its pixels
        public double Deviation;              // of its pixels from that, summed squared, over all three channels
        public int Axis;                      // the channel with the most of it
    }

    // 1 + the bin's place in _bins, 0 for a colour not seen. All zero between strips.
    private readonly int[] _placeOf = Cleared(ArrayPool<int>.Shared.Rent(BinCount));
    private readonly byte[] _nearest = ArrayPool<byte>.Shared.Rent(BinCount);
    private Bin[] _bins = ArrayPool<Bin>.Shared.Rent(4096);

    private readonly Dictionary<uint, byte> _exact = new(MaxColors + 1);
    private readonly Vector128<float>[] _shown = new Vector128<float>[MaxColors];
    private readonly float[] _reds = new float[MaxColors + 1], _greens = new float[MaxColors + 1], _blues = new float[MaxColors + 1];
    private Vector128<float>[] _row = [], _below = [];

    private static int[] Cleared(int[] table)
    {
        Array.Clear(table);
        return table;
    }

    public void Dispose()
    {
        ArrayPool<int>.Shared.Return(_placeOf);
        ArrayPool<byte>.Shared.Return(_nearest);
        ArrayPool<Bin>.Shared.Return(_bins);
    }

    /// <summary>
    /// Gives each pixel of an RGBA <paramref name="strip"/> its place in <paramref name="palette"/>, or
    /// <see cref="SixelEncoder.TransparentIndex"/> where its alpha is 0. Returns the size of the palette, 0 when nothing is painted.
    /// </summary>
    /// <param name="index">Room for the strip's pixels.</param>
    /// <param name="palette">Room for <see cref="MaxColors"/> colours, as <see cref="SixelEncoder"/> packs them.</param>
    public int Map(ReadOnlySpan<byte> strip, int width, Span<byte> index, Span<int> palette)
    {
        if (TryKeep(strip, index, palette, out var size)) return size;

        size = BuildPalette(strip, palette);
        Dither(strip, width, index, palette[..size]);
        return size;
    }

    /// <summary>Takes the strip's colours as they are, when they fit. Each is moved to the nearest percentage, no further.</summary>
    private bool TryKeep(ReadOnlySpan<byte> strip, Span<byte> index, Span<int> palette, out int size)
    {
        _exact.Clear();
        var pixels = MemoryMarshal.Cast<byte, uint>(strip);
        var last = 0u;
        var at = SixelEncoder.TransparentIndex;
        for (var i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] != last || i == 0)
            {
                last = pixels[i];
                var (red, green, blue, alpha) = (strip[i * 4], strip[i * 4 + 1], strip[i * 4 + 2], strip[i * 4 + 3]);
                if (alpha == 0)
                {
                    at = SixelEncoder.TransparentIndex;
                }
                else
                {
                    var colour = (uint)Pack(red, green, blue);
                    if (!_exact.TryGetValue(colour, out at))
                    {
                        if (_exact.Count == MaxColors)
                        {
                            size = 0;
                            return false;
                        }

                        at = (byte)_exact.Count;
                        palette[at] = Pack(OnPercent(red), OnPercent(green), OnPercent(blue));
                        _exact.Add(colour, at);
                    }
                }
            }

            index[i] = at;
        }

        size = _exact.Count;
        return true;
    }

    private static int Pack(byte red, byte green, byte blue) => red << 16 | green << 8 | blue;

    private static int BinOf(int red, int green, int blue)
        => (red >> BinShift) << (2 * BinBits) | (green >> BinShift) << BinBits | blue >> BinShift;

    private int BuildPalette(ReadOnlySpan<byte> strip, Span<int> palette)
    {
        var count = 0;
        for (var i = 0; i < strip.Length; i += 4)
        {
            if (strip[i + 3] == 0) continue;
            ref var place = ref _placeOf[BinOf(strip[i], strip[i + 1], strip[i + 2])];
            if (place == 0)
            {
                if (count == _bins.Length) Grow();
                _bins[count] = default;
                place = ++count;
            }

            ref var bin = ref _bins[place - 1];
            bin.Count++;
            bin.Red += strip[i];
            bin.Green += strip[i + 1];
            bin.Blue += strip[i + 2];
        }

        var bins = _bins.AsSpan(0, count);
        foreach (ref var bin in bins)
        {
            (bin.Red, bin.Green, bin.Blue) = (bin.Red / bin.Count, bin.Green / bin.Count, bin.Blue / bin.Count);
            // The mean of a bin's colours lies in the bin, so this finds its entry again.
            _placeOf[BinOf((int)bin.Red, (int)bin.Green, (int)bin.Blue)] = 0;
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

        _exact.Clear();
        foreach (var box in boxes)
        {
            var colour = Pack(OnPercent(box.Red), OnPercent(box.Green), OnPercent(box.Blue));
            if (_exact.TryAdd((uint)colour, 0)) palette[_exact.Count - 1] = colour;
        }

        return _exact.Count;
    }

    private void Grow()
    {
        var larger = ArrayPool<Bin>.Shared.Rent(_bins.Length * 2);
        _bins.CopyTo(larger, 0);
        ArrayPool<Bin>.Shared.Return(_bins);
        _bins = larger;
    }

    private static double Channel(in Bin bin, int axis) => axis switch { 0 => bin.Red, 1 => bin.Green, _ => bin.Blue };

    private static Box Measure(ReadOnlySpan<Bin> bins, int start, int length)
    {
        var box = new Box(start, length);
        double count = 0, red = 0, green = 0, blue = 0;
        foreach (ref readonly var bin in bins.Slice(start, length))
        {
            count += bin.Count;
            red += bin.Red * bin.Count;
            green += bin.Green * bin.Count;
            blue += bin.Blue * bin.Count;
        }

        (box.Red, box.Green, box.Blue) = (red / count, green / count, blue / count);
        double deviationRed = 0, deviationGreen = 0, deviationBlue = 0;
        foreach (ref readonly var bin in bins.Slice(start, length))
        {
            var (r, g, b) = (bin.Red - box.Red, bin.Green - box.Green, bin.Blue - box.Blue);
            deviationRed += r * r * bin.Count;
            deviationGreen += g * g * bin.Count;
            deviationBlue += b * b * bin.Count;
        }

        box.Deviation = deviationRed + deviationGreen + deviationBlue;
        box.Axis = deviationRed >= deviationGreen && deviationRed >= deviationBlue ? 0 : deviationGreen >= deviationBlue ? 1 : 2;
        return box;
    }

    /// <summary>Moves the box's bins at or under its mean, on its widest channel, to the front; returns where the rest start.
    /// Both sides get at least one bin, since the channel varies there.</summary>
    private static int Split(Span<Bin> bins, Box box)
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

    private void Dither(ReadOnlySpan<byte> strip, int width, Span<byte> index, ReadOnlySpan<int> palette)
    {
        for (var i = 0; i < palette.Length; i++)
        {
            (_reds[i], _greens[i], _blues[i]) = (Shown((byte)(palette[i] >> 16)), Shown((byte)(palette[i] >> 8)), Shown((byte)palette[i]));
            _shown[i] = Vector128.Create(_reds[i], _greens[i], _blues[i], 0);
        }

        _nearest.AsSpan(0, BinCount).Fill(NotLookedUp);

        // One pixel of margin on each side, so the spread needs no edge test.
        if (_row.Length < width + 2) (_row, _below) = (new Vector128<float>[width + 2], new Vector128<float>[width + 2]);
        Array.Clear(_row);
        Array.Clear(_below);

        var most = Vector128.Create(255f);
        for (var y = 0; y * width * 4 < strip.Length; y++)
        {
            var pixels = strip.Slice(y * width * 4, width * 4);
            var into = index.Slice(y * width, width);
            // Every other row runs backwards: always in one direction the spread draws diagonal worms in flat areas.
            var step = (y & 1) == 0 ? 1 : -1;
            var x = step > 0 ? 0 : width - 1;
            // What the pixel just done hands to the next one in the row, and to the three below it once they are complete.
            var ahead = Vector128<float>.Zero;
            for (var n = 0; n < width; n++, x += step)
            {
                var pixel = pixels.Slice(x * 4, 4);
                if (pixel[3] == 0)
                {
                    // Nothing is painted here, so nothing is owed either.
                    into[x] = SixelEncoder.TransparentIndex;
                    ahead = Vector128<float>.Zero;
                    continue;
                }

                var wanted = Vector128.Create(pixel[0], pixel[1], pixel[2], 0f) + _row[x + 1] + ahead;
                wanted = Vector128.Min(Vector128.Max(wanted, Vector128<float>.Zero), most);
                var level = Vector128.ConvertToInt32(wanted);
                var (red, green, blue) = (level.GetElement(0), level.GetElement(1), level.GetElement(2));
                ref var found = ref _nearest[BinOf(red, green, blue)];
                if (found == NotLookedUp) found = (byte)NearestToBin(red, green, blue, palette.Length);
                into[x] = found;

                var off = wanted - _shown[found];
                ahead = off * (7f / 16);
                _below[x + 1 - step] += off * (3f / 16);
                _below[x + 1] += off * (5f / 16);
                _below[x + 1 + step] += off * (1f / 16);
            }

            (_row, _below) = (_below, _row);
            Array.Clear(_below);
        }
    }

    /// <summary>The palette colour nearest the middle of the bin (<paramref name="red"/>, ...) falls in.</summary>
    private int NearestToBin(int red, int green, int blue, int colours)
    {
        const float half = (1 << BinShift) / 2f - 0.5f;
        return Nearest(_reds, _greens, _blues, colours, (red >> BinShift << BinShift) + half, (green >> BinShift << BinShift) + half,
            (blue >> BinShift << BinShift) + half);
    }

    /// <summary>The place of the colour nearest to (<paramref name="red"/>, ...), the first of them where several are equally near.</summary>
    /// <param name="reds">At least <paramref name="colours"/> rounded up to a multiple of four; what is past them is ignored.</param>
    internal static int Nearest(float[] reds, float[] greens, float[] blues, int colours, float red, float green, float blue)
    {
        var (r, g, b) = (Vector128.Create(red), Vector128.Create(green), Vector128.Create(blue));
        var nearest = Vector128.Create(float.MaxValue);
        var places = Vector128<int>.Zero;
        var place = Vector128.Create(0, 1, 2, 3);
        for (var i = 0; i < colours; i += 4, place += Vector128.Create(4))
        {
            var (dr, dg, db) = (Vector128.Create(reds, i) - r, Vector128.Create(greens, i) - g, Vector128.Create(blues, i) - b);
            var distance = dr * dr + dg * dg + db * db;
            var isNearer = Vector128.LessThan(distance, nearest).AsInt32() & Vector128.LessThan(place, Vector128.Create(colours));
            nearest = Vector128.ConditionalSelect(isNearer.AsSingle(), distance, nearest);
            places = Vector128.ConditionalSelect(isNearer, place, places);
        }

        var best = 0;
        for (var lane = 1; lane < 4; lane++)
        {
            var (distance, shortest) = (nearest.GetElement(lane), nearest.GetElement(best));
            if (distance < shortest || distance == shortest && places.GetElement(lane) < places.GetElement(best)) best = lane;
        }

        return places.GetElement(best);
    }
}
