using System;
using System.Collections.Generic;
using System.Linq;
using Console.Lib;
using SharpAstro.Png;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public sealed class MarkdownImageTests
{
    // ── Alt-text fallbacks (no raster) ────────────────────────────────

    [Fact]
    public void Image_NoOptions_RendersAltText()
    {
        // Without MarkdownImageOptions, every image is alt text only.
        var lines = MarkdownRenderer.RenderLines("![a cat](cat.png)", width: 40, ColorMode.None);
        string.Join("\n", lines).ShouldContain("a cat");
    }

    [Fact]
    public void Image_ResolverReturnsNull_FallsBackToAlt()
    {
        var opts = new MarkdownImageOptions(_ => null, BoxRenderMode.HalfBlock);
        var lines = MarkdownRenderer.RenderLines("![a cat](cat.png)", 40, ColorMode.None, images: opts);
        string.Join("\n", lines).ShouldContain("a cat");
    }

    [Fact]
    public void Image_UndecodableBytes_FallsBackToAlt()
    {
        var opts = new MarkdownImageOptions(_ => new byte[] { 1, 2, 3, 4, 5 }, BoxRenderMode.HalfBlock);
        var lines = MarkdownRenderer.RenderLines("![a cat](cat.png)", 40, ColorMode.None, images: opts);
        string.Join("\n", lines).ShouldContain("a cat");
    }

    [Fact]
    public void Image_EmptyAlt_ShowsFilename()
    {
        var lines = MarkdownRenderer.RenderLines("![](pics/logo.png)", 40, ColorMode.None);
        string.Join("\n", lines).ShouldContain("logo.png");
    }

    [Fact]
    public void Image_MidText_RendersAltInline_NotRastered()
    {
        // An image inside a line of text is never promoted to a raster block;
        // it renders its alt text inline even when raster options are present.
        var bmp = MakeSolidPng(4, 4, 10, 20, 30);
        var opts = new MarkdownImageOptions(_ => bmp, BoxRenderMode.HalfBlock);
        var lines = MarkdownRenderer.RenderLines("see ![x](a.bmp) now", 40, ColorMode.None, images: opts);
        var text = string.Join("\n", lines);
        text.ShouldContain("see x now");
        text.ShouldNotContain("▀");
    }

    // ── Raster rendering ──────────────────────────────────────────────

    [Fact]
    public void Image_StandaloneLine_RastersWhenResolved()
    {
        var bmp = MakeSolidPng(4, 4, 0x80, 0x40, 0x20);
        var opts = new MarkdownImageOptions(_ => bmp, BoxRenderMode.HalfBlock, CellPixelWidth: 10, CellPixelHeight: 20);
        var lines = MarkdownRenderer.RenderLines("![cat](cat.bmp)", width: 40, ColorMode.TrueColor, images: opts);

        // 4px tall in half-block (2 px/row) → 2 rows; solid opaque → ▀ cells.
        lines.Count.ShouldBe(2);
        lines.ShouldAllBe(l => l.Contains('▀') || l.Contains('▄') || l.Contains('█'));
        // The alt text must not leak into a successful raster.
        string.Join("\n", lines).ShouldNotContain("cat");
    }

    [Fact]
    public void Image_UnderColorModeNone_RendersAltText()
    {
        // ColorMode.None promises no escape sequences; a raster is nothing but them.
        var bmp = MakeSolidPng(4, 4, 0x80, 0x40, 0x20);
        var opts = new MarkdownImageOptions(_ => bmp, BoxRenderMode.HalfBlock, CellPixelWidth: 10, CellPixelHeight: 20);

        var lines = MarkdownRenderer.RenderLines("![cat](cat.bmp)", width: 40, ColorMode.None, images: opts);

        lines.ShouldBe(["cat"]);
    }

    [Fact]
    public void Image_WiderThanWidth_ScalesDownToFit()
    {
        var bmp = MakeSolidPng(100, 4, 200, 100, 50);
        var opts = new MarkdownImageOptions(_ => bmp, BoxRenderMode.HalfBlock, CellPixelWidth: 10, CellPixelHeight: 20);
        var lines = MarkdownRenderer.RenderLines("![big](big.bmp)", width: 10, ColorMode.TrueColor, images: opts);

        lines.Count.ShouldBeGreaterThan(0);
        // Half-block uses 1 px per column, so the rendered width must fit in 10 cells.
        lines.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) <= 10);
    }

    // ── Sixel: a line for each row of cells ───────────────────────────

    [Fact]
    public void Image_AsSixel_IsOneLineForEachRowOfCells()
    {
        // 300 x 90 at 10 x 20 a cell: fits 40 columns, and takes four rows and a half.
        var png = MakeNoisePng(300, 90);
        var opts = new MarkdownImageOptions(_ => png, BoxRenderMode.Sixel, CellPixelWidth: 10, CellPixelHeight: 20);
        var lines = MarkdownRenderer.RenderLines("before\n\n![sky](sky.png)\n\nafter", width: 40, ColorMode.TrueColor, images: opts);

        var strips = lines.Where(l => l.Contains("\eP")).Select(SixelReader.Read).ToArray();
        strips.Select(s => (s.Width, s.Height)).ShouldBe([(300, 20), (300, 20), (300, 20), (300, 20), (300, 10)]);
        strips.SelectMany(s => s.Pixels).Distinct().Count().ShouldBeGreaterThan(255);
        string.Join("\n", lines).ShouldNotContain("sky");
    }

    [Fact]
    public void Image_AsSixel_ScalesDownToTheWidthAndTheRows()
    {
        var png = MakeNoisePng(900, 900);
        var opts = new MarkdownImageOptions(_ => png, BoxRenderMode.Sixel, CellPixelWidth: 10, CellPixelHeight: 20, MaxRows: 6);
        var strips = MarkdownRenderer.RenderLines("![sky](sky.png)", width: 40, ColorMode.TrueColor, images: opts).Select(SixelReader.Read).ToArray();

        strips.Length.ShouldBe(6);
        strips.ShouldAllBe(s => s.Width == 120 && s.Height == 20);
    }

    [Fact]
    public void Widget_DrawsASixelImage_WithNoTextOverIt()
    {
        var png = MakeNoisePng(300, 60);
        var screen = new ScreenRows(40, 8);
        var widget = new MarkdownWidget(screen)
        {
            Images = new MarkdownImageOptions(_ => png, BoxRenderMode.Sixel, CellPixelWidth: 10, CellPixelHeight: 20),
        };
        widget.Markdown("before\n\n![sky](sky.png)\n\nafter").Render();

        var first = Array.IndexOf(screen.Rows, "image");
        first.ShouldBeGreaterThan(0);
        screen.Rows[first..(first + 3)].ShouldBe(["image", "image", "image"]);
        screen.Rows[..first].ShouldContain("before");
        screen.Rows[(first + 3)..].ShouldContain("after");

        // Scrolled by one, the picture moves up with the text: no text is left beside it, and where it was is text again.
        widget.ScrollTo(first + 1).Render();
        screen.Rows[..2].ShouldBe(["image", "image"]);
        screen.Rows[2..].ShouldNotContain("image");
    }

    /// <summary>What each row shows: the text last written there, or "image" while nothing is beside one or was written over it.</summary>
    private sealed class ScreenRows(int width, int height) : ITerminalViewport
    {
        private int _row;
        public string[] Rows { get; } = new string[height];
        public (int Column, int Row) Offset => (0, 0);
        public (int Width, int Height) Size => (width, height);
        public TermCell CellSize => new(10, 20);
        public ColorMode ColorMode => ColorMode.TrueColor;
        public System.IO.Stream OutputStream => System.IO.Stream.Null;
        public void SetCursorPosition(int left, int top) => _row = top;
        public void WriteLine(string? text = null) { }
        public void Flush() { }

        public void Write(string text)
        {
            var image = text.IndexOf("\eP", StringComparison.Ordinal);
            var end = text.LastIndexOf("\e\\", StringComparison.Ordinal);
            // A terminal leaves the cursor at the image's left edge, so text after it in the same write covers it.
            if (image >= 0 && end + 2 != text.Length) Rows[_row] = "text over an image";
            else if (image >= 0) Rows[_row] = string.IsNullOrEmpty(Rows[_row]) ? "image" : $"image beside {Rows[_row]}";
            else Rows[_row] = System.Text.RegularExpressions.Regex.Replace(text, @"\e\[[0-9;]*m", "").TrimEnd();
        }
    }

    private static byte[] MakeNoisePng(int w, int h)
    {
        var random = new Random(5);
        var rgba = new byte[w * h * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(i * 200L / rgba.Length + random.Next(40)), (byte)random.Next(90), (byte)random.Next(200), 255);
        }

        return PngWriter.Encode(rgba, w, h);
    }

    // ── Fixture: a solid-colour RGBA PNG (decoded via the SharpAstro.Codecs facade) ──

    private static byte[] MakeSolidPng(int w, int h, byte r, byte g, byte b)
    {
        var rgba = new byte[w * h * 4];
        for (var i = 0; i < w * h; i++)
        {
            rgba[i * 4] = r;
            rgba[i * 4 + 1] = g;
            rgba[i * 4 + 2] = b;
            rgba[i * 4 + 3] = 255;
        }
        return PngWriter.Encode(rgba, w, h);
    }
}
