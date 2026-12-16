using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class ImageResamplerTests
{
    private static readonly RGBAColor32 Black = new(0, 0, 0, 255);

    /// <summary>A grey picture, one value a pixel.</summary>
    private static byte[] Grey(params byte[] values) => [.. values.SelectMany(v => new byte[] { v, v, v, 255 })];

    private static byte[] Reds(byte[] pixels) => [.. pixels.Where((_, i) => i % 4 == 0)];

    [Fact]
    public void Below1To1_APixelIsTheMeanOfWhatItCovers()
        => Reds(ImageResampler.Paint(Grey(0, 100, 20, 40, 200, 100, 60, 80), 4, 2, 0, 0, 0.5, 2, 1, Black)).ShouldBe([100, 50]);

    [Fact]
    public void At1To1_ThePartAskedForIsCopied()
        => Reds(ImageResampler.Paint(Grey(1, 2, 3, 4, 5, 6, 7, 8, 9), 3, 3, 1, 1, 1, 2, 2, Black)).ShouldBe([5, 6, 8, 9]);

    [Fact]
    public void Above1To1_APixelIsASquare()
        => Reds(ImageResampler.Paint(Grey(10, 20), 2, 1, 0, 0, 2, 4, 2, Black)).ShouldBe([10, 10, 20, 20, 10, 10, 20, 20]);

    [Fact]
    public void NoSourcePixelIsSkipped()
    {
        // One bright pixel in 1000 shrunk to 7: its light is in exactly one of them, wherever it is.
        for (var at = 0; at < 1000; at += 37)
        {
            var values = new byte[1000];
            values[at] = 255;
            Reds(ImageResampler.Paint(Grey(values), 1000, 1, 0, 0, 0.007, 7, 1, Black)).Count(v => v > 0).ShouldBe(1, $"pixel {at}");
        }
    }

    [Fact]
    public void Transparency_ShowsTheBackdrop_AndAClearPixelsColourDoesNotLeak()
    {
        byte[] source = [255, 0, 0, 255, 0, 255, 0, 0];   // opaque red beside a clear green
        var pixel = ImageResampler.Paint(source, 2, 1, 0, 0, 0.5, 1, 1, new RGBAColor32(0, 0, 100, 255));
        pixel.ShouldBe(new byte[] { 128, 0, 50, 255 });
    }
}
