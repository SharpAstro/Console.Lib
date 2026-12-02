using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// CellLayout resolves a node's fill in DIR.Lib 11.111's order (issue #116): FocusHoverBackground when the node is
/// the declared cursor's row AND under the pointer, else FocusBackground while the cursor is on it, else
/// HoverBackground under the pointer, else Background. (DIR.Lib puts a pressed fill first; a cell surface has none.)
/// Fakes only: an in-memory buffer, no process, no clock.
/// </summary>
public class CellLayoutFocusHoverTests
{
    private const int Width = 20;
    private const int Rows = 3;
    private const int CursorRow = 1;

    private static readonly RGBAColor32 Bg = new(10, 10, 10, 255);
    private static readonly RGBAColor32 Hover = new(20, 90, 20, 255);
    private static readonly RGBAColor32 Focus = new(30, 30, 160, 255);
    private static readonly RGBAColor32 FocusHover = new(150, 30, 150, 255);

    private static Layout.Node Row(int i, bool withFocusHover)
    {
        var row = Layout.Builder.Text($"row{i}", 1f).RowH(1).WStar()
            .Clickable(new HitResult.ListItemHit("l", i))
            .Bg(Bg).BgHover(Hover).BgFocus(Focus);
        return withFocusHover ? row.BgFocusHover(FocusHover) : row;
    }

    private static (System.Collections.Immutable.ImmutableArray<Layout.ArrangedNode<int>> Arranged, ListCursor Cursor) Build(bool withFocusHover)
    {
        var cursor = new ListCursor();
        cursor.Open("l", CursorRow);
        var tree = Layout.Builder.VStack(Layout.Builder.VStack(Row(0, withFocusHover), Row(1, withFocusHover), Row(2, withFocusHover)))
            .ListOf(cursor, "l");
        return (Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.CellAuthored), cursor);
    }

    // Paints with the cursor on row 1 and the pointer on pointerRow (null: none); returns the background of each row.
    private static RGBAColor32[] Backgrounds(bool withFocusHover, int? pointerRow, bool cursorOn = true)
    {
        var (arranged, cursor) = Build(withFocusHover);
        if (!cursorOn)
        {
            cursor.Open("l", 99);
        }

        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var viewport = new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor);
        var surface = new CellInputSurface(new WindowUiSettings())
        {
            Pointer = pointerRow is { } p ? (2f, p + 0.5f) : null,
        };
        CellLayout.Paint(viewport, arranged, surface);
        return [.. Enumerable.Range(0, Rows).Select(r => buffer.BackAt(1, r).Style.Background)];
    }

    [Fact]
    public void NeitherCursorNorPointerPaintsBackground()
        => Backgrounds(withFocusHover: true, pointerRow: null, cursorOn: false).ShouldAllBe(c => c == Bg);

    [Fact]
    public void AHoveredRowOffTheCursorPaintsHover()
        => Backgrounds(withFocusHover: true, pointerRow: 0).ShouldBe([Hover, Focus, Bg]);

    [Fact]
    public void AnUnhoveredCursorRowPaintsFocus()
        => Backgrounds(withFocusHover: true, pointerRow: null).ShouldBe([Bg, Focus, Bg]);

    [Fact]
    public void AHoveredCursorRowPaintsFocusHover()
        => Backgrounds(withFocusHover: true, pointerRow: CursorRow).ShouldBe([Bg, FocusHover, Bg]);

    [Fact]
    public void AHoveredCursorRowWithoutFocusHoverKeepsItsFocusFill()
        => Backgrounds(withFocusHover: false, pointerRow: CursorRow).ShouldBe([Bg, Focus, Bg]);

    // Cursor on row 1, pointer on it; the row (or the stack holding the rows) is disabled as asked.
    private static RGBAColor32 CursorRowFill(bool rowDisabled, bool ancestorDisabled)
    {
        var cursor = new ListCursor();
        cursor.Open("l", CursorRow);
        Layout.Node R(int i) => rowDisabled ? Row(i, true).Disabled("no") : Row(i, true);
        var rows = Layout.Builder.VStack(R(0), R(1), R(2));
        if (ancestorDisabled)
        {
            rows = rows.Disabled("no");
        }

        var tree = Layout.Builder.VStack(rows).ListOf(cursor, "l");
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.CellAuthored);
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var viewport = new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor);
        var surface = new CellInputSurface(new WindowUiSettings()) { Pointer = (2f, CursorRow + 0.5f) };
        CellLayout.Paint(viewport, arranged, surface);
        return buffer.BackAt(1, CursorRow).Style.Background;
    }

    [Fact]
    public void AnEnabledHoveredCursorRowPaintsFocusHover()
        => CursorRowFill(rowDisabled: false, ancestorDisabled: false).ShouldBe(FocusHover);

    [Fact]
    public void ADisabledHoveredCursorRowDoesNotPaintFocusHover()
        => CursorRowFill(rowDisabled: true, ancestorDisabled: false).ShouldNotBe(FocusHover);

    [Fact]
    public void AHoveredCursorRowUnderADisabledAncestorDoesNotPaintFocusHover()
        => CursorRowFill(rowDisabled: false, ancestorDisabled: true).ShouldNotBe(FocusHover);

    // A row whose only scope-giving property is FocusHoverBackground (no Hit, no HoverBackground, not selected)
    // is still the row scope of a RevealOnRowHover child: shown with the pointer in the row, hidden elsewhere.
    private static string RevealText(float pointerY)
    {
        var row = Layout.Builder.HStack(
                Layout.Builder.Text("name", 1f).WStar(),
                Layout.Builder.Text("[>]", 1f).RevealOnRowHover())
            .RowH(1).WStar().BgFocusHover(FocusHover);
        var tree = Layout.Builder.VStack(row);
        var arranged = Layout.Engine.Arrange(tree, new Rect<int>(0, 0, Width, Rows), CellMeasureContext.CellAuthored);
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var viewport = new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor);
        var surface = new CellInputSurface(new WindowUiSettings()) { Pointer = (1f, pointerY) };
        CellLayout.Paint(viewport, arranged, surface);
        return string.Concat(Enumerable.Range(Width - 3, 3).Select(c => buffer.BackAt(c, 0).Glyph));
    }

    [Fact]
    public void AFocusHoverOnlyRowShowsItsRevealedChildWhilePointed()
        => RevealText(0.5f).ShouldBe("[>]");

    [Fact]
    public void AFocusHoverOnlyRowHidesItsRevealedChildWhenThePointerIsElsewhere()
        => RevealText(2.5f).ShouldBe("   ");

    [Fact]
    public void TheWireframeRecordsTheSameFillAsThePaint()
    {
        var (arranged, _) = Build(withFocusHover: true);
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var viewport = new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor);
        var recorder = new CellWireframe.Recorder(viewport.Size);
        CellLayout.Paint(viewport, arranged, null, false, null, recorder, (2f, CursorRow + 0.5f));
        var frame = new CellWireframeFrame(recorder.Frame, recorder.Facts, recorder.CellsWritten);

        var result = CellWireframe.CheckCells(frame);
        (result.Findings.Length + result.CellFindings.Length).ShouldBe(0, CellWireframe.Describe(result));
        frame.Frame.Fills.Any(f => f.Color == FocusHover).ShouldBeTrue();
        buffer.BackAt(1, CursorRow).Style.Background.ShouldBe(FocusHover);
    }
}
