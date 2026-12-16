using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class SixelStripsTests
{
    private const int Width = 320, Height = 200, Cell = 20;

    /// <summary>A dark sky with a gradient and a grain, and one small star of a colour nothing else has.</summary>
    private static byte[] Sky(int width = Width, int height = Height, int seed = 7)
    {
        var random = new Random(seed);
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var isStar = x is >= 100 and < 106 && y is >= 82 and < 88;
                Set(pixels, width, x, y, isStar ? (255, 255, 120) : (30 + x * 60 / width + random.Next(12),
                    30 + y * 60 / height + random.Next(12), 45 + random.Next(12)));
            }
        }

        return pixels;
    }

    private static void Set(byte[] pixels, int width, int x, int y, (int Red, int Green, int Blue) colour, byte alpha = 255)
    {
        var at = (y * width + x) * 4;
        (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = ((byte)colour.Red, (byte)colour.Green, (byte)colour.Blue, alpha);
    }

    private static SixelReader[] Encode(byte[] pixels, int width = Width, int height = Height, int cell = Cell)
        => Array.ConvertAll(SixelStrips.Encode(pixels, width, height, cell), SixelReader.Read);

    /// <summary>The mean of shown minus wanted over a square, for each channel, in 255ths.</summary>
    private static double[] MeanOff(byte[] pixels, SixelReader[] strips, int x0, int y0, int size)
    {
        var off = new double[3];
        for (var y = y0; y < y0 + size; y++)
        {
            for (var x = x0; x < x0 + size; x++)
            {
                var (red, green, blue) = strips[y / Cell][x, y % Cell]!.Value;
                var at = (y * Width + x) * 4;
                off[0] += red * 2.55 - pixels[at];
                off[1] += green * 2.55 - pixels[at + 1];
                off[2] += blue * 2.55 - pixels[at + 2];
            }
        }

        return Array.ConvertAll(off, sum => sum / (size * size));
    }

    [Theory]
    [InlineData(200, 20, 10, 20)]
    [InlineData(201, 20, 11, 1)]
    [InlineData(199, 20, 10, 19)]
    [InlineData(200, 17, 12, 13)]
    [InlineData(5, 20, 1, 5)]
    [InlineData(3, 1, 3, 1)]
    public void Encode_GivesAnImageForEachRowOfCells_TheLastMaybeLower(int height, int cell, int count, int lastHeight)
    {
        var strips = Encode(Sky(height: height), height: height, cell: cell);
        strips.Length.ShouldBe(count);
        strips.ShouldAllBe(strip => strip.Width == Width);
        strips[..^1].ShouldAllBe(strip => strip.Height == cell);
        strips[^1].Height.ShouldBe(lastHeight);
        strips.ShouldAllBe(strip => strip.Pixels.All(pixel => pixel != null));
    }

    [Fact]
    public void Encode_GivesEachStripColoursOfItsOwn()
    {
        var strips = Encode(Sky());
        strips.ShouldAllBe(strip => strip.Colours <= 255);
        strips.SelectMany(strip => strip.Pixels).Distinct().Count().ShouldBeGreaterThan(2 * 255);
    }

    [Fact]
    public void Encode_KeepsTheColourOfASmallStar()
    {
        // 36 of the 6,400 pixels in its strip, and none of the 255 most frequent colours there is near it.
        var pixels = Sky();
        MeanOff(pixels, Encode(pixels), 100, 82, 6).ShouldAllBe(off => Math.Abs(off) < 10);
    }

    [Fact]
    public void Encode_KeepsTheLocalMean_AcrossTheCutsToo()
    {
        var pixels = Sky();
        var strips = Encode(pixels);
        for (var y = 2; y < 72; y += 5)
        {
            for (var x = 0; x < Width; x += 16) MeanOff(pixels, strips, x, y, 16).ShouldAllBe(off => Math.Abs(off) < 1);
        }
    }

    [Fact]
    public void Encode_SpreadsWhatAPixelIsOff_SoThatSmallSquaresComeOutRight()
    {
        // Colours far apart, in no order: the nearest of 255 is often well off, and only its neighbours can make up for it.
        var random = new Random(2);
        var pixels = new byte[Width * Height * 4];
        for (var i = 0; i < Width * Height; i++) Set(pixels, Width, i % Width, i / Width, (random.Next(256), random.Next(256), random.Next(256)));

        var strips = Encode(pixels);
        var (beside, elsewhere) = (new List<double>(), new List<double>());
        for (var y = 0; y < Height; y += 4)
        {
            for (var x = 0; x < Width; x += 4)
            {
                (y % Cell == 0 ? beside : elsewhere).Add(MeanOff(pixels, strips, x, y, 4).Average(Math.Abs));
            }
        }

        // 1.44 and 1.26 as it is; 2.40 with no spread, 1.84 and 1.71 without the share of the next pixel, 1.65 and 1.63 without the one below.
        elsewhere.Average().ShouldBeLessThan(1.55);
        beside.Average().ShouldBeLessThan(1.55);
    }

    [Fact]
    public void Encode_KeepsFewColoursAsTheyAre_AtTheNearestPercentage()
    {
        // Noise of 255 colours, where any dithering would show as a pixel of another one.
        var colours = Enumerable.Range(0, 255).Select(i => (Red: i, Green: 255 - i, Blue: i * 7 % 256)).ToArray();
        var random = new Random(3);
        var pixels = new byte[64 * 40 * 4];
        for (var i = 0; i < 64 * 40; i++) Set(pixels, 64, i % 64, i / 64, colours[random.Next(colours.Length)]);

        var strips = Encode(pixels, 64, 40);
        for (var i = 0; i < 64 * 40; i++)
        {
            var (red, green, blue) = strips[i / 64 / Cell][i % 64, i / 64 % Cell]!.Value;
            (red, green, blue).ShouldBe((Percent(pixels[i * 4]), Percent(pixels[i * 4 + 1]), Percent(pixels[i * 4 + 2])));
        }

        static int Percent(byte value) => (int)Math.Round(value * 100 / 255.0);
    }

    [Fact]
    public void Encode_PaintsNothingWhereThePictureIsTransparent()
    {
        var pixels = Sky();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                // A hole across two strips, and one strip with nothing at all.
                if (x is >= 40 and < 80 && y is >= 30 and < 50 || y is >= 120 and < 140) Set(pixels, Width, x, y, (255, 0, 255), alpha: 0);
            }
        }

        var strips = Encode(pixels);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                (strips[y / Cell][x, y % Cell] is null).ShouldBe(pixels[(y * Width + x) * 4 + 3] == 0, $"at {x},{y}");
            }
        }

        strips[6].Colours.ShouldBe(0);
    }

    [Fact]
    public void Map_DependsOnTheStripAlone_NotOnWhatTheTablesHeldBefore()
    {
        // One worker for all, as on one core. SixelStrips gives nearly every strip of a small picture a worker of its own.
        using var used = new SixelQuantizer();
        foreach (var (width, seed) in new[] { (320, 1), (500, 2), (320, 1), (40, 3), (500, 2), (900, 4), (320, 1) })
        {
            using var fresh = new SixelQuantizer();
            Map(used, width, seed).ShouldBe(Map(fresh, width, seed));
        }

        static string Map(SixelQuantizer quantizer, int width, int seed)
        {
            var (index, palette) = (new byte[width * Cell], new int[SixelQuantizer.MaxColors]);
            var size = quantizer.Map(Sky(width, Cell, seed), width, index, palette);
            return $"{string.Join(' ', palette[..size])} | {Convert.ToHexString(index)}";
        }
    }

    [Fact]
    public void Encode_IgnoresTheColoursOfTransparentPixels()
    {
        var (blank, noisy) = (Sky(), Sky());
        var random = new Random(9);
        for (var i = 0; i < Width * Height; i++)
        {
            if (i % Width < 150) continue;
            Set(blank, Width, i % Width, i / Width, (0, 0, 0), alpha: 0);
            Set(noisy, Width, i % Width, i / Width, (random.Next(256), random.Next(256), random.Next(256)), alpha: 0);
        }

        SixelStrips.Encode(noisy, Width, Height, Cell).ShouldBe(SixelStrips.Encode(blank, Width, Height, Cell));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 900)]
    [InlineData(900, 1)]
    [InlineData(3, 7)]
    public void Encode_OfAThinPicture_PaintsAllOfIt(int width, int height)
        => Encode(Sky(width, height), width, height).ShouldAllBe(strip => strip.Pixels.All(pixel => pixel != null));

    [Fact]
    public void Encode_OfNoPixels_IsEmpty_AndOfTooFewBytesThrows()
    {
        SixelStrips.Encode(default, 0, 20, Cell).ShouldBeEmpty();
        SixelStrips.Encode(default, 20, 0, Cell).ShouldBeEmpty();
        Should.Throw<ArgumentException>(() => SixelStrips.Encode(new byte[399], 10, 10, Cell));
        Should.Throw<ArgumentOutOfRangeException>(() => SixelStrips.Encode(new byte[400], 10, 10, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => SixelStrips.Encode(new byte[400], -10, 10, Cell));
    }

    [Fact]
    public void Nearest_IsTheFirstOfTheNearestColours()
    {
        var random = new Random(11);
        for (var round = 0; round < 2000; round++)
        {
            // Few levels, so that several colours are equally near; what is past the palette is nearer still and must not count.
            var colours = random.Next(1, 256);
            float[] Channel() => [.. Enumerable.Range(0, 256).Select(i => i < colours ? random.Next(6) * 51f : 128f)];
            var (reds, greens, blues) = (Channel(), Channel(), Channel());
            var (red, green, blue) = (random.Next(64) * 4 + 1.5f, random.Next(64) * 4 + 1.5f, random.Next(64) * 4 + 1.5f);
            float Distance(int i) => (reds[i] - red) * (reds[i] - red) + (greens[i] - green) * (greens[i] - green) + (blues[i] - blue) * (blues[i] - blue);
            SixelQuantizer.Nearest(reds, greens, blues, colours, red, green, blue).ShouldBe(Enumerable.Range(0, colours).MinBy(Distance));
        }
    }

    [Fact]
    public void OnPercent_IsTheValueTheEncoderWritesAsThatPercentage()
    {
        for (var percent = 0; percent <= 100; percent++)
        {
            var value = SixelQuantizer.OnPercent(percent * 2.55);
            (value * 100 / 255).ShouldBe(percent);
            SixelQuantizer.Shown(value).ShouldBe(percent * 2.55f, 0.001);
        }
    }
}
