using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// A Fill leaf in a <see cref="ScrollableList{TItem}"/> row is painted by the row through
/// <see cref="IRowLayout.PaintFill"/> (Console.Lib #129), clipped to the row's content so it never reaches the
/// scrollbar column. Everything runs in memory against a <see cref="CellBuffer"/>.
/// </summary>
public sealed class ScrollableListRowFillTests
{
    private static readonly VtStyle FillStyle = new(SgrColor.BrightGreen, SgrColor.Blue);
    private static readonly VtStyle TrackStyle = new(SgrColor.Blue, SgrColor.Blue);
    private static readonly VtStyle MarkerStyle = new(SgrColor.BrightWhite, SgrColor.Blue);
    private static readonly VtStyle ScrollBar = new(SgrColor.Red, SgrColor.Black);
    private static readonly VtStyle Thumb = new(SgrColor.Yellow, SgrColor.Black);

    private sealed class MeterRow(int index, int fillWidth = 0) : IRowLayout
    {
        public int Calls;

        public Layout.Node BuildRow(in RowContext context)
        {
            var fill = Layout.Builder.Fill(1f, 1f, key: "meter").HStar();
            fill = fillWidth > 0 ? fill.WFixed(fillWidth) : fill.WStar();
            return Layout.Builder.HStack(
                Layout.Builder.Text($"r{index:00}", 1f).WFixed(4),
                fill,
                Layout.Builder.Text(" 55%", 1f).WFixed(4)).RowH(1).WStar();
        }

        public void PaintFill(ITerminalViewport viewport, Layout.Content.Fill fill, Rect<int> rect, in RowContext context)
        {
            Calls++;
            CellMeter.Paint(viewport, rect, 0.55, marker: null, FillStyle, TrackStyle, MarkerStyle);
        }
    }

    private sealed class GaugeRow : IRowLayout
    {
        public Layout.Node BuildRow(in RowContext context) => Layout.Builder.HStack(
            Layout.Builder.Text("[", 1f).WFixed(1),
            Layout.Builder.Fill(1f, 1f, key: "gauge").WStar().HStar(),
            Layout.Builder.Text("]", 1f).WFixed(1)).RowH(1).WStar();

        public void PaintFill(ITerminalViewport viewport, Layout.Content.Fill fill, Rect<int> rect, in RowContext context)
            => CellGauge.Paint(viewport, rect, 0.5, new VtStyle(SgrColor.White, SgrColor.Black),
                new VtStyle(SgrColor.BrightWhite, SgrColor.Black), new VtStyle(SgrColor.BrightGreen, SgrColor.Black));
    }

    private sealed class PlainRow(int index) : IRowLayout
    {
        public int Calls;

        public Layout.Node BuildRow(in RowContext context)
            => Layout.Builder.HStack(Layout.Builder.Text($"plain {index}", 1f).WStar()).RowH(1).WStar();

        public void PaintFill(ITerminalViewport viewport, Layout.Content.Fill fill, Rect<int> rect, in RowContext context) => Calls++;
    }

    private static (CellBuffer Buffer, ScrollableList<T> List) Paint<T>(IReadOnlyList<T> items, int width, int height,
        ColorMode mode = ColorMode.Sgr16, Action<ScrollableList<T>>? before = null) where T : IRowLayout
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, height);
        var list = new ScrollableList<T>(new CellBufferViewport(buffer, width, height, mode))
            .ScrollBarStyle(ScrollBar).ThumbStyle(Thumb);
        list.Items(items);
        before?.Invoke(list);
        list.Render();
        return (buffer, list);
    }

    private static string Screen(CellBuffer b)
        => string.Join("\n", Enumerable.Range(0, b.Height).Select(y => RowText(b, y)));

    private static string RowText(CellBuffer b, int y)
        => string.Concat(Enumerable.Range(0, b.Width).Select(x => b.BackAt(x, y).Glyph));

    private static Rect<int> FillRect<T>(ScrollableList<T> list, int row, string key) where T : IRowLayout
    {
        foreach (var a in list.ArrangedRows)
        {
            if (a.Bounds.Y == row && a.Node is Layout.Node.Leaf { Content: Layout.Content.Fill f } && f.Key == key)
            {
                return a.Bounds;
            }
        }

        throw new InvalidOperationException($"no Fill '{key}' on row {row}");
    }

    private static bool IsMeterGlyph(char c) => c == '█' || (c >= '▉' && c <= '▏');

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void MeterGlyphsFillTheRectAndTheTextLeavesStayPut(int width)
    {
        var (b, list) = Paint(new[] { new MeterRow(1), new MeterRow(2) }, width, 3);
        var r = FillRect(list, 0, "meter");
        var screen = Screen(b);

        var glyphs = Enumerable.Range(r.X, r.Width).Select(x => b.BackAt(x, 0).Glyph).ToArray();
        glyphs.ShouldContain('█', screen);
        glyphs.Any(c => c >= '▉' && c <= '▏').ShouldBeTrue(screen);
        RowText(b, 0)[..3].ShouldBe("r01", screen);
        RowText(b, 0)[(width - 4)..].ShouldBe(" 55%", screen);
        r.X.ShouldBe(4, screen);
        (r.X + r.Width).ShouldBe(width - 4, screen);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void GaugePaintsNeedleCentreAndTrackBetweenItsBrackets(int width)
    {
        var (b, _) = Paint(new[] { new GaugeRow() }, width, 2);
        var screen = Screen(b);
        var row = RowText(b, 0);

        row[0].ShouldBe('[', screen);
        row[width - 1].ShouldBe(']', screen);
        var inner = row[1..^1];
        inner.ShouldContain('█', customMessage: screen);
        inner.ShouldContain('┼', customMessage: screen);
        inner.ShouldContain('─', customMessage: screen);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void ScrollbarColumnHoldsOnlyTheBarEvenForAnOverflowingFill(int width)
    {
        var items = Enumerable.Range(0, 12).Select(i => new MeterRow(i, i % 2 == 0 ? width * 2 : 0)).ToList();
        var (b, _) = Paint(items, width, 5);
        var screen = Screen(b);

        for (var y = 0; y < 5; y++)
        {
            var cell = b.BackAt(width - 1, y);
            (cell.Glyph == '│' || cell.Glyph == '█').ShouldBeTrue(screen);
            cell.Style.ShouldBe(cell.Glyph == '█' ? Thumb : ScrollBar, screen);
        }
    }

    [Fact]
    public void ARowScrolledOutOfViewIsNeverCalled()
    {
        var items = Enumerable.Range(0, 10).Select(i => new MeterRow(i)).ToList();
        var (b, _) = Paint(items, 24, 4, before: l => l.ScrollTo(5));
        var screen = Screen(b);

        items[0].Calls.ShouldBe(0, screen);
        items[4].Calls.ShouldBe(0, screen);
        items[5].Calls.ShouldBe(1, screen);
        screen.ShouldNotContain("r00");
        screen.ShouldNotContain("r04");
    }

    [Fact]
    public void ScrolledPastTheOnlyMeterRowNoMeterGlyphIsPainted()
    {
        var items = new List<IRowLayout> { new MeterRow(0) };
        items.AddRange(Enumerable.Range(0, 8).Select(i => new PlainRow(i)));
        var (b, _) = Paint(items, 24, 4, before: l => l.ScrollTo(1));
        var screen = Screen(b);

        ((MeterRow)items[0]).Calls.ShouldBe(0);
        // the scrollbar thumb is itself a full block, so look at the content columns only
        var content = string.Join("\n", Enumerable.Range(0, 4).Select(y => RowText(b, y)[..23]));
        content.Any(IsMeterGlyph).ShouldBeFalse(screen);
    }

    [Fact]
    public void RowsWithoutAFillPaintAsBeforeAndAreNeverCalled()
    {
        var items = Enumerable.Range(0, 3).Select(i => new PlainRow(i)).ToList();
        var (b, _) = Paint(items, 24, 4);

        items.All(i => i.Calls == 0).ShouldBeTrue();

        var expected = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        expected.Resize(24, 4);
        var vp = new CellBufferViewport(expected, 24, 4);
        for (var y = 0; y < 3; y++)
        {
            var arranged = Layout.Engine.Arrange(items[y].BuildRow(RowContext.Single(y == 0)),
                new Rect<int>(0, y, 24, 1), new CellMeasureContext());
            CellLayout.Paint(vp, arranged, drawFill: null);
        }

        for (var y = 0; y < 3; y++)
        {
            for (var x = 0; x < 24; x++)
            {
                b.BackAt(x, y).ShouldBe(expected.BackAt(x, y), $"({x},{y})\n{Screen(b)}");
            }
        }
    }

    [Fact]
    public void WithoutColourTheCursorRowsLabelIsReverseAndItsMeterGlyphsStillPaint()
    {
        var (b, list) = Paint(new[] { new MeterRow(0), new MeterRow(1) }, 24, 3, ColorMode.None);
        var screen = Screen(b);
        var r = FillRect(list, 0, "meter");

        Enumerable.Range(0, 3).All(x => b.BackAt(x, 0).Reverse).ShouldBeTrue(screen);
        Enumerable.Range(0, 3).Any(x => b.BackAt(x, 1).Reverse).ShouldBeFalse(screen);
        Enumerable.Range(r.X, r.Width).Any(x => IsMeterGlyph(b.BackAt(x, 0).Glyph)).ShouldBeTrue(screen);
        Enumerable.Range(r.X, r.Width).Any(x => b.BackAt(x, 0).Reverse).ShouldBeFalse(screen);
    }
}
