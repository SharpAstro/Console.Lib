using System.Collections.Immutable;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// DIR.Lib's <c>Builder.Markdown</c> with <c>MarkdownStyle.OnCopy</c> set, on the cell surface (DIR404 R1.6, Console.Lib #125):
/// the Copy button has no cell form, so a terminal reserves no column for it, draws no marker, and registers no
/// <c>markdown-copy</c> hit. The block is as wide, and a long line is cut at the same column, as with OnCopy null.
/// In memory only.
/// </summary>
public class CellLayoutMarkdownCopyTests
{
    private const int Rows = 8;
    private const string Source = "```\nshort\n" +
        "0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789\n```";

    private sealed record Frame(ImmutableArray<Layout.ArrangedNode<int>> Arranged, string[] Lines);

    private static Frame Paint(int width, bool withCopy, (float X, float Y)? pointer = null)
    {
        var style = new Layout.MarkdownStyle { OnCopy = withCopy ? _ => { } : null };
        var tree = Layout.Builder.VStack(Layout.Builder.Markdown(Source, style));
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(width, Rows);
        var viewport = new CellBufferViewport(buffer, width, Rows, ColorMode.TrueColor);
        var surface = new CellInputSurface(new WindowUiSettings()) { Pointer = pointer };
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, width, Rows), CellMeasureContext.PixelAuthored);
        CellLayout.Paint(viewport, arranged, surface);
        var lines = Enumerable.Range(0, Rows)
            .Select(r => string.Concat(Enumerable.Range(0, width).Select(c => buffer.BackAt(c, r).Glyph)).TrimEnd())
            .ToArray();
        return new Frame(arranged, lines);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(120)]
    public void WithOnCopy_TheBlockKeepsItsFullWidth_AndTheSameText(int width)
    {
        var plain = Paint(width, withCopy: false);
        var copy = Paint(width, withCopy: true);

        // OnCopy adds a layer (a wrapper holding the code and the button's node); the code's own nodes arrange
        // exactly where they do without it, and each added node is either as wide as the block's text area or
        // takes no cell at all (the button, which has no cell form).
        var copyRects = copy.Arranged.Select(a => a.Bounds).ToList();
        foreach (var rect in plain.Arranged.Select(a => a.Bounds))
            copyRects.ShouldContain(rect, "no column is reserved: every node arranges where it does without OnCopy");
        var plainRects = plain.Arranged.Select(a => a.Bounds).ToList();
        // The block's text area is taken from the OnCopy-free run, not restated as arithmetic over the block's padding.
        var textArea = LongLineNode(plain);
        foreach (var added in copyRects.Where(r => !plainRects.Contains(r)))
            (added.Width == 0 || (added.X == textArea.X && added.Width == textArea.Width))
                .ShouldBeTrue($"an added node {added} neither takes no cell nor spans the block's text area {textArea}");
        copy.Lines.ShouldBe(plain.Lines);
        copy.Lines.ShouldContain(l => l.Contains("short"));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(120)]
    public void ALongLine_IsCutAtTheSameColumn(int width)
    {
        var plain = Paint(width, withCopy: false);
        var copy = Paint(width, withCopy: true);

        var longPlain = plain.Lines.Single(l => l.Contains("0123456789"));
        var longCopy = copy.Lines.Single(l => l.Contains("0123456789"));
        longCopy.Length.ShouldBe(longPlain.Length);
        // The cut lands on the right edge of the long line's own node in the OnCopy-free run: the text runs out to
        // the block's padding, not to a reserve.
        longCopy.Length.ShouldBe(LongLineNode(plain).Right, "the text runs out to the block's padding, not to a reserve");
    }

    /// <summary>
    /// The arranged rect of the code block's long line: the narrowest one-row node on the row the long line paints on.
    /// It spans the block's text area (the block minus its horizontal padding), whatever DIR.Lib makes that padding.
    /// </summary>
    private static Rect<int> LongLineNode(Frame frame)
    {
        var row = Array.FindIndex(frame.Lines, l => l.Contains("0123456789"));
        row.ShouldBeGreaterThanOrEqualTo(0, "the long line is painted");
        return frame.Arranged.Select(a => a.Bounds).Where(b => b.Y == row && b.Height == 1).MinBy(b => b.Width);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(120)]
    public void NoCellIsAMarkdownCopyHit_AtRestOrHovered(int width)
    {
        var plain = Paint(width, withCopy: false);
        foreach (var pointer in new (float, float)?[] { null, (2f, 1f), (width - 2f, 1f), (width - 1f, 0f) })
        {
            var frame = Paint(width, withCopy: true, pointer);
            for (var row = 0; row < Rows; row++)
                for (var col = 0; col < width; col++)
                {
                    var hit = CellLayout.HitTest(frame.Arranged, col, row);
                    (hit is HitResult.ButtonHit b && b.Action.StartsWith("markdown-copy", StringComparison.Ordinal))
                        .ShouldBeFalse($"cell ({col},{row}) with pointer {pointer}");
                }
            frame.Lines.ShouldBe(plain.Lines, "hovering reveals no marker");
        }
    }

    [Theory]
    [InlineData(40)]
    [InlineData(120)]
    public void TheWireframeCheckFindsNothing(int width)
    {
        // The wireframe check records on its own fresh buffer, so it runs at rest (no pointer).
        var frame = Paint(width, withCopy: true, pointer: null);
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(width, Rows);
        var recorded = CellWireframe.RecordCells(new CellBufferViewport(buffer, width, Rows, ColorMode.TrueColor), frame.Arranged);
        var result = CellWireframe.CheckCells(recorded);
        result.IsEmpty.ShouldBeTrue(CellWireframe.Describe(result));
    }
}
