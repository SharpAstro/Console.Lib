using Console.Lib;
using DIR.Lib;
using DIR.Lib.Markdown;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public sealed class MarkdownRendererTests
{
    private const string Reset = "\e[0m";
    private const string Bold = "\e[1m";
    private const string Italic = "\e[3m";
    private const string Underline = "\e[4m";

    // Resolved color escapes (SGR-16 mode via VtStyle.ApplyFg)
    private static readonly string Cyan = new VtStyle(SgrColor.Cyan, default).ApplyFg(ColorMode.Sgr16);
    private static readonly string Dim = new VtStyle(SgrColor.BrightBlack, default).ApplyFg(ColorMode.Sgr16);
    private static readonly string BoldBlue = Bold + new VtStyle(SgrColor.Blue, default).ApplyFg(ColorMode.Sgr16);
    private static readonly string BoldCyan = Bold + new VtStyle(SgrColor.Cyan, default).ApplyFg(ColorMode.Sgr16);
    private static readonly string BoldWhite = Bold + new VtStyle(SgrColor.BrightWhite, default).ApplyFg(ColorMode.Sgr16);

    // ── VisibleLength ─────────────────────────────────────────────────

    [Fact]
    public void VisibleLength_PlainText_ReturnsLength()
    {
        MarkdownRenderer.VisibleLength("hello").ShouldBe(5);
    }

    [Fact]
    public void VisibleLength_WithAnsi_IgnoresEscapes()
    {
        MarkdownRenderer.VisibleLength($"{Bold}hello{Reset}").ShouldBe(5);
        MarkdownRenderer.VisibleLength($"{Cyan}a{Reset}{Dim}b{Reset}").ShouldBe(2);
    }

    [Fact]
    public void VisibleLength_IgnoresAHyperlinkWhoseUrlContainsAnM()
    {
        // 'm' is the SGR final byte, and an OSC 8 open was skipped only up to the first one of those,
        // wherever it fell in the URL.
        MarkdownRenderer.VisibleLength("\e]8;;https://example.com/more\alabel\e]8;;\a").ShouldBe(5);
        MarkdownRenderer.VisibleLength("\e]8;;https://example.com\e\\label\e]8;;\e\\").ShouldBe(5);
    }

    [Fact]
    public void VisibleLength_Empty_ReturnsZero()
    {
        MarkdownRenderer.VisibleLength("").ShouldBe(0);
    }

    // ── Inline formatting ─────────────────────────────────────────────

    // Note: Phase F renderer uses selective SGR unset codes (22 / 23
    // for no-bold / no-italic) instead of a full reset on emphasis
    // close — preserves outer underline / colour when emphasis is
    // nested inside a link or color inline. These tests assert on the
    // emitted SGR enable/disable codes accordingly.

    private const string NoBold = "\e[22m";
    private const string NoItalic = "\e[23m";

    [Fact]
    public void FormatInline_Bold()
    {
        var result = MarkdownRenderer.FormatInline("**hello**", ColorMode.Sgr16);
        result.ShouldBe($"{Bold}hello{NoBold}");
    }

    [Fact]
    public void FormatInline_Italic()
    {
        var result = MarkdownRenderer.FormatInline("*hello*", ColorMode.Sgr16);
        result.ShouldBe($"{Italic}hello{NoItalic}");
    }

    [Fact]
    public void FormatInline_BoldItalic()
    {
        var result = MarkdownRenderer.FormatInline("***hello***", ColorMode.Sgr16);
        // Bold + italic on, content, italic + bold off — both attributes
        // selectively cleared so the result has visible length 5.
        result.ShouldContain(Bold);
        result.ShouldContain(Italic);
        result.ShouldContain("hello");
        result.ShouldContain(NoBold);
        result.ShouldContain(NoItalic);
        MarkdownRenderer.VisibleLength(result).ShouldBe(5);
    }

    [Fact]
    public void FormatInline_Link()
    {
        var result = MarkdownRenderer.FormatInline("[click](http://example.com)", ColorMode.Sgr16);
        // OSC 8 hyperlink wrap (`\e]8;;URL\a`) makes the label clickable
        // on supporting terminals; the underline + colour give visual
        // affordance for unsupporting terminals; the dim `(url)` after
        // keeps the URL visible + copy-pasteable for plain-text dumps.
        var oscOpen = "\e]8;;http://example.com\a";
        var oscClose = "\e]8;;\a";
        result.ShouldBe($"{oscOpen}{Underline}{Cyan}click{Reset}{oscClose}{Dim} (http://example.com){Reset}");
    }

    /// <summary>What a document holds of escapes is words: each one in the result is the renderer's own. Tabs and line ends are read as before.</summary>
    [Fact]
    public void ADocumentsOwnEscapes_AreWords()
    {
        const string document = "one \e]0;title\atwo\r\nthree\r\n\r\n[link](https://x/\e]52;c;eA==\a)\n\n```\n\tcode\e[2J\u009b1m\n```\n\n| a |\n|---|\n| \e[31mcell |\n";

        var drawn = string.Join('\n', MarkdownRenderer.RenderLines(document, 80, ColorMode.TrueColor));

        foreach (var theirs in new[] { "\e]0;", "\e]52", "\e[2J", "\e[31mcell", "\u009b", "\r" })
        {
            drawn.ShouldNotContain(theirs);
        }
        foreach (var words in new[] { "one  ]0;title two", "three", "link", "https://x/ ]52;c;eA== ", "code [2J 1m", " [31mcell" })
        {
            drawn.ShouldContain(words);
        }
    }

    /// <summary>Markdown has three line ends, and a document reads the same with each of them.</summary>
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ADocumentReadsTheSameWithEachLineEnd(string end)
    {
        const string document = "# Title\n\nfirst\nline\n\n- a\n- b\n\n```\n\tcode 1\ncode 2\n```\n\n| h |\n|---|\n| c |\n";

        var drawn = MarkdownRenderer.RenderLines(document.Replace("\n", end), 80, ColorMode.TrueColor);

        drawn.ShouldBe(MarkdownRenderer.RenderLines(document, 80, ColorMode.TrueColor));
        drawn.Count.ShouldBeGreaterThan(8);
        VtText.Words(document.Replace("\n", end), lines: true).ShouldBe(document.Replace("\n", end == "\r" ? "\n" : end));
    }

    // ── Bare addresses (DIR.Lib 12.2 MdLink.IsAutolink) ───────────────
    // A bare http://, https:// or www. address is a link whose label is the address, so it reads once.

    [Fact]
    public void FormatInline_BareAddress_IsALinkShownOnce()
    {
        var result = MarkdownRenderer.FormatInline("https://example.com", ColorMode.Sgr16);

        result.ShouldBe($"\e]8;;https://example.com\a{Underline}\e[36mhttps://example.com{Reset}\e]8;;\a");
    }

    [Fact]
    public void FormatInline_WwwAddress_ShowsAsWrittenWithAnHttpTarget()
    {
        var result = MarkdownRenderer.FormatInline("www.example.org", ColorMode.Sgr16);

        result.ShouldBe($"\e]8;;http://www.example.org\a{Underline}\e[36mwww.example.org{Reset}\e]8;;\a");
    }

    [Fact]
    public void FormatInline_BareAddress_LinkResolverChangesTheTargetOnly()
    {
        var lines = MarkdownRenderer.RenderLines("https://example.com", 80, ColorMode.Sgr16, linkResolver: u => u + "/r");

        lines.Count.ShouldBe(1);
        lines[0].ShouldBe($"\e]8;;https://example.com/r\a{Underline}\e[36mhttps://example.com{Reset}\e]8;;\a");
    }

    [Fact]
    public void FormatInline_BareAddress_UnderNoColorIsTheAddressOnceWithNoEscape()
    {
        var result = MarkdownRenderer.FormatInline("see https://example.com now", ColorMode.None);

        result.ShouldBe("see https://example.com now");
    }

    [Fact]
    public void FormatInline_LabelledLink_StillShowsItsAddress()
    {
        var result = MarkdownRenderer.FormatInline("[click](https://example.com)", ColorMode.None);

        result.ShouldBe("click (https://example.com)");
    }

    [Fact]
    public void RenderLines_BareAddressBrokenAtTheWidth_BreaksLikeTextAndKeepsTheWholeTarget()
    {
        var md = $"see {LongUrl} now";
        string[] expected = ["see", "https://example.com/", "docs/markdown-", "tables.md now"];

        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.None })
        {
            var lines = MarkdownRenderer.RenderLines(md, 20, breakLongWords: true, mode);

            lines.Select(StripEscapes).ToArray().ShouldBe(expected);
            if (mode == ColorMode.Sgr16)
            {
                // Each piece of the address opens OSC 8 with the whole address and closes it on its line.
                foreach (var i in new[] { 1, 2, 3 })
                {
                    lines[i].ShouldContain($"\e]8;;{LongUrl}\a");
                    lines[i].ShouldContain("\e]8;;\a");
                }
            }
        }
    }

    [Fact]
    public void RenderLines_BareAddress_WithoutBreakLongWordsStaysWholeOnOneLine()
    {
        var lines = MarkdownRenderer.RenderLines($"see {LongUrl} now", 20, ColorMode.None);

        lines.ShouldBe(["see", LongUrl, "now"]);
    }

    [Fact]
    public void RenderLines_BareAddress_WithoutBreakLongWordsStaysWholeUnderColour()
    {
        var lines = MarkdownRenderer.RenderLines($"see {LongUrl} now", 20, ColorMode.Sgr16);

        lines.Select(StripEscapes).ToArray().ShouldBe(["see", LongUrl, "now"]);
        lines[1].ShouldContain($"\e]8;;{LongUrl}\a");
        lines[1].ShouldContain("\e]8;;\a");
    }

    [Fact]
    public void RenderLines_TableCellWithABareAddress_SizesItsColumnByTheAddressOnce()
    {
        var md = "| A |\n| --- |\n| https://example.com/more |";

        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);

        StripEscapes(lines[0]).ShouldBe("┌" + new string('─', "https://example.com/more".Length + 2) + "┐");
        lines.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) == MarkdownRenderer.VisibleLength(lines[0]));
    }

    [Fact]
    public void RenderLines_TableCellWithABareAddress_NarrowerThanTheAddressHoldsTheWidth()
    {
        var md = "| A |\n| --- |\n| https://example.com/more/than/fits |";

        var lines = MarkdownRenderer.RenderLines(md, 16, ColorMode.Sgr16);

        lines.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) == 16);
    }

    [Fact]
    public void RenderLines_TextAfterAnAddressInAHeading_KeepsTheHeadingStyle()
    {
        var lines = MarkdownRenderer.RenderLines("# See https://x.com for more", 80, ColorMode.Sgr16);

        lines[0].ShouldContain($"\e]8;;\a{Bold}\e[34m for more");
    }

    [Fact]
    public void RenderLines_TextAfterAnAddressInATableHeader_StaysBold()
    {
        var lines = MarkdownRenderer.RenderLines("| See https://x.com head |\n| --- |\n| a |", 80, ColorMode.Sgr16);

        lines[1].ShouldContain($"\e]8;;\a{Bold} head");
    }

    [Fact]
    public void FormatInline_TextAfterAnAddressInAColourSpan_StaysInTheSpansColour()
    {
        var result = MarkdownRenderer.FormatInline("[see https://x.com for more]{red}", ColorMode.Sgr16);

        result.ShouldContain("\e]8;;\a\e[31m for more");
    }

    [Fact]
    public void RenderLines_TextAfterInlineCodeInAHeading_KeepsTheHeadingStyle()
    {
        var lines = MarkdownRenderer.RenderLines("# See `x` for more", 80, ColorMode.Sgr16);

        lines[0].ShouldContain($"x{Reset}{Bold}\e[34m for more");
    }

    [Fact]
    public void RenderLines_TextAfterInlineMathInAHeading_KeepsTheHeadingStyle()
    {
        var lines = MarkdownRenderer.RenderLines("# See $x$ for more", 80, ColorMode.Sgr16);

        lines[0].ShouldContain($"{Reset}{Bold}\e[34m for more");
    }

    [Fact]
    public void RenderLines_TextAfterAnImageNameInAHeading_KeepsTheHeadingStyle()
    {
        var lines = MarkdownRenderer.RenderLines("# See ![](pic.png) for more", 80, ColorMode.Sgr16);

        lines[0].ShouldContain($"pic.png{Reset}{Bold}\e[34m for more");
    }

    [Fact]
    public void FormatInline_EmptyPen_LeavesOtherInlinesByteForByte()
    {
        MarkdownRenderer.FormatInline("a `code` b", ColorMode.Sgr16).ShouldBe($"a {Reset}\e[93mcode{Reset} b");
    }

    // ── Link resolution ───────────────────────────────────────────────
    // A bare relative href (`docs/foo.md`) isn't a valid absolute URI, so
    // terminals reject it as an OSC 8 target ("invalid link" in Windows
    // Terminal). `linkResolver` lets a host (mdcat) rewrite the OSC 8 target
    // — e.g. into a `file://` URI — while the visible `(url)` text keeps
    // showing the original href.

    [Fact]
    public void RenderLines_LinkResolver_RewritesOsc8TargetOnly()
    {
        var lines = MarkdownRenderer.RenderLines(
            "[docs](docs/foo.md)", 80, ColorMode.Sgr16,
            linkResolver: url => $"file:///base/{url}");

        var line = lines[0];
        line.ShouldContain("\e]8;;file:///base/docs/foo.md\a");
        line.ShouldContain("(docs/foo.md)"); // visible text stays the original href
        line.ShouldNotContain("\e]8;;docs/foo.md\a");
    }

    [Fact]
    public void RenderLines_NoLinkResolver_EmitsRawUrlUnchanged()
    {
        var lines = MarkdownRenderer.RenderLines("[docs](docs/foo.md)", 80, ColorMode.Sgr16);
        lines[0].ShouldContain("\e]8;;docs/foo.md\a");
    }

    [Fact]
    public void RenderLines_LinkResolver_AppliesInsideHeadingsListsAndTables()
    {
        var md = "# [H](h.md)\n\n- [L](l.md)\n\n| Col |\n| --- |\n| [T](t.md) |";
        var lines = MarkdownRenderer.RenderLines(
            md, 80, ColorMode.Sgr16, linkResolver: url => $"resolved/{url}");

        var joined = string.Join("\n", lines);
        joined.ShouldContain("\e]8;;resolved/h.md\a");
        joined.ShouldContain("\e]8;;resolved/l.md\a");
        joined.ShouldContain("\e]8;;resolved/t.md\a");
    }

    [Fact]
    public void FormatInline_BackslashEscape()
    {
        var result = MarkdownRenderer.FormatInline("\\*not italic\\*", ColorMode.Sgr16);
        result.ShouldBe("*not italic*");
    }

    [Fact]
    public void FormatInline_PlainText_Unchanged()
    {
        var result = MarkdownRenderer.FormatInline("no formatting here", ColorMode.Sgr16);
        result.ShouldBe("no formatting here");
    }

    [Fact]
    public void FormatInline_NestedBoldInItalic()
    {
        // *italic **bold** italic*
        // With selective SGR unsets, the outer italic stays on across
        // the inner bold span — emit italic-on once, italic-off once.
        // The inner bold emits bold-on then bold-off; italic survives.
        var result = MarkdownRenderer.FormatInline("*italic **bold** italic*", ColorMode.Sgr16);
        result.ShouldBe($"{Italic}italic {Bold}bold{NoBold} italic{NoItalic}");
    }

    // ── Headers ───────────────────────────────────────────────────────

    [Fact]
    public void RenderLines_H1_BoldBlue()
    {
        var lines = MarkdownRenderer.RenderLines("# Title", 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(1);
        lines[0].ShouldBe($"{BoldBlue}Title{Reset}");
    }

    [Fact]
    public void RenderLines_H2_BoldCyan()
    {
        var lines = MarkdownRenderer.RenderLines("## Subtitle", 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(1);
        lines[0].ShouldBe($"{BoldCyan}Subtitle{Reset}");
    }

    [Fact]
    public void RenderLines_H3_BoldWhite()
    {
        var lines = MarkdownRenderer.RenderLines("### Section", 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(1);
        lines[0].ShouldBe($"{BoldWhite}Section{Reset}");
    }

    [Fact]
    public void RenderLines_HeaderWithTrailingHashes()
    {
        var lines = MarkdownRenderer.RenderLines("## Title ##", 80, ColorMode.Sgr16);
        lines[0].ShouldBe($"{BoldCyan}Title{Reset}");
    }

    // ── Horizontal rules ──────────────────────────────────────────────

    [Fact]
    public void RenderLines_HorizontalRule_Dashes()
    {
        var lines = MarkdownRenderer.RenderLines("---", 40, ColorMode.Sgr16);
        lines.Count.ShouldBe(1);
        lines[0].ShouldBe($"{Dim}{new string('─', 40)}{Reset}");
    }

    [Fact]
    public void RenderLines_HorizontalRule_Asterisks()
    {
        var lines = MarkdownRenderer.RenderLines("***", 20, ColorMode.Sgr16);
        lines[0].ShouldBe($"{Dim}{new string('─', 20)}{Reset}");
    }

    // ── Unordered lists ───────────────────────────────────────────────

    [Fact]
    public void RenderLines_UnorderedList()
    {
        var md = "- First\n- Second\n- Third";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(3);
        lines[0].ShouldContain("•");
        lines[0].ShouldContain("First");
        lines[1].ShouldContain("Second");
    }

    [Fact]
    public void RenderLines_NestedUnorderedList()
    {
        var md = "- Outer\n  - Inner";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(2);
        lines[0].ShouldContain("•");
        lines[1].ShouldContain("◦");
    }

    // ── Ordered lists ─────────────────────────────────────────────────

    [Fact]
    public void RenderLines_OrderedList()
    {
        var md = "1. First\n2. Second";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(2);
        lines[0].ShouldContain("1.");
        lines[0].ShouldContain("First");
        lines[1].ShouldContain("2.");
    }

    // ── Tables ────────────────────────────────────────────────────────

    [Fact]
    public void RenderLines_SimpleTable()
    {
        var md = "| Name | Age |\n| --- | --- |\n| Alice | 30 |\n| Bob | 25 |";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);

        // Top border, header, separator, 2 data rows, bottom border = 6 lines
        lines.Count.ShouldBe(6);

        // Borders use box-drawing characters
        lines[0].ShouldContain("┌");
        lines[0].ShouldContain("┬");
        lines[0].ShouldContain("┐");
        lines[2].ShouldContain("├");
        lines[2].ShouldContain("┼");
        lines[2].ShouldContain("┤");
        lines[5].ShouldContain("└");
        lines[5].ShouldContain("┴");
        lines[5].ShouldContain("┘");

        // Header row contains bold names
        lines[1].ShouldContain("Name");
        lines[1].ShouldContain("Age");

        // Data rows contain values
        lines[3].ShouldContain("Alice");
        lines[4].ShouldContain("Bob");
    }

    [Fact]
    public void RenderLines_TableWithAlignment()
    {
        var md = "| Left | Center | Right |\n| :--- | :---: | ---: |\n| a | b | c |";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(5); // top + header + sep + 1 row + bottom
    }

    [Fact]
    public void RenderLines_TableWiderThanTheWidth_WrapsItsCellsInsideTheWidth()
    {
        // The table that prompted this (mdcat, 2026-09-25): one long "Why" cell made every line of the
        // table wider than the terminal, so the terminal wrapped the borders too and the grid fell apart.
        var md = """
            | Package | Why |
            |---|---|
            | `gir1.2-atspi-2.0` | The AT-SPI typelib, so Python (`gi.repository.Atspi`) can drive the desktop's print dialog under Wayland: select a printer, press Print. |
            | `cups` | A print system. |
            """;

        var lines = MarkdownRenderer.RenderLines(md, 60, ColorMode.Sgr16);

        lines.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) == 60, "every line of a wrapped table is the full width");
        var plain = lines.Select(StripEscapes).ToList();
        plain[0].ShouldStartWith("┌");
        plain[^1].ShouldStartWith("└");
        // The narrow column keeps its natural width; the wide one absorbs the shrink.
        plain[3].ShouldStartWith("│ gir1.2-atspi-2.0 │ The AT-SPI typelib");
        plain[4].ShouldStartWith("│                  │ ");
        // A wrapped row needs a rule under it, or the next row reads as its continuation.
        plain.Count(l => l.StartsWith("├")).ShouldBe(2, "the header separator, and one rule between the two rows");
    }

    [Fact]
    public void RenderLines_TableCellWithALink_SizesItsColumnByTheLabel()
    {
        // An OSC 8 open used to end at the first 'm' inside the URL, so the rest of the URL counted as
        // visible text and the link's column came out too wide.
        var md = "| A |\n| --- |\n| [x](https://example.com/more) |";

        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);

        StripEscapes(lines[0]).ShouldBe("┌" + new string('─', "x (https://example.com/more)".Length + 2) + "┐");
        lines.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) == MarkdownRenderer.VisibleLength(lines[0]));
    }

    private static string StripEscapes(string line)
        => System.Text.RegularExpressions.Regex.Replace(line, "\e\\[[0-9;]*[@-~]|\e\\][^\a]*\a", "");

    // ── Word wrapping ─────────────────────────────────────────────────

    [Fact]
    public void WordWrap_FitsInWidth_SingleLine()
    {
        var result = MarkdownRenderer.WordWrap("short text", 80);
        result.Count.ShouldBe(1);
        result[0].ShouldBe("short text");
    }

    [Fact]
    public void WordWrap_ExceedsWidth_Wraps()
    {
        var result = MarkdownRenderer.WordWrap("hello world foo bar", 11);
        result.Count.ShouldBe(2);
        result[0].ShouldBe("hello world");
        result[1].ShouldBe("foo bar");
    }

    [Fact]
    public void WordWrap_WithContinuationIndent()
    {
        var result = MarkdownRenderer.WordWrap("hello world foo bar", 11, "  ");
        result.Count.ShouldBe(2);
        result[0].ShouldBe("hello world");
        result[1].ShouldBe("  foo bar");
    }

    [Fact]
    public void WordWrap_PreservesAnsiCodes()
    {
        var text = $"{Bold}hello world{Reset}";
        var result = MarkdownRenderer.WordWrap(text, 7);
        result.Count.ShouldBe(2);
        // First line has "hello" with bold
        MarkdownRenderer.VisibleLength(result[0]).ShouldBe(5);
        // Second line has "world" with bold carried over
        result[1].ShouldContain("world");
    }

    [Fact]
    public void WordWrap_KeepsTheLeadingSpacesOnTheFirstLine()
    {
        // Splitting into words dropped them, so a list item's "  • " came out as "• " whenever the
        // item wrapped, and only then: an item that fits is returned as it came.
        var result = MarkdownRenderer.WordWrap("  • alpha beta gamma", 12, "    ");

        result.ShouldBe(["  • alpha", "    beta", "    gamma"]);
    }

    [Fact]
    public void WordWrap_NeverEmitsALineOfOnlyTheLeadingSpaces()
    {
        // A first word that does not fit after the leading spaces stays with them: a break there would
        // leave a line holding nothing but the indent.
        MarkdownRenderer.WordWrap("  abcdefghij x", 6).ShouldBe(["  abcdefghij", "x"]);
        MarkdownRenderer.WordWrap("  abcdefghij", 6, breakLongWords: true).ShouldBe(["  abcd", "efghij"]);
    }

    [Fact]
    public void RenderLines_AWrappedListItemKeepsItsIndent()
    {
        var md = "- short item\n- a much longer item that has to wrap onto a second line here";

        var lines = MarkdownRenderer.RenderLines(md, 30, ColorMode.None);

        lines[0].ShouldBe("  • short item");
        lines[1].ShouldStartWith("  • a much longer");
        lines[2].ShouldStartWith("     ");
    }

    [Fact]
    public void RenderLines_AWrappedUnicodeMathLineKeepsItsIndent()
    {
        // Display math on the Unicode path is indented two cells; the first line lost them on a wrap.
        var md = "$$\na + b + c + d + e + f + g + h + i + j + k + l + m + n\n$$";

        var lines = MarkdownRenderer.RenderLines(md, 30, ColorMode.None);

        lines.Count.ShouldBeGreaterThan(1);
        lines.ShouldAllBe(l => l.StartsWith("  ") && !l.StartsWith("   "));
    }

    private const string LongUrl = "https://example.com/docs/markdown-tables.md";

    [Fact]
    public void WordWrap_ByDefault_LeavesAWordTooLongForTheLineWhole()
    {
        // Scrollback output: the terminal soft-wraps the overflow and rejoins it on copy, so the URL
        // stays copyable. Breaking it here would put a newline in the middle of it.
        var result = MarkdownRenderer.WordWrap($"see {LongUrl} now", 20);

        result.ShouldBe(["see", LongUrl, "now"]);
    }

    [Fact]
    public void WordWrap_BreakLongWords_BreaksAfterSlashesAndHyphens()
    {
        var result = MarkdownRenderer.WordWrap($"see {LongUrl} now", 20, breakLongWords: true);

        result.ShouldBe(["see", "https://example.com/", "docs/markdown-", "tables.md now"]);
    }

    [Fact]
    public void WordWrap_BreakLongWords_FillsTheLineWhenASegmentIsItselfTooLong()
    {
        var result = MarkdownRenderer.WordWrap("abcdefghijklmnop", 6, breakLongWords: true);

        result.ShouldBe(["abcdef", "ghijkl", "mnop"]);
    }

    [Fact]
    public void WordWrap_BreakLongWords_KeepsTheContinuationIndent()
    {
        // A list item: the continuation indent counts against the width a broken word has.
        var result = MarkdownRenderer.WordWrap("• abcdefghijkl", 8, "   ", breakLongWords: true);

        result.ShouldBe(["•", "   abcde", "   fghij", "   kl"]);
    }

    [Fact]
    public void WordWrap_BreakLongWords_CarriesStylingIntoTheBrokenPart()
    {
        var result = MarkdownRenderer.WordWrap($"{Bold}abcdefgh{Reset}", 4, breakLongWords: true);

        result.ShouldBe([$"{Bold}abcd", $"{Bold}efgh{Reset}"]);
    }

    [Fact]
    public void RenderLines_BreakLongWords_KeepsAParagraphWithALinkInsideTheWidth()
    {
        var md = $"Read [the table docs]({LongUrl}) first.";

        var broken = MarkdownRenderer.RenderLines(md, 20, breakLongWords: true, ColorMode.Sgr16);
        var whole = MarkdownRenderer.RenderLines(md, 20, ColorMode.Sgr16);

        broken.ShouldAllBe(l => MarkdownRenderer.VisibleLength(l) <= 20);
        whole.ShouldContain(l => MarkdownRenderer.VisibleLength(l) > 20, "the default overload leaves the URL whole");
    }

    [Fact]
    public void WordWrap_InsideALink_ReopensTheWholeLinkOnTheNextLine()
    {
        // The carried styling was cut at the first 'm', so a link whose URL has one (.com, .md) started
        // the continuation line with a truncated, unterminated OSC 8 and the rest of the URL as text.
        const string open = "\e]8;;https://example.com/more\a";
        const string close = "\e]8;;\a";
        var text = $"{open}{Underline}alpha beta{Reset}{close} x";

        var result = MarkdownRenderer.WordWrap(text, 7);

        result.Count.ShouldBe(2);
        result[0].ShouldBe($"{open}{Underline}alpha{close}", "the link closes where the line ends");
        result[1].ShouldBe($"{open}{Underline}beta{Reset}{close} x");
    }

    // ── Mixed content ─────────────────────────────────────────────────

    [Fact]
    public void RenderLines_MixedContent()
    {
        var md = "# Hello\n\nSome **bold** text.\n\n---\n\n- Item 1\n- Item 2";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.Sgr16);
        lines.Count.ShouldBeGreaterThan(5);
    }

    [Fact]
    public void RenderLines_EmptyInput()
    {
        var lines = MarkdownRenderer.RenderLines("", 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(0);
    }

    // ── Widget ────────────────────────────────────────────────────────

    [Fact]
    public void MarkdownWidget_RendersToViewport()
    {
        var terminal = new FakeTerminal(new Queue<ConsoleInputEvent>(), 40, 10);
        var widget = new MarkdownWidget(terminal);
        widget.Markdown("# Hello\n\nWorld");
        widget.Render();

        widget.TotalLines.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void MarkdownWidget_BreaksAWordTooLongForTheViewport()
    {
        // A viewport clips what overflows, so the widget breaks the word rather than lose its tail.
        var terminal = new FakeTerminal(new Queue<ConsoleInputEvent>(), 20, 10);
        var widget = new MarkdownWidget(terminal);
        widget.Markdown("https://example.com/docs/markdown-tables.md");
        widget.Render();

        widget.TotalLines.ShouldBe(3);
    }

    [Fact]
    public void MarkdownWidget_ScrollTo_ClampsNegative()
    {
        var terminal = new FakeTerminal(new Queue<ConsoleInputEvent>(), 40, 10);
        var widget = new MarkdownWidget(terminal);
        widget.Markdown("# Test").ScrollTo(-5);
        widget.ScrollOffset.ShouldBe(0);
    }

    // ── Color inlines ─────────────────────────────────────────────────

    [Fact]
    public void FormatInline_ColorByName()
    {
        var result = MarkdownRenderer.FormatInline("[warning]{red}", ColorMode.Sgr16);
        var red = new VtStyle(SgrColor.Red, default).ApplyFg(ColorMode.Sgr16);
        result.ShouldBe($"{Reset}{red}warning{Reset}");
    }

    [Fact]
    public void FormatInline_ColorByHex()
    {
        var result = MarkdownRenderer.FormatInline("[custom]{#FF8800}", ColorMode.Sgr16);
        var color = MarkdownTheme.ParseColor("#FF8800");
        var fg = new VtStyle(color, default).ApplyFg(ColorMode.Sgr16);
        result.ShouldBe($"{Reset}{fg}custom{Reset}");
    }

    [Fact]
    public void FormatInline_ColorByHex_TrueColor()
    {
        var result = MarkdownRenderer.FormatInline("[custom]{#FF8800}", ColorMode.TrueColor);
        result.ShouldContain("\e[38;2;255;136;0m");
        result.ShouldContain("custom");
    }

    [Fact]
    public void FormatInline_InvalidColor_NotParsed()
    {
        // Invalid color name should fall through — treated as literal text
        var result = MarkdownRenderer.FormatInline("[text]{notacolor}", ColorMode.Sgr16);
        result.ShouldContain("[text]");
        result.ShouldContain("{notacolor}");
    }

    [Fact]
    public void RenderLines_ColorInline_InParagraph()
    {
        var lines = MarkdownRenderer.RenderLines("This has a [warning]{red} word.", 80, ColorMode.Sgr16);
        lines.Count.ShouldBe(1);
        lines[0].ShouldContain("warning");
        var red = new VtStyle(SgrColor.Red, default).ApplyFg(ColorMode.Sgr16);
        lines[0].ShouldContain(red);
    }

    // ── No-color mode ─────────────────────────────────────────────────

    [Fact]
    public void RenderLines_NoColor_NoEscapes()
    {
        var lines = MarkdownRenderer.RenderLines("# Hello\n\n**bold** and [link](http://x.com)", 80, ColorMode.None);
        foreach (var line in lines)
            line.ShouldNotContain("\e[");
    }

    [Fact]
    public void FormatInline_NoColor_PlainText()
    {
        var result = MarkdownRenderer.FormatInline("[colored]{red}", ColorMode.None);
        result.ShouldNotContain("\e[");
        result.ShouldContain("colored");
    }

    // ── Theme customization ───────────────────────────────────────────

    [Fact]
    public void RenderLines_CustomTheme_UsesCustomColors()
    {
        var theme = MarkdownTheme.Default with { Heading1 = SgrColor.Green.ToRgba() };
        var lines = MarkdownRenderer.RenderLines("# Title", 80, ColorMode.Sgr16, theme);
        var green = new VtStyle(SgrColor.Green, default).ApplyFg(ColorMode.Sgr16);
        lines[0].ShouldContain(green);
        lines[0].ShouldContain("Title");
    }

    // ── ParseColor ────────────────────────────────────────────────────

    [Fact]
    public void ParseColor_NamedColor()
    {
        MarkdownTheme.ParseColor("red").ShouldBe(SgrColor.Red.ToRgba());
        MarkdownTheme.ParseColor("BrightCyan").ShouldBe(SgrColor.BrightCyan.ToRgba());
    }

    [Fact]
    public void ParseColor_HexColor()
    {
        MarkdownTheme.ParseColor("#FF0000").ShouldBe(new RGBAColor32(0xFF, 0x00, 0x00, 0xFF));
        MarkdownTheme.ParseColor("#1A2B3C").ShouldBe(new RGBAColor32(0x1A, 0x2B, 0x3C, 0xFF));
    }

    [Fact]
    public void ParseColor_Invalid_Throws()
    {
        Should.Throw<ArgumentException>(() => MarkdownTheme.ParseColor("notacolor"));
    }

    [Fact]
    public void TryParseColor_Invalid_ReturnsFalse()
    {
        MarkdownTheme.TryParseColor("nope", out _).ShouldBeFalse();
    }

    // ── Fenced code blocks + inline code ─────────────────────────────────

    [Fact]
    public void FencedCodeBlock_RendersWithRules()
    {
        var md = "```\nprint(\"hi\")\n```";
        var lines = MarkdownRenderer.RenderLines(md, 40, ColorMode.None);
        // Three lines: top rule, body, bottom rule.
        lines.Count.ShouldBe(3);
        lines[0].ShouldContain("─");
        lines[1].Trim().ShouldBe("print(\"hi\")");
        lines[2].ShouldContain("─");
    }

    [Fact]
    public void FencedCodeBlock_WithLanguageTag_IncludesLabel()
    {
        var md = "```python\nx = 1\n```";
        var lines = MarkdownRenderer.RenderLines(md, 40, ColorMode.None);
        lines[0].ShouldContain("python");
    }

    [Fact]
    public void CodeInline_RendersWithCodeColor()
    {
        var md = "use `foo` here";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        // ColorMode.None suppresses escapes, so we just check the content survives.
        string.Join("", lines).ShouldContain("foo");
    }

    // ── Math: inline ($x$) and display ($$x$$) ──────────────────────────

    [Fact]
    public void MathInline_RendersSuperscriptUnicode()
    {
        var md = "Einstein: $E = mc^2$.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("", lines);
        // c^2 → c² via the Unicode superscript table.
        joined.ShouldContain("c²");
        // Surrounding prose survives.
        joined.ShouldContain("Einstein");
    }

    [Fact]
    public void MathInline_FracProducesFractionSlash()
    {
        var md = "half is $\\frac{1}{2}$.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        // \frac renders with U+2044 (fraction slash), not plain '/'.
        string.Join("", lines).ShouldContain("⁄");
    }

    [Fact]
    public void MathInline_GreekLetterCommand()
    {
        var md = "angle: $\\alpha + \\beta$.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldContain("α");
        joined.ShouldContain("β");
    }

    [Fact]
    public void MathBlock_RendersAsBlock()
    {
        var md = "Before.\n\n$$E = mc^2$$\n\nAfter.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("\n", lines);
        joined.ShouldContain("Before");
        joined.ShouldContain("c²");
        joined.ShouldContain("After");
    }

    // ── LaTeX wrapper preprocessing ──────────────────────────────────────

    [Fact]
    public void LatexInlineWrapper_RendersLikeDollarMath()
    {
        // \(x^2\) should pre-process into $x^2$ and render the same way.
        var lines = MarkdownRenderer.RenderLines("here: \\(x^2\\).", 80, ColorMode.None);
        string.Join("", lines).ShouldContain("x²");
    }

    [Fact]
    public void LatexDisplayWrapper_RendersLikeDoubleDollarMath()
    {
        var lines = MarkdownRenderer.RenderLines("\\[E = mc^2\\]", 80, ColorMode.None);
        string.Join("", lines).ShouldContain("c²");
    }

    // ── Parse-failure fallback ───────────────────────────────────────────

    [Fact]
    public void MathInline_ParseError_FallsBackToLiteral()
    {
        // A trailing unmatched paren has no valid parse — the renderer should
        // emit the source literally rather than throwing.
        var lines = MarkdownRenderer.RenderLines("oops: $\\frac{1}{$.", 80, ColorMode.None);
        // The render should at least include "oops:" and not crash.
        string.Join("", lines).ShouldContain("oops");
    }

    // ── Pixel-rendered display math ──────────────────────────────────────

    [Fact]
    public void MathBlock_HalfBlockMode_EmitsPixelOutputOrFallsBackCleanly()
    {
        // Asking for half-block (most universal pixel mode) — if a usable
        // math font is installed the renderer emits multi-row pixel output;
        // if not, it falls back to the single-line Unicode path. Either way
        // the call must not throw, and "Before"/"After" prose must survive.
        var md = "Before.\n\n$$E = mc^2$$\n\nAfter.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None, theme: null, mathMode: BoxRenderMode.HalfBlock);
        var joined = string.Join("\n", lines);
        joined.ShouldContain("Before");
        joined.ShouldContain("After");
        lines.Count.ShouldBeGreaterThan(0);
    }

    private static readonly string MathFont = Path.Combine(AppContext.BaseDirectory, "Fonts", "STIX2Math.otf");

    // Fourteen terms: at the sextant raster's default size this is well over 100 cells wide. The
    // delimiters go on their own lines, so these are display blocks (MdMathBlock). A one-line $$...$$ is
    // display math inside a paragraph, which rasters too but through the paragraph split
    // (DisplayMathInParagraphTests).
    private const string LongFormula = "$$\na + b + c + d + e + f + g + h + i + j + k + l + m + n\n$$";
    private const string ShortFormula = "$$\nE = mc^2\n$$";

    /// <summary>Cells a line occupies: escapes stripped, one per rune (a sextant is a surrogate pair).</summary>
    private static int Cells(string line) => StripEscapes(line).EnumerateRunes().Count();

    [Fact]
    public void MathBlock_Raster_ShrinksToFitTheWidth()
    {
        File.Exists(MathFont).ShouldBeTrue("the test project copies mdcat's STIX Two Math next to the tests");

        var lines = MarkdownRenderer.RenderLines(LongFormula, 100, ColorMode.TrueColor,
            mathMode: BoxRenderMode.Sextant, mathFontPath: MathFont);

        lines.Count.ShouldBeGreaterThan(1, "a raster spans several rows; the Unicode path would be one");
        lines.ShouldNotContain(l => l.Contains("a + b"));
        lines.ShouldAllBe(l => Cells(l) <= 100);
        lines.ShouldAllBe(l => !l.Contains('\r'), "StringWriter.WriteLine's \\r must not survive the split");
    }

    [Fact]
    public void MathBlock_Raster_TooWideEvenShrunk_FallsBackToUnicode()
    {
        // Shrunk far enough to fit 30 cells a formula is unreadable, and the Unicode path wraps.
        var lines = MarkdownRenderer.RenderLines(LongFormula, 30, ColorMode.TrueColor,
            mathMode: BoxRenderMode.Sextant, mathFontPath: MathFont);

        StripEscapes(string.Join(" ", lines)).ShouldContain("a + b");
        lines.ShouldAllBe(l => Cells(l) <= 30);
    }

    [Theory]
    [InlineData(BoxRenderMode.Sextant)]
    [InlineData(BoxRenderMode.HalfBlock)]
    [InlineData(BoxRenderMode.Sixel)]
    public void MathBlock_UnderColorModeNone_TakesTheUnicodePath(BoxRenderMode mode)
    {
        // ColorMode.None promises no escape sequences, and every raster encoding is made of them.
        var raster = MarkdownRenderer.RenderLines(ShortFormula, 80, ColorMode.None,
            mathMode: mode, mathFontPath: MathFont);

        raster.ShouldBe(MarkdownRenderer.RenderLines(ShortFormula, 80, ColorMode.None));
        raster.ShouldAllBe(l => !l.Contains('\e'));
    }

    [Theory]
    [InlineData(@"\{1, 2, 3\}")]
    [InlineData(@"\{a\}")]
    [InlineData(@"\left\{ 1, 2 \right\}")]
    [InlineData(@"\lbrace x \rbrace")]
    [InlineData(@"\boxed{\{a\}}")]
    public void MathBlock_EscapedBraces_Raster(string source)
    {
        // DIR.Lib's preparation helper keeps a set's braces, \left\{ and \lbrace included, for the grammar
        // to draw as a curly bracket box. Console.Lib used to run its own copy of that preparation, which
        // had no brace and so sent every set to the Unicode path.
        var md = $"$$\n{source}\n$$";
        var unicode = MarkdownRenderer.RenderLines(md, 80, ColorMode.TrueColor);

        foreach (var mode in new[] { BoxRenderMode.Sixel, BoxRenderMode.Sextant, BoxRenderMode.HalfBlock })
        {
            MarkdownRenderer.RenderLines(md, 80, ColorMode.TrueColor, mathMode: mode, mathFontPath: MathFont)
                .ShouldNotBe(unicode, $"{mode} should raster {source}");
        }
    }

    [Theory]
    [InlineData(@"\{1, 2, 3\}", "{1,2,3}")]
    [InlineData(@"\{a\}", "{a}")]
    [InlineData(@"\boxed{\{a\}}", "{a}")]
    public void MathBlock_EscapedBraces_KeepTheirBraces_OnTheUnicodePath(string source, string expected)
    {
        // Spaces aside, which are DIR.Lib's to set.
        var lines = MarkdownRenderer.RenderLines($"$$\n{source}\n$$", 80, ColorMode.TrueColor);

        StripEscapes(string.Join("\n", lines)).Replace(" ", "").ShouldContain(expected);
    }

    /// <summary>
    /// A display formula holding <c>\text</c> rasters: most of those a document writes for KaTeX hold one,
    /// and the box path used to turn every one of them away.
    /// </summary>
    [Theory]
    [InlineData(BoxRenderMode.Sixel)]
    [InlineData(BoxRenderMode.Sextant)]
    [InlineData(BoxRenderMode.HalfBlock)]
    public void MathBlock_WithText_Rasters(BoxRenderMode mode)
    {
        const string md = "$$\n\\text{Mask} = \\text{Input} - \\text{Starless}\n$$";
        MarkdownRenderer.RenderLines(md, 80, ColorMode.TrueColor, mathMode: mode, mathFontPath: MathFont)
            .ShouldNotBe(MarkdownRenderer.RenderLines(md, 80, ColorMode.TrueColor));
    }

    /// <summary>
    /// Display math is centred in the width, as KaTeX centres it, whether it rasters or reads as Unicode:
    /// 20 columns more width put each of its lines 10 columns further right, and nothing else moves.
    /// </summary>
    [Theory]
    [InlineData(BoxRenderMode.Sixel)]
    [InlineData(BoxRenderMode.Sextant)]
    [InlineData(BoxRenderMode.HalfBlock)]
    [InlineData(null)]
    public void MathBlock_IsCentred(BoxRenderMode? mode)
    {
        List<string> At(int width) => MarkdownRenderer.RenderLines("$$\nx^2 + y^2\n$$", width, ColorMode.TrueColor,
            mathMode: mode, mathFontPath: MathFont).Where(l => l.Length > 0).ToList();

        var narrow = At(60);
        narrow.ShouldNotBeEmpty();
        At(80).ShouldBe(narrow.Select(l => new string(' ', 10) + l).ToList());
    }

    /// <summary>
    /// A list item keeps its marker when its first block is not a paragraph, or when it has none: the marker
    /// goes on a line of its own. DIR.Lib's block parser now parses an item's lines like a document, so
    /// <c>1. ## Step</c>, <c>- - foo</c> and an empty <c>-</c> reach here, and the marker was printed only
    /// ahead of a paragraph (DIR.Lib #129 round 1 B3).
    /// </summary>
    [Fact]
    public void ListItem_WithNoLeadingParagraph_KeepsItsMarker()
    {
        static MdParagraph Para(string text) => new([new MdLiteral(text)]);
        var steps = new MdList(true, 1, [new MdListItem([new MdHeading(2, [new MdLiteral("Step")])]), new MdListItem([new MdHeading(2, [new MdLiteral("Next")])])]);
        var bullets = new MdList(false, 0, [new MdListItem([]), new MdListItem([Para("b")])]);
        var nested = new MdList(false, 0, [new MdListItem([new MdList(false, 0, [new MdListItem([Para("foo")])])])]);

        string[] Plain(MdList list) => MarkdownRenderer.RenderBlocks([list], 80, breakLongWords: false, ColorMode.None)
            .Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToArray();

        Plain(steps).ShouldBe(["  1.", "Step", "  2.", "Next"]);
        Plain(bullets).ShouldBe(["  •", "  • b"]);
        Plain(nested).ShouldBe(["  •", "    ◦ foo"]);
    }

    [Fact]
    public void MathBlock_NoMathModeArg_UsesUnicodePath()
    {
        // Default mathMode is null — pixel rendering is opt-in, so existing
        // callers keep the single-row Unicode rendering they had before.
        var lines = MarkdownRenderer.RenderLines("$$x^2$$", 80, ColorMode.None);
        string.Join("", lines).ShouldContain("x²");
    }

    // ── Loose-Unicode boundary scan respects LaTeX backslash math ────────

    [Fact]
    public void LooseLatex_LlInsideLatexParen_RendersWithSpaces()
    {
        // Regression: when \(..\) was rewritten to $..$ in the preprocessing
        // pass, SubstituteLooseLatexOutsideMath caught the resulting $..$
        // boundary and left \ll alone, letting the math grammar tokenise it
        // as `rel` and emit `v ≪ c` with proper spaces. After Path 1 moved
        // \(..\) handling into LatexBackslashInlineParser, the bare \(..\)
        // form was no longer being detected as math by the prose-substitution
        // scan, so `\ll` got substituted to `≪` upstream and the math grammar
        // saw the bare Unicode glyph, dropped surrounding spaces via the
        // juxtaposition rule, and rendered `v≪c`.
        var lines = MarkdownRenderer.RenderLines("Test: \\( v \\ll c \\) end.", 80, ColorMode.None);
        string.Join("", lines).ShouldContain(" ≪ ");
    }

    [Fact]
    public void LooseLatex_DivInsideLatexBracket_NotSubstitutedInProse()
    {
        // The \[..\] form should NOT have its body substituted by the
        // prose-Unicode pass — the math grammar owns it. We only verify the
        // body isn't being double-handled, not the final spacing (that's a
        // separate concern: the latex grammar needs `\div` added to its
        // `rel` rules to get the same `Visit(Rel)`-style spaced rendering
        // that `\ll` and `\approx` get; currently it falls through `cmd`
        // and juxtaposes without spaces).
        var lines = MarkdownRenderer.RenderLines("\\[ a \\div b \\]", 80, ColorMode.None);
        string.Join("", lines).ShouldContain("÷");
        // Either spaced (after the future latex-grammar fix) or unspaced
        // (current behaviour) — what we explicitly DON'T want is the raw
        // `\div` to survive into the output.
        string.Join("", lines).ShouldNotContain("\\div");
    }

    // ── Bare \boxed{} (math-benchmark final-answer convention) ───────────

    [Fact]
    public void BareBoxed_OutsideMathDelimiters_RendersAsMath()
    {
        // Qwen-Math / DeepSeek-R1-style "final answer" emission: \boxed{...}
        // sits in prose with no $$/\[/$/\( wrapper. Renderer must still treat
        // it as math, otherwise the literal "\boxed{...}" leaks into the page.
        var md = "Energy: \\boxed{E = mc^2 + \\frac{1}{2}mv^2}";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\boxed");
        joined.ShouldContain("Energy:");
        joined.ShouldContain("mc²");
    }

    [Fact]
    public void BareBoxed_NestedBraces_BalancesCorrectly()
    {
        // The body has a nested \frac{...}{...} — a non-greedy regex would
        // stop at the first '}' and leave "}mv^2}" stranded as prose. The
        // balanced-brace scanner has to walk the whole body.
        var md = "Result: \\boxed{\\frac{1}{2}mv^2}";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\boxed");
        joined.ShouldNotContain("\\frac");
        joined.ShouldNotContain("}mv");
    }

    [Fact]
    public void BareBoxed_InsideExistingMathSpan_NotDoubleWrapped()
    {
        // A \boxed{} already inside $$...$$ must be left alone — the math
        // pipeline's own handler renders the body. Double-wrapping with $
        // would break the dollar-balanced parse.
        var md = "$$\\boxed{x^2}$$";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        string.Join("", lines).ShouldNotContain("\\boxed");
    }

    [Fact]
    public void BareBoxed_PreservesProseAroundIt()
    {
        // The surrounding sentence text must survive the wrap. Pre-wrap
        // prose, the boxed math, post-wrap prose — all three regions
        // intact.
        var md = "Before \\boxed{x} after.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldContain("Before");
        joined.ShouldContain("after.");
    }

    // ── Real-world model output patterns ─────────────────────────────────

    [Fact]
    public void DisplayMath_InsideListItem_NoLiteralBracketsLeak()
    {
        // Mirrors what DeepSeek-R1 emits for "is 131 prime": a numbered list item
        // whose body contains a display-math block. The \[ and \] markers must
        // not survive into the rendered output.
        var md = "- **7:**\n   \\[\n   131 ÷ 7 ≈ 18.714...\n   \\]\n   Not an integer.";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("\n", lines);
        joined.ShouldNotContain("\\[");
        joined.ShouldNotContain("\\]");
        joined.ShouldContain("131");
    }

    [Fact]
    public void DisplayMath_InsideNestedListItem_NoLiteralBracketsLeak()
    {
        // The actual DeepSeek-R1 "is 131 prime" pattern: ordered top-level list
        // containing nested unordered items whose body has \[ ... \] math.
        // Indentation: ordered marker at col 0, continuation at col 3; nested
        // unordered marker at col 3, continuation at col 5.
        var md =
            "1. **List Prime Numbers Up to the Square Root of 131:**\n" +
            "\n" +
            "   - **7:**\n" +
            "     \\[\n" +
            "     131 ÷ 7 ≈ 18.714...\n" +
            "     \\]\n" +
            "     Not an integer.\n";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("\n", lines);
        joined.ShouldNotContain("\\[");
        joined.ShouldNotContain("\\]");
        joined.ShouldContain("131");
    }

    [Fact]
    public void BoxedMacro_StrippedFromRender()
    {
        // \boxed{X} is a LaTeX macro for drawing a border around X. The math
        // grammar doesn't know it — must be pre-expanded before parsing or it
        // surfaces as literal "\boxed" in the output.
        var lines = MarkdownRenderer.RenderLines("$$\\boxed{x = 7}$$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\boxed");
        joined.ShouldContain("7");
    }

    [Fact]
    public void TextMacro_PreservesSpacesInContent()
    {
        // \text{X} switches to text mode inside math. The grammar would otherwise
        // tokenise each letter as a math-italic variable and lose the spaces.
        var lines = MarkdownRenderer.RenderLines("$$\\text{is a prime number}$$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\text");
        joined.ShouldContain("is a prime number");
    }

    [Fact]
    public void BoxedTextCombination_RendersCleanly()
    {
        // The end-of-DeepSeek-thinking-block answer pattern.
        var lines = MarkdownRenderer.RenderLines("\\[\\boxed{131\\text{ is a prime number}}\\]", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\boxed");
        joined.ShouldNotContain("\\text");
        joined.ShouldContain("131");
        joined.ShouldContain("is a prime number");
    }

    [Fact]
    public void Sqrt_WithUnicodeOperators_StillRendersSqrtGlyph()
    {
        // Real-world output from a chain-of-thought model: "\sqrt{131} ≈ 11.45".
        // The math grammar's lexer has no rule for U+2248 (≈), so a naive parse
        // bails on it and \sqrt never gets to render. Pre-processing must
        // substitute the unknown char with a placeholder so the rest of the
        // expression (including \sqrt) renders normally.
        var lines = MarkdownRenderer.RenderLines("$\\sqrt{131} ≈ 11.45$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\sqrt");
        joined.ShouldContain("√"); // √
        joined.ShouldContain("131");
        joined.ShouldContain("11.45");
    }

    [Fact]
    public void Sqrt_StandaloneStillRenders()
    {
        var lines = MarkdownRenderer.RenderLines("$\\sqrt{131}$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldContain("√"); // √
        joined.ShouldContain("131");
    }

    [Fact]
    public void UnicodeOperators_PreservedInOutput()
    {
        // ÷ ≈ ≤ should survive an arithmetic expression and not abort the parse.
        var lines = MarkdownRenderer.RenderLines("$131 ÷ 7 ≈ 18.71$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldContain("÷"); // ÷
        joined.ShouldContain("≈"); // ≈
        joined.ShouldContain("131");
        joined.ShouldContain("18.71");
    }

    [Fact]
    public void LooseLatexInProse_DivConvertedToUnicode()
    {
        // Model emits LaTeX commands without $…$ wrappers. The user shouldn't
        // see "\div" — convert common math commands to their Unicode glyph
        // in prose regions.
        var lines = MarkdownRenderer.RenderLines("131\\div2 = 65.5", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\div");
        joined.ShouldContain("÷");
    }

    [Fact]
    public void LooseLatexInProse_QuadConvertedToSpace()
    {
        var lines = MarkdownRenderer.RenderLines("131/2 = 65.5\\quad(Not an integer)", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\quad");
        joined.ShouldContain("(Not an integer)");
    }

    [Fact]
    public void BackslashThinSpace_StrippedInMath()
    {
        // \boxed{131\,, prime} contains a LaTeX thin-space \, that the cmd
        // rule can't tokenise. Without the \<non-letter> pre-pass, the whole
        // boxed body falls back to literal.
        var lines = MarkdownRenderer.RenderLines("\\[\\boxed{131\\,, prime}\\]", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\,");
        joined.ShouldNotContain("\\boxed");
        joined.ShouldContain("131");
        joined.ShouldContain("prime");
    }

    [Fact]
    public void Dots_RenderAsEllipsis_BothProseAndMath()
    {
        // Power-series and "and so on" lines in model output use \dots
        // (and friends). Without explicit handling they fell through to
        // literal "\dots" in the rendered output.
        var prose = MarkdownRenderer.RenderLines("a + b + \\dots + z", 80, ColorMode.None);
        string.Join("", prose).ShouldContain("…");
        string.Join("", prose).ShouldNotContain("\\dots");

        var math = MarkdownRenderer.RenderLines("$1 + 2 + \\dots + n$", 80, ColorMode.None);
        string.Join("", math).ShouldContain("…");
        string.Join("", math).ShouldNotContain("\\dots");
    }

    [Fact]
    public void Ll_RendersAsUnicodeRelation_NotJuxtaposedCmd()
    {
        // The "for v \ll c" small-velocity expansion pattern. Without
        // explicit handling the grammar's whitespace-discard collapses
        // "v \ll c" → "v\llc" via juxtaposition of the cmd("\ll") atom.
        var lines = MarkdownRenderer.RenderLines("for $v \\ll c$ the expansion is", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\ll");
        joined.ShouldContain("≪"); // ≪
    }

    [Fact]
    public void BinaryRelations_HaveSurroundingSpaces()
    {
        // LALR.CC 3.1's `rel` token + E → E rel T production means \approx /
        // \leq / \neq / \ll / \in / etc. now flow through Visit(Rel) instead
        // of being juxtaposed cmd atoms. Output should contain "X ≈ Y" with
        // single spaces around the glyph — no more "X≈Y" collapse.
        foreach (var (src, sym) in new[] {
            ("$\\gamma \\approx 1$", "≈"),
            ("$a \\leq b$",          "≤"),
            ("$a \\geq b$",          "≥"),
            ("$a \\neq b$",          "≠"),
            ("$v \\ll c$",           "≪"),
            ("$a \\gg b$",           "≫"),
            ("$x \\in S$",           "∈"),
            ("$a \\equiv b$",        "≡"),
            ("$A \\to B$",           "→"),
            ("$a \\pm b$",           "±"),
        })
        {
            var joined = string.Join("", MarkdownRenderer.RenderLines(src, 80, ColorMode.None));
            joined.ShouldContain($" {sym} ", customMessage: $"expected ' {sym} ' with surrounding spaces in: {joined}");
        }
    }

    [Fact]
    public void MathRegion_LeavesCommandsAlone()
    {
        // Inside $…$ we must NOT prose-substitute \sum — the math renderer
        // needs the original token to recognise it as a big operator and
        // fold scripts as limits above/below.
        var lines = MarkdownRenderer.RenderLines("$\\sum_{i=1}^{n} i$", 80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldContain("∑"); // sum glyph
    }

    [Fact]
    public void TextBody_ResolvesExplicitSpaceMacro()
    {
        // The DeepSeek "is 131 prime" final-answer pattern:
        //   \[\boxed{\text{Yes,\ 131\ is\ a\ prime\ number}}\]
        // `\ ` is LaTeX's explicit control-space macro — must render as a
        // regular space inside the \text{} body, not survive as literal "\ ".
        var lines = MarkdownRenderer.RenderLines(
            "\\[\\boxed{\\text{Yes,\\ 131\\ is\\ a\\ prime\\ number}}\\]",
            80, ColorMode.None);
        var joined = string.Join("", lines);
        joined.ShouldNotContain("\\ ");
        joined.ShouldNotContain("\\,");
        joined.ShouldContain("Yes, 131 is a prime number");
    }

    [Fact]
    public void BeginArray_RendersAsMultilineTextBlock()
    {
        // Real DeepSeek output captured via /raw: list of continents inside
        // a 2-column array, the whole thing wrapped in \boxed{}. The math
        // grammar can't parse \begin{}/\end{} — the env must be expanded as
        // a multi-line text block (rows preserved, \text{} bodies resolved).
        // \[ and \] on their own lines so Markdig sees $$ as block math.
        var md =
            "\\[\n" +
            "\\boxed{\n" +
            "\\begin{array}{ll}\n" +
            "1. & \\text{Asia} \\\\\n" +
            "2. & \\text{Africa} \\\\\n" +
            "3. & \\text{Europe} \\\\\n" +
            "\\end{array}\n" +
            "}\n" +
            "\\]\n";
        var lines = MarkdownRenderer.RenderLines(md, 80, ColorMode.None);
        var joined = string.Join("\n", lines);
        joined.ShouldNotContain("\\begin");
        joined.ShouldNotContain("\\end");
        joined.ShouldNotContain("\\text");
        joined.ShouldNotContain("&");
        joined.ShouldContain("Asia");
        joined.ShouldContain("Africa");
        joined.ShouldContain("Europe");
        // Each numbered row should land on its own output line, not be glued
        // together by the math renderer's whitespace-skip.
        lines.Count(l => l.Contains("Asia") || l.Contains("Africa") || l.Contains("Europe"))
            .ShouldBe(3);
    }
}
