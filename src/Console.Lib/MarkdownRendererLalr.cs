using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DIR.Lib;
using DIR.Lib.MathLayout;
using DIR.Lib.Markdown;
using SharpAstro.Codecs;

namespace Console.Lib;

/// <summary>
/// LALR.CC-driven rendering path. <see cref="MarkdownRenderer.RenderLines(string, int, ColorMode, MarkdownTheme, BoxRenderMode?, string, MarkdownImageOptions, Func{string, string})"/>
/// dispatches here unconditionally: the method parses the source via
/// <see cref="MarkdownBlockVisitor"/> (from <c>DIR.Lib.Markdown</c>) and walks
/// the resulting <see cref="MdBlock"/> / <see cref="MdInline"/> tree, emitting
/// VT-styled lines via the helpers in the partial class. The legacy Markdig
/// path was retired (Phase F cleanup) and the parser layer relocated to
/// <c>DIR.Lib.Markdown</c> in v2.14.0 — this file is now the renderer
/// implementation, not a parallel experiment.
/// </summary>
public static partial class MarkdownRenderer
{
    /// <summary>Renders Markdown via the LALR.CC inline + block
    /// grammars. Same signature as <see cref="RenderLines(string, int, ColorMode, MarkdownTheme, BoxRenderMode?, string, MarkdownImageOptions, Func{string, string})"/>; output
    /// should match byte-for-byte for the cases both paths cover.</summary>
    public static List<string> RenderLinesLalr(string markdown, int width,
        ColorMode colorMode = ColorMode.TrueColor, MarkdownTheme? theme = null,
        BoxRenderMode? mathMode = null, string? mathFontPath = null,
        MarkdownImageOptions? images = null, Func<string, string>? linkResolver = null)
        => RenderLinesCore(markdown, width, breakLongWords: false, colorMode, theme, mathMode, mathFontPath, images, linkResolver);

    private static List<string> RenderLinesCore(string markdown, int width, bool breakLongWords,
        ColorMode colorMode, MarkdownTheme? theme, BoxRenderMode? mathMode, string? mathFontPath,
        MarkdownImageOptions? images, Func<string, string>? linkResolver)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return new List<string>();
        // Every escape in the result is the renderer's: what the document holds of them is words.
        return RenderBlocks(s_blockVisitor.Parse(VtText.Words(markdown, lines: true)), width, breakLongWords, colorMode, theme,
            mathMode, mathFontPath, images, linkResolver);
    }

    /// <summary>Renders already-parsed blocks, a blank line between each two; a test can hand it a block
    /// shape the parser it is built against does not yet produce.</summary>
    internal static List<string> RenderBlocks(IReadOnlyList<MdBlock> blocks, int width, bool breakLongWords,
        ColorMode colorMode, MarkdownTheme? theme = null, BoxRenderMode? mathMode = null, string? mathFontPath = null,
        MarkdownImageOptions? images = null, Func<string, string>? linkResolver = null)
    {
        theme ??= MarkdownTheme.Default;
        var result = new List<string>();
        var first = true;

        foreach (var block in blocks)
        {
            if (!first) result.Add(string.Empty);
            RenderMdBlock(block, width, breakLongWords, colorMode, theme, result, mathMode, mathFontPath, images, linkResolver);
            first = false;
        }

        return result;
    }

    private static readonly MarkdownBlockVisitor s_blockVisitor = new();

    // ── Block dispatch ────────────────────────────────────────────────

    private static void RenderMdBlock(MdBlock block, int width, bool breakLongWords, ColorMode colorMode,
        MarkdownTheme theme, List<string> result,
        BoxRenderMode? mathMode, string? mathFontPath, MarkdownImageOptions? images,
        Func<string, string>? linkResolver)
    {
        switch (block)
        {
            case MdHeading h:
                RenderMdHeading(h, width, breakLongWords, colorMode, theme, result, linkResolver);
                break;
            case MdThematicBreak:
                result.Add($"{Resolve(theme.Dim, colorMode)}{new string('─', width)}{Rst(colorMode)}");
                break;
            case MdParagraph p:
                {
                    // A paragraph that is just one image (its own line) rasters
                    // as a block — mirroring display math. If raster is off or
                    // fails, we fall through to the inline walker, which emits
                    // the image's alt text via its MdImage case. ColorMode.None
                    // promises no escape sequences and a raster is nothing but
                    // them, so it always takes the alt text.
                    if (images is not null && colorMode != ColorMode.None
                        && TrySingleImage(p.Content) is { } soleImage
                        && TryRenderImage(soleImage, width, images, result))
                    {
                        break;
                    }
                    if (TryRenderSplitAtDisplayMath(p.Content, width, breakLongWords, colorMode, theme, result,
                            mathMode, mathFontPath, images?.CellPixelWidth ?? FallbackCellPixelWidth, linkResolver,
                            firstPrefix: string.Empty, continuationIndent: string.Empty))
                    {
                        break;
                    }
                    var sb = new StringBuilder();
                    RenderMdInlines(p.Content, sb, bold: false, italic: false, colorMode, theme, linkResolver);
                    result.AddRange(WordWrap(sb.ToString(), width, breakLongWords: breakLongWords));
                    break;
                }
            case MdCodeFence f:
                RenderMdCodeFence(f, width, colorMode, theme, result);
                break;
            case MdMathBlock m:
                RenderMdMathBlock(m, width, breakLongWords, colorMode, theme, result, mathMode, mathFontPath,
                    images?.CellPixelWidth ?? FallbackCellPixelWidth);
                break;
            case MdList l:
                RenderMdList(l, width, breakLongWords, colorMode, theme, result, mathMode, mathFontPath, images, linkResolver, nestLevel: 0);
                break;
            case MdTable t:
                RenderMdTable(t, width, colorMode, theme, result, linkResolver);
                break;
        }
    }

    private static void RenderMdHeading(MdHeading h, int width, bool breakLongWords, ColorMode colorMode,
        MarkdownTheme theme, List<string> result, Func<string, string>? linkResolver)
    {
        var color = h.Level switch
        {
            1 => Resolve(theme.Heading1, colorMode),
            2 => Resolve(theme.Heading2, colorMode),
            _ => Resolve(theme.Heading3, colorMode),
        };
        var sb = new StringBuilder();
        // The heading's own pen (bold + colour) is restated after every reset an inline writes, so the
        // text after a link, code or math keeps the heading style.
        RenderMdInlines(h.Content, sb, bold: false, italic: false, colorMode, theme, linkResolver,
            pen: $"{BoldAttr(colorMode)}{color}");
        var text = $"{BoldAttr(colorMode)}{color}{sb}{Rst(colorMode)}";
        result.AddRange(WordWrap(text, width, breakLongWords: breakLongWords));
    }

    private static void RenderMdCodeFence(MdCodeFence f, int width, ColorMode colorMode,
        MarkdownTheme theme, List<string> result)
    {
        var codeColor = Resolve(theme.Code, colorMode);
        var dimColor = Resolve(theme.Dim, colorMode);
        var rst = Rst(colorMode);
        var lang = f.Lang ?? string.Empty;
        if (!string.IsNullOrEmpty(lang))
        {
            var prefix = "── ";
            var tag = $" {lang} ";
            var fillLen = System.Math.Max(0, width - prefix.Length - tag.Length);
            result.Add($"{dimColor}{prefix}{tag}{new string('─', fillLen)}{rst}");
        }
        else
        {
            result.Add($"{dimColor}{new string('─', width)}{rst}");
        }
        foreach (var line in f.Lines)
            result.Add($"  {codeColor}{line}{rst}");
        result.Add($"{dimColor}{new string('─', width)}{rst}");
    }

    /// <summary>
    /// The cell width a Sixel math raster is sized against when the host gave no
    /// <see cref="MarkdownImageOptions"/> to take it from. It is that record's own default, so
    /// math and images agree on it.
    /// </summary>
    private const int FallbackCellPixelWidth = 10;

    private static void RenderMdMathBlock(MdMathBlock m, int width, bool breakLongWords, ColorMode colorMode,
        MarkdownTheme theme, List<string> result,
        BoxRenderMode? mathMode, string? mathFontPath, int cellPixelWidth)
    {
        // Pixel-mode rendering tries the BoxRenderer path; if it can't
        // build (no math font, no LaTeX parser support, etc.) we fall
        // through to the Unicode rendering already on m.Unicode. Nor does
        // it try under ColorMode.None: every raster encoding is escape
        // sequences, which that mode promises not to emit.
        if (mathMode is { } mode && colorMode != ColorMode.None
            && TryRenderMathBox(m.Source, mode, mathFontPath, width, cellPixelWidth, result))
            return;

        // The Unicode form centred as the raster is, where a line fits; one that does not is wrapped at
        // the two-column indent it always had.
        var mathColor = Resolve(theme.Math, colorMode);
        var rst = Rst(colorMode);
        foreach (var line in (m.Unicode ?? string.Empty).Split('\n'))
        {
            var lineWidth = VisibleLength(line);
            var lead = width > 0 && lineWidth + 2 <= width ? new string(' ', Math.Max(2, (width - lineWidth) / 2)) : "  ";
            result.AddRange(WordWrap($"{lead}{mathColor}{line}{rst}", width, "  ", breakLongWords));
        }
    }

    /// <summary>
    /// Sets display math written inside a paragraph (<c>$$..$$</c> or <c>\[..\]</c>, which DIR.Lib marks
    /// <see cref="MdMathInline.IsDisplay"/>) as a block of its own: the paragraph splits into text, raster,
    /// text at each such span, wherever it sits, as Pandoc's <c>tex_math_dollars</c> does. A span alone
    /// in its paragraph therefore rasters exactly as the fenced form does.
    /// <para>
    /// Only a span directly in the paragraph splits it; one inside emphasis or a link stays inline. So
    /// does one that does not raster (no raster mode, <see cref="ColorMode.None"/>, or a formula the box
    /// path turns away): it stays in its text segment as the Unicode rendering it always had. False,
    /// having added nothing, when no span rastered, and the caller renders the paragraph as before.
    /// Headings and table cells never come here, since a raster cannot sit in one row.
    /// </para>
    /// </summary>
    /// <param name="firstPrefix">What leads the paragraph's first line (a list item's marker), or empty.</param>
    /// <param name="continuationIndent">What leads every later text line, as it does for a wrapped one.</param>
    private static bool TryRenderSplitAtDisplayMath(IReadOnlyList<MdInline> content, int width, bool breakLongWords,
        ColorMode colorMode, MarkdownTheme theme, List<string> result, BoxRenderMode? mathMode, string? mathFontPath,
        int cellPixelWidth, Func<string, string>? linkResolver, string firstPrefix, string continuationIndent)
    {
        if (mathMode is not { } mode || colorMode == ColorMode.None) return false;
        if (!content.Any(i => i is MdMathInline { IsDisplay: true })) return false;

        var lines = new List<string>();
        var segment = new List<MdInline>();
        var rastered = false;

        foreach (var inline in content)
        {
            if (inline is MdMathInline { IsDisplay: true } math)
            {
                var raster = new List<string>();
                if (TryRenderMathBox(math.Source, mode, mathFontPath, width, cellPixelWidth, raster, indent: VisibleLength(continuationIndent)))
                {
                    AddSegment();
                    if (lines.Count == 0 && firstPrefix.Trim().Length > 0)
                        lines.Add(firstPrefix.TrimEnd()); // a list item's marker, which a raster cannot follow on its row
                    lines.AddRange(raster);
                    rastered = true;
                    continue;
                }
            }
            segment.Add(inline);
        }
        if (!rastered) return false;

        AddSegment();
        result.AddRange(lines);
        return true;

        // The text between two rasters, without the spaces and line breaks that only separated it from them.
        // A segment with nothing else in it adds no line at all.
        void AddSegment()
        {
            var trimmed = TrimSeparators(segment);
            segment.Clear();
            if (trimmed.Count == 0) return;

            var sb = new StringBuilder();
            RenderMdInlines(trimmed, sb, bold: false, italic: false, colorMode, theme, linkResolver);
            var prefix = lines.Count == 0 ? firstPrefix : continuationIndent;
            lines.AddRange(WordWrap($"{prefix}{sb}", width, continuationIndent, breakLongWords));
        }
    }

    /// <summary>
    /// <paramref name="segment"/> without its leading and trailing line breaks and whitespace, the edge
    /// literals trimmed. Empty when nothing else is in it.
    /// </summary>
    private static List<MdInline> TrimSeparators(List<MdInline> segment)
    {
        static bool IsSeparator(MdInline inline)
            => inline is MdLineBreak || (inline is MdLiteral lit && string.IsNullOrWhiteSpace(lit.Text));

        var start = 0;
        var end = segment.Count;
        while (start < end && IsSeparator(segment[start])) start++;
        while (end > start && IsSeparator(segment[end - 1])) end--;

        var trimmed = segment.GetRange(start, end - start);
        if (trimmed.Count > 0 && trimmed[0] is MdLiteral first)
            trimmed[0] = first with { Text = first.Text.TrimStart() };
        if (trimmed.Count > 0 && trimmed[^1] is MdLiteral last)
            trimmed[^1] = last with { Text = last.Text.TrimEnd() };
        return trimmed;
    }

    private static void RenderMdList(MdList list, int width, bool breakLongWords, ColorMode colorMode,
        MarkdownTheme theme, List<string> result,
        BoxRenderMode? mathMode, string? mathFontPath, MarkdownImageOptions? images,
        Func<string, string>? linkResolver, int nestLevel)
    {
        var bulletColor = Resolve(theme.Bullet, colorMode);
        var dimColor = Resolve(theme.Dim, colorMode);
        var rst = Rst(colorMode);
        var indent = new string(' ', 2 + nestLevel * 2);
        var contIndent = new string(' ', indent.Length + 3);
        var itemNum = list.OrderedStart;

        foreach (var item in list.Items)
        {
            var bulletChar = nestLevel switch { 0 => "•", 1 => "◦", _ => "▪" };
            var marker = list.Ordered
                ? $"{dimColor}{itemNum}.{rst}"
                : $"{bulletColor}{bulletChar}{rst}";
            itemNum++;

            // First block of the list item — usually a paragraph.
            // Subsequent blocks (nested lists, math blocks, fences,
            // additional paragraphs) get indented under the same item.
            // An item with no block, or whose first is not a paragraph (a
            // heading, a fence, a nested list), keeps its marker on a line of
            // its own: the marker was printed only ahead of a paragraph.
            if (item.Body.Count == 0 || item.Body[0] is not MdParagraph)
                result.Add($"{indent}{marker}");
            bool firstBlock = true;
            foreach (var body in item.Body)
            {
                if (body is MdParagraph para)
                {
                    var prefix = firstBlock ? $"{indent}{marker} " : contIndent;
                    if (!TryRenderSplitAtDisplayMath(para.Content, width, breakLongWords, colorMode, theme, result,
                            mathMode, mathFontPath, images?.CellPixelWidth ?? FallbackCellPixelWidth, linkResolver,
                            prefix, contIndent))
                    {
                        var sb = new StringBuilder();
                        RenderMdInlines(para.Content, sb, bold: false, italic: false, colorMode, theme, linkResolver);
                        var wrapped = WordWrap($"{prefix}{sb}", width, contIndent, breakLongWords);
                        result.AddRange(wrapped);
                    }
                }
                else if (body is MdList nestedList)
                {
                    RenderMdList(nestedList, width, breakLongWords, colorMode, theme, result, mathMode, mathFontPath, images, linkResolver, nestLevel + 1);
                }
                else
                {
                    // Math block, code fence, etc. — render via the main
                    // block dispatcher; the indentation isn't preserved
                    // perfectly here (the existing Markdig path has the
                    // same approximation) but the content surfaces.
                    RenderMdBlock(body, width, breakLongWords, colorMode, theme, result, mathMode, mathFontPath, images, linkResolver);
                }
                firstBlock = false;
            }
        }
    }

    /// <summary>
    /// Flattens the table's inline runs to styled strings and hands the geometry to
    /// <see cref="TextTable"/>. Everything Markdown-specific stays here (inline formatting, the bold
    /// header, the theme's dim border colour, the alignment enum); the borders, junctions, column widths
    /// and padding are the shared renderer's job.
    /// <para>
    /// Header cells are bolded <i>before</i> measuring, which is safe because the width function ignores
    /// SGR -- so a bold header still sizes its column by the text a reader sees.
    /// </para>
    /// <para>
    /// The table is held to <paramref name="width"/> like every other block. It once was not, and a
    /// table with one long prose cell came out wider than the terminal, which then wrapped every line of
    /// it, borders included.
    /// </para>
    /// </summary>
    private static void RenderMdTable(MdTable t, int width, ColorMode colorMode,
        MarkdownTheme theme, List<string> result, Func<string, string>? linkResolver = null)
    {
        var rst = Rst(colorMode);
        var bold = BoldAttr(colorMode);

        var headers = new string[t.Headers.Count];
        for (var c = 0; c < headers.Length; c++)
        {
            headers[c] = $"{bold}{FormatInlinesToString(t.Headers[c], colorMode, theme, linkResolver, pen: bold)}{rst}";
        }

        var rows = new List<IReadOnlyList<string>>(t.Rows.Count);
        foreach (var row in t.Rows)
        {
            var cells = new string[row.Count];
            for (var c = 0; c < cells.Length; c++)
            {
                cells[c] = FormatInlinesToString(row[c], colorMode, theme, linkResolver);
            }
            rows.Add(cells);
        }

        var alignments = new CellAlignment[t.Alignments.Count];
        for (var c = 0; c < alignments.Length; c++)
        {
            alignments[c] = t.Alignments[c] switch
            {
                MdTableAlignment.Right => CellAlignment.Right,
                MdTableAlignment.Center => CellAlignment.Center,
                _ => CellAlignment.Left,
            };
        }

        TextTable.Render(headers, rows, alignments, result, width,
            BorderStyle.Light, Resolve(theme.Dim, colorMode), rst, VisibleLength);
    }

    private static string FormatInlinesToString(IReadOnlyList<MdInline> inlines, ColorMode colorMode,
        MarkdownTheme theme, Func<string, string>? linkResolver = null, string pen = "")
    {
        var sb = new StringBuilder();
        RenderMdInlines(inlines, sb, bold: false, italic: false, colorMode, theme, linkResolver, pen);
        return sb.ToString();
    }

    // ── Inline dispatch ───────────────────────────────────────────────

    private static void RenderMdInlines(IReadOnlyList<MdInline> inlines, StringBuilder sb,
        bool bold, bool italic, ColorMode colorMode, MarkdownTheme theme,
        Func<string, string>? linkResolver = null, string pen = "")
    {
        // `pen` is the SGR the span being rendered is drawn in (empty by default). Every full reset
        // written below is followed by it, so what comes after a link, code or math keeps the style of
        // what came before; emphasis' bold/italic go after it.
        var rst = Rst(colorMode);
        var boldAttr = BoldAttr(colorMode);
        var italicAttr = ItalicAttr(colorMode);

        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case MdLiteral lit:
                    sb.Append(lit.Text);
                    break;

                case MdEmphasis em:
                    {
                        // Use selective SGR unset codes (22 = no-bold,
                        // 23 = no-italic) instead of a full reset.
                        // A reset (\e[0m) would also clear underline /
                        // foreground colour set by an outer span (most
                        // commonly an MdLink wrapping `**bold link**` —
                        // the link's underline gets killed otherwise).
                        var newBold = bold || em.Level >= 2;
                        var newItalic = italic || em.Level == 1 || em.Level >= 3;
                        if (newBold && !bold) sb.Append(boldAttr);
                        if (newItalic && !italic) sb.Append(italicAttr);
                        RenderMdInlines(em.Content, sb, newBold, newItalic, colorMode, theme, linkResolver, pen);
                        if (newBold && !bold) sb.Append(NoBoldAttr(colorMode));
                        if (newItalic && !italic) sb.Append(NoItalicAttr(colorMode));
                        break;
                    }

                case MdLink link:
                    {
                        var linkColor = Resolve(theme.Link, colorMode);
                        var dimColor = Resolve(theme.Dim, colorMode);
                        // OSC 8 hyperlink wrap — turns the label into a
                        // clickable target on supporting terminals
                        // (Windows Terminal, iTerm2, WezTerm, kitty,
                        // mintty, VS Code, GNOME). Non-supporting
                        // terminals discard the OSC silently. For a
                        // [text](url) link the `(url)` text after the
                        // label stays so the URL is visible to readers +
                        // copy-pasteable from terminals that don't render
                        // the hyperlink; a bare address (IsAutolink) is its
                        // own label, so it gets no `(url)`.
                        //
                        // The OSC 8 *target* runs through linkResolver (host-supplied,
                        // e.g. mdcat resolving a relative href against the document's
                        // directory into a file:// URI) since a bare relative href is
                        // not a valid absolute URI and terminals reject it as a
                        // clickable target ("invalid link" in Windows Terminal). The
                        // visible `(url)` text below always shows the original href.
                        var resolvedUrl = !string.IsNullOrEmpty(link.Url) && linkResolver is not null
                            ? linkResolver(link.Url)
                            : link.Url;
                        var (hOpen, hClose) = Hyperlink(resolvedUrl, colorMode);
                        sb.Append(hOpen);
                        sb.Append($"{UnderlineAttr(colorMode)}{linkColor}");
                        RenderMdInlines(link.Text, sb, bold: false, italic: false, colorMode, theme, linkResolver);
                        sb.Append(rst);
                        sb.Append(hClose);
                        // A bare address (http://, https://, www.) is a link whose label IS the address,
                        // so a " (url)" after it would read the address twice. [text](url) keeps it.
                        if (!link.IsAutolink && !string.IsNullOrEmpty(link.Url))
                            sb.Append($"{dimColor} ({link.Url}){rst}");
                        sb.Append(pen);
                        if (bold) sb.Append(boldAttr);
                        if (italic) sb.Append(italicAttr);
                        break;
                    }

                case MdImage image:
                    {
                        // Inline (mid-text) images and the no-raster fallback
                        // render the alt text. An empty alt shows the source
                        // filename, dimmed, so the image isn't silently blank.
                        var altSb = new StringBuilder();
                        RenderMdInlines(image.Alt, altSb, bold, italic, colorMode, theme, linkResolver, pen);
                        if (VisibleLength(altSb.ToString()) == 0)
                        {
                            var dimColor = Resolve(theme.Dim, colorMode);
                            sb.Append(rst).Append(dimColor).Append(ImageName(image.Url)).Append(rst);
                            sb.Append(pen);
                            if (bold) sb.Append(boldAttr);
                            if (italic) sb.Append(italicAttr);
                        }
                        else
                        {
                            sb.Append(altSb);
                        }
                        break;
                    }

                case MdColor color:
                    {
                        if (MarkdownTheme.TryParseColor(color.Color, out var rgba))
                        {
                            var fg = Resolve(rgba, colorMode);
                            sb.Append(rst).Append(fg);
                            // Its own colour is the pen of its content, so text after a link in it stays red.
                            RenderMdInlines(color.Text, sb, bold: false, italic: false, colorMode, theme, linkResolver, pen: fg);
                            sb.Append(rst);
                            sb.Append(pen);
                            if (bold) sb.Append(boldAttr);
                            if (italic) sb.Append(italicAttr);
                        }
                        else
                        {
                            // Unknown colour name — fall through to literal `[text]{name}`.
                            sb.Append('[');
                            RenderMdInlines(color.Text, sb, bold, italic, colorMode, theme, linkResolver, pen);
                            sb.Append(']').Append('{').Append(color.Color).Append('}');
                        }
                        break;
                    }

                case MdLineBreak br:
                    sb.Append(br.Hard ? '\n' : ' ');
                    break;

                case MdCodeInline code:
                    {
                        var codeColor = Resolve(theme.Code, colorMode);
                        sb.Append(rst).Append(codeColor).Append(code.Content).Append(rst);
                        sb.Append(pen);
                        if (bold) sb.Append(boldAttr);
                        if (italic) sb.Append(italicAttr);
                        break;
                    }

                case MdMathInline math:
                    {
                        var mathColor = Resolve(theme.Math, colorMode);
                        sb.Append(rst).Append(mathColor).Append(math.Unicode).Append(rst);
                        sb.Append(pen);
                        if (bold) sb.Append(boldAttr);
                        if (italic) sb.Append(italicAttr);
                        break;
                    }
            }
        }
    }

    // ── Image rasterization ───────────────────────────────────────────

    /// <summary>
    /// Returns the single image in <paramref name="content"/> when it holds
    /// exactly one (ignoring whitespace-only literals and line breaks), else
    /// null. This is the "image alone on its own line" test that promotes an
    /// image to a rasterized block.
    /// </summary>
    private static MdImage? TrySingleImage(IReadOnlyList<MdInline> content)
    {
        MdImage? found = null;
        foreach (var inline in content)
        {
            if (inline is MdImage img)
            {
                if (found is not null) return null; // more than one image
                found = img;
            }
            else if (inline is MdLineBreak)
            {
                // ignore breaks around the image
            }
            else if (inline is MdLiteral lit && string.IsNullOrWhiteSpace(lit.Text))
            {
                // ignore surrounding whitespace
            }
            else
            {
                return null; // any other content → not image-only
            }
        }
        return found;
    }

    /// <summary>
    /// Resolves, decodes, scales and rasterizes <paramref name="img"/>, appending
    /// the encoded rows to <paramref name="result"/>. Returns false (leaving
    /// <paramref name="result"/> untouched) when the source can't be resolved or
    /// decoded, so the caller can fall back to alt text. Never throws.
    /// </summary>
    private static bool TryRenderImage(MdImage img, int width, MarkdownImageOptions images, List<string> result)
    {
        byte[]? bytes;
        try { bytes = images.Resolver(img.Url); }
        catch { bytes = null; }
        if (bytes is null || bytes.Length == 0) return false;

        try
        {
            // Sniff PNG/JPEG by magic bytes and decode to RGBA via the SharpAstro.Codecs
            // facade; unsupported formats fall back to alt-text. Decode straight into a
            // destination sized from the header (zero-copy - no intermediate RGBA buffer).
            if (!ImageCodecs.TryReadInfo(bytes, out var info))
                return false;
            var srcW = info.Width;
            var srcH = info.Height;
            var rgba = new byte[srcW * srcH * 4];
            if (!ImageCodecs.TryDecodeIntoRgba8(bytes, rgba))
                return false;

            // Bound the image to `width` columns and `MaxRows` rows, converting
            // each to a pixel budget for the chosen encoding (HalfBlock packs
            // 1×2 px/cell, Sextant 2×3, Sixel a full cell). Aspect preserved;
            // never upscale.
            var (maxPxW, maxPxH) = images.Mode switch
            {
                BoxRenderMode.Sixel     => (width * images.CellPixelWidth, images.MaxRows * images.CellPixelHeight),
                BoxRenderMode.Sextant   => (width * 2, images.MaxRows * 3),
                BoxRenderMode.HalfBlock => (width, images.MaxRows * 2),
                _                       => (width, images.MaxRows * 2),
            };
            var (dstW, dstH) = FitWithin(srcW, srcH, Math.Max(1, maxPxW), Math.Max(1, maxPxH));
            if (dstW != srcW || dstH != srcH)
                rgba = Downscale(rgba, srcW, srcH, dstW, dstH);

            if (images.Mode == BoxRenderMode.Sixel)
            {
                // One entry for each row of cells, as the other two encodings give, and in far more than 255 colours.
                result.AddRange(SixelStrips.Encode(rgba, dstW, dstH, Math.Max(1, images.CellPixelHeight)));
                return true;
            }

            using var sw = new StringWriter();
            BoxRenderer.EncodeImage(rgba, dstW, dstH, images.Mode, sw);

            // StringWriter.WriteLine emits the platform newline (\r\n on
            // Windows), so trim the stray \r each split line would otherwise
            // keep: it inflates visible width.
            var any = false;
            foreach (var raw in sw.ToString().Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length > 0) { result.Add(line); any = true; }
            }
            return any;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Largest (w,h) ≤ (maxW,maxH) keeping the source aspect ratio; only shrinks.</summary>
    private static (int w, int h) FitWithin(int srcW, int srcH, int maxW, int maxH)
    {
        if (srcW <= maxW && srcH <= maxH) return (srcW, srcH);
        var scale = Math.Min((double)maxW / srcW, (double)maxH / srcH);
        return (Math.Max(1, (int)(srcW * scale)), Math.Max(1, (int)(srcH * scale)));
    }

    /// <summary>
    /// Area-average box downscale of an RGBA buffer. Each destination pixel is
    /// the mean of the source pixels it covers, so every source pixel is read
    /// exactly once (O(srcW·srcH)). Downscale only — callers never enlarge.
    /// </summary>
    private static byte[] Downscale(byte[] src, int srcW, int srcH, int dstW, int dstH)
    {
        var dst = new byte[dstW * dstH * 4];
        for (var dy = 0; dy < dstH; dy++)
        {
            var sy0 = dy * srcH / dstH;
            var sy1 = Math.Max(sy0 + 1, (dy + 1) * srcH / dstH);
            for (var dx = 0; dx < dstW; dx++)
            {
                var sx0 = dx * srcW / dstW;
                var sx1 = Math.Max(sx0 + 1, (dx + 1) * srcW / dstW);
                long r = 0, g = 0, b = 0, a = 0, n = 0;
                for (var sy = sy0; sy < sy1; sy++)
                {
                    var rowBase = sy * srcW;
                    for (var sx = sx0; sx < sx1; sx++)
                    {
                        var si = (rowBase + sx) * 4;
                        r += src[si]; g += src[si + 1]; b += src[si + 2]; a += src[si + 3];
                        n++;
                    }
                }
                var di = (dy * dstW + dx) * 4;
                dst[di]     = (byte)(r / n);
                dst[di + 1] = (byte)(g / n);
                dst[di + 2] = (byte)(b / n);
                dst[di + 3] = (byte)(a / n);
            }
        }
        return dst;
    }

    /// <summary>Last path segment of an image source, for the empty-alt fallback.</summary>
    private static string ImageName(string url)
    {
        if (string.IsNullOrEmpty(url)) return "image";
        var slash = url.LastIndexOfAny(['/', '\\']);
        var name = slash >= 0 ? url[(slash + 1)..] : url;
        return string.IsNullOrEmpty(name) ? url : name;
    }
}
