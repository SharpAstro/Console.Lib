using System;
using System.Collections.Generic;
using System.Linq;
using Console.Lib;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// <see cref="TextArea.Editor"/>: the terminal widget drawing and editing DIR.Lib's <see cref="TextEditorState"/>, the state
/// the pixel editor draws (SharpAstro/DIR.Lib#270), so one document is one state in a window and in a terminal.
/// </summary>
public class TextAreaEditorTests
{
    private const int Width = 20;
    private const int Rows = 4;

    private static (CellBuffer Buffer, TextArea Area) Draw(TextEditorState editor, Action<TextArea>? setup = null)
    {
        var buffer = new CellBuffer { ColorMode = ColorMode.TrueColor };
        buffer.Resize(Width, Rows);
        var area = new TextArea(new CellBufferViewport(buffer, Width, Rows, ColorMode.TrueColor)) { Editor = editor };
        setup?.Invoke(area);
        area.Render();
        return (buffer, area);
    }

    private static string RowText(CellBuffer buffer, int row) =>
        string.Concat(Enumerable.Range(0, Width).Select(c => buffer.BackAt(c, row).Glyph)).TrimEnd();

    private static string Reversed(CellBuffer buffer, int row) =>
        string.Concat(Enumerable.Range(0, Width).Where(c => buffer.BackAt(c, row).Reverse).Select(c => buffer.BackAt(c, row).Glyph));

    [Fact]
    public void It_draws_the_editors_lines_with_the_gutter_and_the_caret_cell()
    {
        var editor = new TextEditorState { Text = "hello\nworld" };
        editor.SetCaret(1, 2);
        var (buffer, _) = Draw(editor);

        RowText(buffer, 0).ShouldBe("  1 hello");
        RowText(buffer, 1).ShouldBe("  2 world");
        RowText(buffer, 2).ShouldBe("~");
        Reversed(buffer, 1).ShouldBe("r", "the caret's cell is the one after it");
        Reversed(buffer, 0).ShouldBeEmpty();
    }

    [Fact]
    public void A_selection_is_reversed_and_shows_the_line_break_it_runs_past()
    {
        var editor = new TextEditorState { Text = "one\ntwo\nthree" };
        editor.MoveCaretTo(1);
        editor.MoveCaretTo(6, extend: true);
        var (buffer, _) = Draw(editor);

        Reversed(buffer, 0).ShouldBe("ne ", "the selected part and a space for its line break");
        Reversed(buffer, 1).ShouldBe("tw");
        Reversed(buffer, 2).ShouldBeEmpty();
    }

    [Fact]
    public void Keys_go_through_the_editors_own_handling()
    {
        var editor = new TextEditorState { Text = "ab" };
        editor.CursorPos = 2;
        var (_, area) = Draw(editor);

        area.HandleChar(new ConsoleInputEvent(null, ConsoleKey.C, default, new System.Text.Rune('c'))).ShouldBeTrue();
        area.HandleKey(ConsoleKey.Enter, default).ShouldBeTrue();
        area.HandleKey(ConsoleKey.Tab, default).ShouldBeTrue();
        editor.Text.ShouldBe("abc\n    ");

        area.HandleKey(ConsoleKey.Z, ConsoleModifiers.Control).ShouldBeTrue();
        editor.Text.ShouldBe("abc\n");
        area.HandleKey(ConsoleKey.Y, ConsoleModifiers.Control).ShouldBeTrue();
        editor.Text.ShouldBe("abc\n    ");

        area.HandleKey(ConsoleKey.Home, ConsoleModifiers.Control).ShouldBeTrue();
        area.HandleKey(ConsoleKey.RightArrow, ConsoleModifiers.Shift).ShouldBeTrue();
        area.HandleKey(ConsoleKey.RightArrow, ConsoleModifiers.Shift).ShouldBeTrue();
        (editor.SelectionStart, editor.SelectionEnd).ShouldBe((0, 2), "Shift extends the selection");
        area.HandleKey(ConsoleKey.Backspace, default).ShouldBeTrue();
        editor.Text.ShouldBe("c\n    ");
        area.HandleKey(ConsoleKey.F5, default).ShouldBeFalse("a key the editor does not take");
    }

    [Fact]
    public void A_press_places_the_caret_and_a_drag_selects()
    {
        var editor = new TextEditorState { Text = "hello\nworld" };
        var (_, area) = Draw(editor);

        // A mouse event is in pixels, a cell 10 by 20 here. The gutter is 4 cells for a two-line document, so the text
        // starts at column 4.
        static MouseEvent At(int column, int row, bool release = false, bool motion = false)
            => new(0, column * 10 + 2, row * 20 + 2, release) { IsMotion = motion };

        area.HandleMouse(At(4 + 1, 1)).ShouldBeTrue();
        editor.CursorPos.ShouldBe(7);
        area.HandleMouse(At(4 + 4, 1, motion: true)).ShouldBeTrue();
        (editor.SelectionStart, editor.SelectionEnd).ShouldBe((7, 10));
        area.HandleMouse(At(4 + 4, 1, release: true)).ShouldBeFalse();
    }

    [Fact]
    public void The_caret_mode_parks_the_terminals_caret_past_the_gutter()
    {
        var editor = new TextEditorState { Text = "\tx\ny" };
        editor.CursorPos = 1;                           // after the tab, which is four cells
        var viewport = new CaretViewport(Width, Rows);
        var area = new TextArea(viewport) { Editor = editor }.Caret(CaretStyle.BlinkingBar);

        area.Render();

        string.Concat(viewport.Writes).ShouldNotContain(VtStyle.ReverseOn, customMessage: "the real caret marks the place, not a painted cell");
        viewport.Caret.ShouldBe((4 + 4, 0, CaretStyle.BlinkingBar));
    }

    /// <summary>Records what the widget writes and where it parks the caret.</summary>
    private sealed class CaretViewport(int width, int height) : ITerminalViewport
    {
        public List<string> Writes { get; } = [];
        public (int Column, int Row, CaretStyle Style)? Caret { get; private set; }
        public (int Column, int Row) Offset => (0, 0);
        public (int Width, int Height) Size => (width, height);
        public void SetCursorPosition(int left, int top) { }
        public void Write(string text) => Writes.Add(text);
        public void WriteLine(string? text = null) { }
        public TermCell CellSize => new(10, 20);
        public void Flush() { }
        public System.IO.Stream OutputStream => System.IO.Stream.Null;
        public void SetCaret(int column, int row, CaretStyle style) => Caret = (column, row, style);
        public void HideCaret() => Caret = null;
    }

    [Fact]
    public void A_long_document_draws_the_screenful_around_the_caret()
    {
        var editor = new TextEditorState { Text = string.Join("\n", Enumerable.Range(1, 100_000).Select(i => $"row {i}")) };
        editor.SetCaret(50_000, 0);
        var (buffer, area) = Draw(editor, a => a.ShowGutter(false));

        area.ScrollLine.ShouldBe(50_000 - Rows + 1);
        RowText(buffer, Rows - 1).ShouldBe("row 50001", "the caret's line is the bottom row");
        Reversed(buffer, Rows - 1).ShouldBe("r");
    }

    [Fact]
    public void The_editor_wins_over_a_text_area_state()
    {
#pragma warning disable CS0618 // TextAreaState is superseded; set beside the editor only to show which is drawn.
        var editor = new TextEditorState { Text = "editor" };
        var (buffer, _) = Draw(editor, a => a.State = new TextAreaState("state"));
#pragma warning restore CS0618
        RowText(buffer, 0).ShouldBe("  1 editor");
    }
}
