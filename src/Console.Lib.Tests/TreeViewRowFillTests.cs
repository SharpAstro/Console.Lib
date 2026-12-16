using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// A Fill leaf in a <see cref="TreeView{TItem}"/> row is painted by the node through
/// <see cref="ITreeNode{TSelf}.PaintFill"/> (Console.Lib #129), clipped to the content slice after indent and
/// twirl so it never reaches the scrollbar column. Everything runs in memory against a <see cref="CellBuffer"/>.
/// </summary>
public sealed class TreeViewRowFillTests
{
    private static readonly VtStyle FillStyle = new(SgrColor.BrightGreen, SgrColor.Blue);
    private static readonly VtStyle TrackStyle = new(SgrColor.Blue, SgrColor.Blue);
    private static readonly VtStyle MarkerStyle = new(SgrColor.BrightWhite, SgrColor.Blue);
    private static readonly VtStyle ScrollBar = new(SgrColor.Red, SgrColor.Black);
    private static readonly VtStyle Thumb = new(SgrColor.Yellow, SgrColor.Black);

    private enum Kind { Plain, Meter, Gauge }

    private sealed class Node(string label, Kind kind = Kind.Plain, int fillWidth = 0) : ITreeNode<Node>
    {
        public int Calls;
        public List<Node> Kids { get; } = [];
        public IReadOnlyList<Node> Children => Kids;

        public Layout.Node BuildNodeContent(in RowContext context) => kind switch
        {
            Kind.Meter => Layout.Builder.HStack(
                Layout.Builder.Text(label, 1f).WFixed(4),
                fillWidth > 0
                    ? Layout.Builder.Fill(1f, 1f, key: "meter").HStar().WFixed(fillWidth)
                    : Layout.Builder.Fill(1f, 1f, key: "meter").HStar().WStar(),
                Layout.Builder.Text(" 55%", 1f).WFixed(4)).RowH(1).WStar(),
            Kind.Gauge => Layout.Builder.HStack(
                Layout.Builder.Text("[", 1f).WFixed(1),
                Layout.Builder.Fill(1f, 1f, key: "gauge").WStar().HStar(),
                Layout.Builder.Text("]", 1f).WFixed(1)).RowH(1).WStar(),
            _ => Layout.Builder.Text(label, 1f).WStar().HStar(),
        };

        public void PaintFill(ITerminalViewport viewport, Layout.Content.Fill fill, Rect<int> rect, in RowContext context)
        {
            Calls++;
            if (kind == Kind.Meter)
            {
                CellMeter.Paint(viewport, rect, 0.55, marker: null, FillStyle, TrackStyle, MarkerStyle);
            }
            else if (kind == Kind.Gauge)
            {
                CellGauge.Paint(viewport, rect, 0.5, new VtStyle(SgrColor.White, SgrColor.Black),
                    new VtStyle(SgrColor.BrightWhite, SgrColor.Black), new VtStyle(SgrColor.BrightGreen, SgrColor.Black));
            }
        }
    }

    private static (CellBuffer Buffer, TreeView<Node> Tree) Paint(Node root, int width, int height,
        ColorMode mode = ColorMode.Sgr16, Action<TreeView<Node>>? before = null)
    {
        var buffer = new CellBuffer { ColorMode = mode };
        buffer.Resize(width, height);
        var tree = new TreeView<Node>(new CellBufferViewport(buffer, width, height, mode))
            .ScrollBarStyle(ScrollBar).ThumbStyle(Thumb);
        tree.Root(root, expandRoot: true);
        before?.Invoke(tree);
        tree.Render();
        return (buffer, tree);
    }

    private static string Screen(CellBuffer b)
        => string.Join("\n", Enumerable.Range(0, b.Height).Select(y => RowText(b, y)));

    private static string RowText(CellBuffer b, int y)
        => string.Concat(Enumerable.Range(0, b.Width).Select(x => b.BackAt(x, y).Glyph));

    private static Rect<int> FillRect(TreeView<Node> tree, int row, string key)
    {
        foreach (var a in tree.ArrangedRows)
        {
            if (a.Bounds.Y == row && a.Node is Layout.Node.Leaf { Content: Layout.Content.Fill f } && f.Key == key)
            {
                return a.Bounds;
            }
        }

        throw new InvalidOperationException($"no Fill '{key}' on row {row}");
    }

    private static bool IsMeterGlyph(char c) => c == '█' || (c >= '▉' && c <= '▏');

    private static Node Parent(params Node[] kids)
    {
        var root = new Node("root");
        root.Kids.AddRange(kids);
        return root;
    }

    /// <summary>The fold marks are characters every terminal font has: U+25BA folded, U+25BC open (#103).</summary>
    [Fact]
    public void AFoldedAndAnOpenNodeDrawTheMarksEveryTerminalFontHas()
    {
        var folded = new Node("folded");
        folded.Kids.Add(new Node("inside"));
        var (b, _) = Paint(Parent(folded), 24, 4);
        var screen = Screen(b);

        RowText(b, 0)[0].ShouldBe('\u25BC', screen);
        RowText(b, 1)[2].ShouldBe('\u25BA', screen);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void MeterGlyphsFillTheRectAndTheIndentTwirlAndTextLeavesStayPut(int width)
    {
        var (b, tree) = Paint(Parent(new Node("r01", Kind.Meter), new Node("r02", Kind.Meter)), width, 4);
        var r = FillRect(tree, 1, "meter");
        var screen = Screen(b);

        var glyphs = Enumerable.Range(r.X, r.Width).Select(x => b.BackAt(x, 1).Glyph).ToArray();
        glyphs.ShouldContain('█', screen);
        glyphs.Any(c => c >= '▉' && c <= '▏').ShouldBeTrue(screen);
        var row = RowText(b, 1);
        row[..2].ShouldBe("  ", screen);
        row[2].ShouldBe('·', screen);
        row[3].ShouldBe(' ', screen);
        row[4..7].ShouldBe("r01", screen);
        row[(width - 4)..].ShouldBe(" 55%", screen);
        r.X.ShouldBe(8, screen);
        (r.X + r.Width).ShouldBe(width - 4, screen);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void GaugePaintsNeedleCentreAndTrackBetweenItsBrackets(int width)
    {
        var (b, _) = Paint(Parent(new Node("g", Kind.Gauge)), width, 3);
        var screen = Screen(b);
        var row = RowText(b, 1);

        row[..4].ShouldBe("  · ", screen);
        row[4].ShouldBe('[', screen);
        row[width - 1].ShouldBe(']', screen);
        var inner = row[5..^1];
        inner.ShouldContain('█', customMessage: screen);
        inner.ShouldContain('┼', customMessage: screen);
        inner.ShouldContain('─', customMessage: screen);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void ScrollbarColumnHoldsOnlyTheBarEvenForAnOverflowingFill(int width)
    {
        var kids = Enumerable.Range(0, 12).Select(i => new Node($"r{i:00}", Kind.Meter, i % 2 == 0 ? width * 2 : 0)).ToArray();
        var (b, _) = Paint(Parent(kids), width, 5);
        var screen = Screen(b);

        for (var y = 0; y < 5; y++)
        {
            var cell = b.BackAt(width - 1, y);
            (cell.Glyph == '│' || cell.Glyph == '█').ShouldBeTrue(screen);
            cell.Style.ShouldBe(cell.Glyph == '█' ? Thumb : ScrollBar, screen);
        }
    }

    [Fact]
    public void ANodeUnderACollapsedParentIsNeverCalledWhileItsParentOnScreenIs()
    {
        var hidden = new Node("hid", Kind.Meter);
        var collapsed = new Node("col", Kind.Meter);
        collapsed.Kids.Add(hidden);
        var sibling = new Node("sib", Kind.Meter);

        // nothing scrolled: the collapsed parent is on screen, so only its collapsed child can be the reason
        var (b, _) = Paint(Parent(collapsed, sibling), 24, 6);
        var screen = Screen(b);

        collapsed.Calls.ShouldBeGreaterThan(0, screen);
        sibling.Calls.ShouldBeGreaterThan(0, screen);
        hidden.Calls.ShouldBe(0, screen);
        screen.ShouldNotContain("hid");
    }

    [Fact]
    public void ANodeScrolledOutOfViewIsNeverCalled()
    {
        var kids = Enumerable.Range(0, 10).Select(i => new Node($"r{i:00}", Kind.Meter)).ToList();
        var top = new Node("top");
        top.Kids.AddRange(kids);

        var (b, _) = Paint(top, 24, 4, before: t => t.HandleWheel(-3));
        var screen = Screen(b);

        kids[0].Calls.ShouldBe(0, screen);
        kids.Count(k => k.Calls > 0).ShouldBeGreaterThan(0, screen);
        kids[9].Calls.ShouldBe(0, screen);
    }

    /// <summary>The same node as <see cref="Node"/>, plain kind, with no PaintFill of its own (the interface default).</summary>
    private sealed class HooklessNode(string label) : ITreeNode<HooklessNode>
    {
        public List<HooklessNode> Kids { get; } = [];
        public IReadOnlyList<HooklessNode> Children => Kids;

        public Layout.Node BuildNodeContent(in RowContext context) => Layout.Builder.Text(label, 1f).WStar().HStar();
    }

    [Fact]
    public void ANodeWithoutAFillPaintsAsBeforeAndIsNeverCalled()
    {
        var kids = Enumerable.Range(0, 2).Select(i => new Node($"plain {i}")).ToArray();
        var root = Parent(kids);
        var (b, _) = Paint(root, 24, 4);

        kids.All(k => k.Calls == 0).ShouldBeTrue();
        Screen(b).ShouldContain("plain 0");
        Screen(b).ShouldContain("plain 1");
        Enumerable.Range(0, 4).SelectMany(y => RowText(b, y)).Any(IsMeterGlyph).ShouldBeFalse(Screen(b));

        // cell for cell the same as a tree whose nodes have no PaintFill at all
        var expected = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        expected.Resize(24, 4);
        var plainRoot = new HooklessNode("root");
        plainRoot.Kids.AddRange(Enumerable.Range(0, 2).Select(i => new HooklessNode($"plain {i}")));
        var tree = new TreeView<HooklessNode>(new CellBufferViewport(expected, 24, 4, ColorMode.Sgr16))
            .ScrollBarStyle(ScrollBar).ThumbStyle(Thumb);
        tree.Root(plainRoot, expandRoot: true);
        tree.Render();

        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 24; x++)
            {
                b.BackAt(x, y).ShouldBe(expected.BackAt(x, y), $"({x},{y})\n{Screen(b)}");
            }
        }
    }

    [Fact]
    public void WithoutColourTheSelectedRowIsReverseFromTheTwirlAndItsMeterGlyphsStillPaint()
    {
        var kid = new Node("r01", Kind.Meter);
        var root = new Node("root", Kind.Meter);
        root.Kids.Add(kid);
        var (b, tree) = Paint(root, 24, 3, ColorMode.None);
        var screen = Screen(b);
        var r = FillRect(tree, 0, "meter");

        b.BackAt(0, 0).Reverse.ShouldBeTrue(screen); // twirl
        b.BackAt(2, 0).Reverse.ShouldBeTrue(screen); // label
        Enumerable.Range(0, 24).Any(x => b.BackAt(x, 1).Reverse).ShouldBeFalse(screen);
        Enumerable.Range(r.X, r.Width).Any(x => IsMeterGlyph(b.BackAt(x, 0).Glyph)).ShouldBeTrue(screen);
        Enumerable.Range(r.X, r.Width).Any(x => b.BackAt(x, 0).Reverse).ShouldBeFalse(screen);
    }
}
