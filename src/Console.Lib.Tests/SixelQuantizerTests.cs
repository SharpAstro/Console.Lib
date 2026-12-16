using System.Runtime.InteropServices;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class SixelQuantizerTests
{
    /// <summary>A dark sky with a gradient and a grain, and one small star of a colour nothing else has.</summary>
    private static byte[] Sky(int width, int height, (int X, int Y, int Size) star, RGBAColor32 colour)
    {
        var random = new Random(7);
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var at = (y * width + x) * 4;
                var inStar = x >= star.X && x < star.X + star.Size && y >= star.Y && y < star.Y + star.Size;
                pixels[at] = inStar ? colour.Red : (byte)(30 + x * 60 / width + random.Next(12));
                pixels[at + 1] = inStar ? colour.Green : (byte)(30 + y * 60 / height + random.Next(12));
                pixels[at + 2] = inStar ? colour.Blue : (byte)(45 + random.Next(12));
                pixels[at + 3] = 255;
            }
        }

        return pixels;
    }

    private static int Colours(byte[] pixels) => MemoryMarshal.Cast<byte, int>(pixels).ToArray().Distinct().Count();

    private static (double Red, double Green, double Blue) Mean(byte[] pixels, int width, int x0, int y0, int size, Func<byte, double> value)
    {
        double red = 0, green = 0, blue = 0;
        for (var y = y0; y < y0 + size; y++)
        {
            for (var x = x0; x < x0 + size; x++)
            {
                var at = (y * width + x) * 4;
                red += value(pixels[at]);
                green += value(pixels[at + 1]);
                blue += value(pixels[at + 2]);
            }
        }

        return (red / (size * size), green / (size * size), blue / (size * size));
    }

    [Fact]
    public void Reduce_LeavesNoMoreColoursThanTheEncoderKeeps()
    {
        var pixels = Sky(320, 200, (100, 80, 6), new RGBAColor32(255, 255, 120, 255));
        Colours(pixels).ShouldBeGreaterThan(5000);
        SixelQuantizer.Reduce(pixels, 320, 200, 200);
        Colours(pixels).ShouldBeInRange(100, SixelQuantizer.MaxColors);
    }

    [Fact]
    public void Reduce_KeepsTheColourOfASmallStar()
    {
        // 36 of 64,000 pixels: the most frequent 255 colours have none of it.
        var pixels = Sky(320, 200, (100, 80, 6), new RGBAColor32(255, 255, 120, 255));
        SixelQuantizer.Reduce(pixels, 320, 200, 200);
        var (red, green, blue) = Mean(pixels, 320, 100, 80, 6, v => SixelQuantizer.Shown(v));
        red.ShouldBe(255, 8);
        green.ShouldBe(255, 8);
        blue.ShouldBe(120, 12);
    }

    [Fact]
    public void Reduce_KeepsAGradientsLocalMean()
    {
        var before = Sky(320, 200, (100, 80, 6), new RGBAColor32(255, 255, 120, 255));
        var after = (byte[])before.Clone();
        SixelQuantizer.Reduce(after, 320, 200, 200);
        for (var x = 0; x < 96; x += 16)
        {
            var was = Mean(before, 320, x, 16, 16, v => v);
            var now = Mean(after, 320, x, 16, 16, v => SixelQuantizer.Shown(v));
            now.Red.ShouldBe(was.Red, 1);
            now.Green.ShouldBe(was.Green, 1);
            now.Blue.ShouldBe(was.Blue, 1);
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(19)]
    public void Reduce_InStrips_GivesEachItsOwnColours_AndIsCloserToThePicture(int stripHeight)
    {
        var before = Sky(320, 200, (100, 80, 6), new RGBAColor32(255, 255, 120, 255));
        var (whole, strips) = ((byte[])before.Clone(), (byte[])before.Clone());
        SixelQuantizer.Reduce(whole, 320, 200, 200);
        SixelQuantizer.Reduce(strips, 320, 200, stripHeight);

        for (var top = 0; top < 200; top += stripHeight)
        {
            Colours(strips[(top * 320 * 4)..(Math.Min(200, top + stripHeight) * 320 * 4)]).ShouldBeLessThanOrEqualTo(SixelQuantizer.MaxColors);
        }

        Colours(strips).ShouldBeGreaterThan(2 * SixelQuantizer.MaxColors);
        Error(before, strips).ShouldBeLessThan(0.8 * Error(before, whole));

        static double Error(byte[] one, byte[] other) => one.Zip(other, (a, b) => Math.Abs(a - SixelQuantizer.Shown(b))).Average();
    }

    [Fact]
    public void Reduce_OfAStripOfFewColours_KeepsItAsItIs_BetweenOthers()
    {
        var pixels = Sky(320, 60, (0, 0, 0), default);
        for (var i = 20 * 320 * 4; i < 40 * 320 * 4; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2]) = (200, 33, 7);
        var flat = pixels[(20 * 320 * 4)..(40 * 320 * 4)];
        SixelQuantizer.Reduce(pixels, 320, 60, 20);
        pixels[(20 * 320 * 4)..(40 * 320 * 4)].ShouldBe(flat);
    }

    [Fact]
    public void Reduce_LeavesAPictureOfFewColoursAlone()
    {
        var pixels = new byte[64 * 64 * 4];
        for (var i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)(i / 4 % 200), 7, 9, 255);
        var before = (byte[])pixels.Clone();
        SixelQuantizer.Reduce(pixels, 64, 64, 64);
        pixels.ShouldBe(before);
    }

    [Fact]
    public void Reduce_OfOneColourAndOfOnePixel_DoesNotThrow()
    {
        SixelQuantizer.Reduce([1, 2, 3, 255], 1, 1, 1);
        var flat = new byte[300 * 4];
        Array.Fill(flat, (byte)77);
        SixelQuantizer.Reduce(flat, 300, 1, 1);
        SixelQuantizer.Reduce(Sky(1, 900, (0, 0, 0), default), 1, 900, 900);
        SixelQuantizer.Reduce(Sky(900, 1, (0, 0, 0), default), 900, 1, 1);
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
