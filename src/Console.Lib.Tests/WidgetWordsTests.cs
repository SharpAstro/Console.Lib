#pragma warning disable CS0618 // TextAreaState is superseded and still painted
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        Row0(screen).ShouldBe((before + Drawn).PadRight(Width));
        screen.EscapesOfOthers().ShouldBeEmpty();
    }

    /// <summary>A document's line as well, whichever of the two states holds it; its own line ends stay what they are.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AControlCharacterInADocumentsLineIsABlank(bool editor)
    {
        const string line = "a\e]0;t\ab\te\u009b1mf";
        var screen = new Screen(Width, 3);
        var area = new TextArea(screen).ShowGutter(false).Caret(CaretStyle.BlinkingBar);
        if (editor)
        {
            area.Editor = new TextEditorState { Text = line + "\nnext" };
        }
        else
        {
            area.State = new TextAreaState(line + "\nnext");
        }

        area.Render();

        Row0(screen).ShouldBe("a ]0;t b e 1mf".PadRight(Width));
        screen.EscapesOfOthers().ShouldBeEmpty();
    }

    private static string Row0(Screen screen)
        => string.Concat(Enumerable.Range(0, Width).Select(x => screen.Buffer.BackAt(x, 0).Glyph));

    private sealed class Row : IRowLayout
    {
        public Layout.Node BuildRow(in RowContext context) => Layout.Builder.Text("row", 1f);
    }

    private sealed class Node : ITreeNode<Node>
    {
        public IReadOnlyList<Node> Children => [];
        public Layout.Node BuildNodeContent(in RowContext context) => Layout.Builder.Text("node", 1f);
    }

    /// <summary>A viewport that keeps what was written beside the cells it came to.</summary>
    private sealed class Screen : ITerminalViewport
    {
        private readonly List<string> _written = [];

        public Screen(int width, int height)
        {
            Size = (width, height);
            Buffer.Resize(width, height);
        }

        public CellBuffer Buffer { get; } = new CellBuffer { ColorMode = ColorMode.Sgr16 };
        public (int Column, int Row) Offset => (0, 0);
        public (int Width, int Height) Size { get; }
        public TermCell CellSize => new(10, 20);
        public ColorMode ColorMode => ColorMode.Sgr16;
        public Stream OutputStream => Stream.Null;

        public void SetCursorPosition(int left, int top) => Buffer.MoveTo(left, top);

        public void Write(string text)
        {
            _written.Add(text);
            Buffer.Write(text);
        }

        public void WriteLine(string? text = null) => Write(text + "\n");
        public void Flush() { }

        /// <summary>What was written of control characters that begins no colour (<c>\e[</c> and digits to an <c>m</c>).</summary>
        public IReadOnlyList<string> EscapesOfOthers()
            => [.. _written.Select(text => System.Text.RegularExpressions.Regex.Replace(text, @"\e\[[0-9;]*m", "")).Where(text => text.Any(char.IsControl))];
    }
}
