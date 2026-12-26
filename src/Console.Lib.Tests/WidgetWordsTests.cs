#pragma warning disable CS0618 // TextAreaState is superseded and still painted
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// The texts a widget is given are words: a control character in one is a blank of the same row, and every escape that
/// is written is the widget's own.
/// </summary>
public sealed class WidgetWordsTests
{
    private const string Given = "a\e]0;t\ab\nc\rd\te\u009b1mf";
    private const string Drawn = "a ]0;t b c d e 1mf";
    private const int Width = 40;

    public static TheoryData<string> Widgets => [.. Painters.Keys];

    private static readonly Dictionary<string, (Action<ITerminalViewport> Paint, string Before)> Painters = new()
    {
        ["a bar's text"] = (on => new TextBar(on).Text(Given).Render(), ""),
        ["a bar's right text"] = (on => new TextBar(on).Text("left").RightText(Given + " ").Render(), "left".PadRight(Width - Drawn.Length - 1)),
        ["a field's label"] = (on => new TextInputBar(on).Label(Given).Render(), ""),
        ["a field's value"] = (on => new TextInputBar(on) { State = new TextInputState { Text = Given } }.Render(), ""),
        ["a list's header"] = (on => new ScrollableList<Row>(on).Items([]).Header(Given).Render(), ""),
        ["a tree's header"] = (on => new TreeView<Node>(on).Root(new Node()).Header(Given).Render(), ""),
        ["a block's span"] = (on => SoftRenderer.Render(on, 0, 0, new SoftText(Width, 1, [SoftLine.Of(Given, HAlign.Left)]), on.ColorMode), ""),
        ["a styled span"] = (on => SoftRenderer.Render(on, 0, 0,
            new SoftText(Width, 1, [SoftLine.Of(Given, HAlign.Left, new VtStyle(SgrColor.Red, SgrColor.Black))]), on.ColorMode), ""),
    };

    [Theory]
    [MemberData(nameof(Widgets))]
    public void AControlCharacterInATextIsABlank(string widget)
    {
        var (paint, before) = Painters[widget];
        var screen = new Screen(Width, 3);

        paint(screen);

        screen.RowText(0).ShouldBe((before + Drawn).PadRight(Width));
        screen.EscapesOfOthers().ShouldBeEmpty();
    }

    /// <summary>A menu without a panel, on the alternate screen and in the flow of the terminal.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AControlCharacterInAMenuIsABlank(bool alternate)
    {
        var screen = new Screen(Width, 24) { IsAlternateScreen = alternate };
        screen.Inputs.Enqueue(new ConsoleInputEvent { Key = alternate ? ConsoleKey.Enter : ConsoleKey.D1 });

        (await new Menu(screen).ShowAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token)).ShouldBe(0);

        screen.EscapesOfOthers().ShouldBeEmpty();
        screen.Written.ShouldContain(text => text.Contains(alternate ? Drawn : $"1) {Drawn}"));
        // In the flow a prompt keeps its lines; on the alternate screen each of its rows is one.
        screen.Written.ShouldContain(text => text.Contains(alternate ? Drawn : "a ]0;t b\nc\nd\te 1mf"));
    }

    [Fact]
    public void AControlCharacterInTheViewersFileNameIsABlank()
        => ImgCat.Viewer.StatusRow("1/2 a\e]0;t\ab.png: loading", 80).ShouldBe("1/2 a ]0;t b.png: loading");

    /// <summary>A document's line as well, whichever of the two states holds it, and its tab is as wide as the caret has it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AControlCharacterInADocumentsLineIsABlankAndATabFour(bool editor)
    {
        var screen = new Screen(Width, 3);

        Document(screen, "a\e]0;t\ab\te\u009b1mf\nnext", editor).Render();

        screen.RowText(0).ShouldBe("a ]0;t b    e 1mf".PadRight(Width));
        screen.RowText(1).ShouldBe("next".PadRight(Width));
        screen.EscapesOfOthers().ShouldBeEmpty();
    }

    /// <summary>
    /// The cursor stands on the character it is before, painted or as the terminal's own, and a click there puts it back:
    /// after a tab, and after a control character of two bytes that is drawn as a blank of one.
    /// </summary>
    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(false, 2, 2)]
    [InlineData(false, 3, 6)]
    [InlineData(false, 5, 8)]
    [InlineData(true, 1, 1)]
    [InlineData(true, 2, 2)]
    [InlineData(true, 3, 6)]
    [InlineData(true, 5, 8)]
    public void TheCursorStandsOnTheCharacterItIsBefore(bool editor, int at, int cell)
    {
        const string line = "\u009ba\tbc";
        var screen = new Screen(Width, 3);
        var area = Document(screen, line, editor);

        MoveTo(area, line, at);
        area.Render();

        screen.RowText(0).ShouldBe(" a    bc".PadRight(Width));
        Enumerable.Range(0, Width).Where(x => screen.Buffer.BackAt(x, 0).Reverse).ShouldBe([cell]);

        area.Caret(CaretStyle.BlinkingBar).Render();

        screen.Caret.ShouldBe((cell, 0));
        Enumerable.Range(0, Width).ShouldAllBe(x => !screen.Buffer.BackAt(x, 0).Reverse);

        MoveTo(area, line, 0);
        area.HandleMouse(new MouseEvent(0, cell * screen.CellSize.Width, 0, IsRelease: false));
        area.Render();

        screen.Caret.ShouldBe((cell, 0));
    }

    /// <summary>A selection that ends inside the line covers the cells of its characters, a tab's four among them.</summary>
    [Fact]
    public void ASelectionCoversATabsCells()
    {
        var screen = new Screen(Width, 3);
        var area = Document(screen, "ab\tcd", editor: true);
        area.Editor!.MoveCaretTo(1, extend: false);
        area.Editor.MoveCaretTo(4, extend: true);

        area.Render();

        Enumerable.Range(0, Width).Where(x => screen.Buffer.BackAt(x, 0).Reverse).ShouldBe([1, 2, 3, 4, 5, 6]);
    }

    private static TextArea Document(Screen screen, string text, bool editor)
    {
        var area = new TextArea(screen).ShowGutter(false);
        if (editor)
        {
            area.Editor = new TextEditorState { Text = text };
            area.Editor.MoveCaretTo(text.Length, extend: false);
        }
        else
        {
            area.State = new TextAreaState(text);
            area.State.MoveDocumentEnd();
        }
        return area;
    }

    private static void MoveTo(TextArea area, string line, int at)
    {
        area.Editor?.MoveCaretTo(at, extend: false);
        area.State?.MoveTo(0, Encoding.UTF8.GetByteCount(line.AsSpan(0, at)));
    }

    private sealed class Menu(IVirtualTerminal terminal) : MenuBase<int>(terminal, TimeProvider.System)
    {
        protected override Task<int> ShowAsyncCore(CancellationToken cancellationToken) => ShowMenuAsync(Given, Given, [Given, "other"], cancellationToken);
    }

    private sealed class Row : IRowLayout
    {
        public Layout.Node BuildRow(in RowContext context) => Layout.Builder.Text("row", 1f);
    }

    private sealed class Node : ITreeNode<Node>
    {
        public IReadOnlyList<Node> Children => [];
        public Layout.Node BuildNodeContent(in RowContext context) => Layout.Builder.Text("node", 1f);
    }

    /// <summary>A terminal that keeps what was written beside the cells it came to.</summary>
    private sealed class Screen : IVirtualTerminal
    {
        private readonly List<string> _written = [];

        public Screen(int width, int height)
        {
            Size = (width, height);
            Buffer.Resize(width, height);
        }

        public CellBuffer Buffer { get; } = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        public Queue<ConsoleInputEvent> Inputs { get; } = new Queue<ConsoleInputEvent>();
        public IReadOnlyList<string> Written => _written;
        public (int Column, int Row)? Caret { get; private set; }

        public (int Column, int Row) Offset => (0, 0);
        public (int Width, int Height) Size { get; }
        public TermCell CellSize => new(10, 20);
        public ColorMode ColorMode => ColorMode.Sgr16;
        public Stream OutputStream => Stream.Null;
        public bool IsAlternateScreen { get; init; }
        public ImageDisplayCapability ImageDisplayCapability => ImageDisplayCapability.NoColor;
        public bool HasSixelSupport => false;
        public bool HasColorSupport => true;
        public bool IsInputRedirected => false;
        public bool IsOutputRedirected => false;

        public void SetCursorPosition(int left, int top) => Buffer.MoveTo(left, top);
        public void SetCaret(int column, int row, CaretStyle style) => Caret = (column, row);
        public void HideCaret() => Caret = null;
        public void Clear() { }
        public void Flush() { }
        public Task InitAsync() => Task.CompletedTask;
        public void EnterAlternateScreen() { }
        public bool HasInput() => Inputs.Count > 0;
        public ConsoleInputEvent TryReadInput() => Inputs.Dequeue();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Write(string text)
        {
            _written.Add(text);
            Buffer.Write(text);
        }

        // The line end is the terminal's own, so it is not among what was written.
        public void WriteLine(string? text = null)
        {
            _written.Add(text ?? "");
            Buffer.Write((text ?? "") + "\n");
        }

        public string RowText(int row) => string.Concat(Enumerable.Range(0, Size.Width).Select(x => Buffer.BackAt(x, row).Glyph));

        /// <summary>What was written with a control character in it that begins no colour (<c>\e[</c> and digits to an
        /// <c>m</c>) and is no line end or tab of a text of several lines.</summary>
        public IReadOnlyList<string> EscapesOfOthers()
            => [.. _written.Select(text => Regex.Replace(text, @"\e\[[0-9;]*m", "")).Where(text => text.Any(c => char.IsControl(c) && c is not ('\n' or '\t')))];
    }
}
