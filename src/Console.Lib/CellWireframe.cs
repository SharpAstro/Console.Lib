using System.Collections.Immutable;
using DIR.Lib;

namespace Console.Lib;

/// <summary>
/// Wireframe checks for a cell frame: <see cref="Record(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, Action{Layout.Content.Fill, Rect{int}}, bool)"/> paints an arranged tree and records what the
/// painter put where, in cells, and <see cref="Check"/> judges the recording with DIR.Lib's own
/// <see cref="Wireframe.Check"/>, so text over text, text half over a control and a cut label with no
/// ellipsis fail on a cell surface exactly as on a pixel one. No rule is copied here.
/// </summary>
/// <remarks>
/// Recording happens at the paint call and not from the viewport's escape stream, because the stream only
/// holds the text AFTER it was trimmed: the untrimmed extent is what makes a cut visible. A text run is
/// recorded with <c>Text</c> as painted (so an ellipsis is seen), <c>Ink</c> as the full untrimmed run and
/// <c>Visible</c> as the part the painter actually wrote. One row is one unit tall (<c>FontSize</c> 1).
/// </remarks>
public static class CellWireframe
{
    /// <summary>A fill less opaque than this is a wash over what is under it, not a cover (as in DIR.Lib's renderer).</summary>
    private const byte OpaqueFrom = 0xC0;

    /// <summary>Paints <paramref name="arranged"/> to <paramref name="viewport"/> as <see cref="CellLayout.Paint(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, Action{Layout.Content.Fill, Rect{int}})"/> does, and returns what it recorded.</summary>
    // The older of the two overloads wins a bare null third argument, as it did before the buffer overload existed
    // (5.19): without the priority, Record(viewport, arranged, null) is ambiguous between a null drawFill and a null
    // buffer (CS0121), and both mean the same call.
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static WireframeFrame Record(ITerminalViewport viewport, ImmutableArray<Layout.ArrangedNode<int>> arranged,
        Action<Layout.Content.Fill, Rect<int>>? drawFill = null, bool reverse = false)
        => Record(viewport, arranged, buffer: null, drawFill, reverse);

    /// <summary>
    /// Like the overload without a buffer, and observes <paramref name="buffer"/> for the paint. Without it, writes a hosted
    /// widget makes from <c>drawFill</c> are not seen and <see cref="CellWireframeRules.NothingRecorded"/> has nothing to count,
    /// so a caller that hosts widgets must pass the buffer its viewport writes to.
    /// </summary>
    public static WireframeFrame Record(ITerminalViewport viewport, ImmutableArray<Layout.ArrangedNode<int>> arranged,
        CellBuffer? buffer,
        Action<Layout.Content.Fill, Rect<int>>? drawFill = null, bool reverse = false)
    {
        var recorder = new Recorder(viewport.Size);
        Paint(viewport, arranged, drawFill, reverse, recorder, buffer);
        return recorder.Frame;
    }

    /// <summary>
    /// Paints with the recorder, and with <paramref name="buffer"/> (when given) observed for the whole paint, so a
    /// hosted widget writing from <c>drawFill</c> through its own viewport is recorded at the write. The observer is
    /// detached on the way out, also on a throw.
    /// </summary>
    private static void Paint(ITerminalViewport viewport, ImmutableArray<Layout.ArrangedNode<int>> arranged,
        Action<Layout.Content.Fill, Rect<int>>? drawFill, bool reverse, Recorder recorder, CellBuffer? buffer)
    {
        if (buffer is null)
        {
            CellLayout.Paint(viewport, arranged, drawFill, reverse, null, recorder);
            return;
        }

        var previous = buffer.WriteObserver;
        buffer.WriteObserver = recorder.Written;
        try
        {
            // Writes made from the host's callback are the ones no recorder call in Paint accounts for.
            Action<Layout.Content.Fill, Rect<int>>? hosted = drawFill is null ? null : (fill, rect) =>
            {
                recorder.Hosted = true;
                try { drawFill(fill, rect); }
                finally { recorder.Hosted = false; }
            };
            CellLayout.Paint(viewport, arranged, hosted, reverse, null, recorder);
        }
        finally
        {
            buffer.WriteObserver = previous;
        }
    }

    /// <summary>
    /// <see cref="Wireframe.Check"/> over a cell frame. The tolerance is owned here, in cells, and is 0 unless
    /// <paramref name="tolerance"/> says otherwise (a cell is the smallest thing there is, so sharing one is
    /// sharing everything); whatever <see cref="WireframeOptions.Tolerance"/> the caller's options carry is
    /// ignored, so an options object that only sets <c>IgnoreText</c> cannot bring DIR.Lib's 1.5 back.
    /// </summary>
    public static ImmutableArray<WireframeFinding> Check(WireframeFrame frame, WireframeOptions? options = null, float tolerance = 0f)
        => Wireframe.Check(frame, (options ?? new WireframeOptions()) with { Tolerance = tolerance });

    /// <summary>Like <see cref="Record(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, Action{Layout.Content.Fill, Rect{int}}, bool)"/>, but keeps the cell facts the cell rules need.</summary>
    // The older of the two overloads wins a bare null third argument, as it did before the buffer overload existed
    // (5.19): without the priority, Record(viewport, arranged, null) is ambiguous between a null drawFill and a null
    // buffer (CS0121), and both mean the same call.
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static CellWireframeFrame RecordCells(ITerminalViewport viewport, ImmutableArray<Layout.ArrangedNode<int>> arranged,
        Action<Layout.Content.Fill, Rect<int>>? drawFill = null, bool reverse = false)
        => RecordCells(viewport, arranged, buffer: null, drawFill, reverse);

    /// <summary>Like <see cref="RecordCells(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, Action{Layout.Content.Fill, Rect{int}}, bool)"/>, observing <paramref name="buffer"/> (see <see cref="Record(ITerminalViewport, ImmutableArray{Layout.ArrangedNode{int}}, CellBuffer, Action{Layout.Content.Fill, Rect{int}}, bool)"/>).</summary>
    public static CellWireframeFrame RecordCells(ITerminalViewport viewport, ImmutableArray<Layout.ArrangedNode<int>> arranged,
        CellBuffer? buffer,
        Action<Layout.Content.Fill, Rect<int>>? drawFill = null, bool reverse = false)
    {
        var recorder = new Recorder(viewport.Size);
        Paint(viewport, arranged, drawFill, reverse, recorder, buffer);
        return new CellWireframeFrame(recorder.Frame, recorder.Facts, recorder.CellsWritten);
    }

    /// <summary>DIR.Lib's rules plus the cell rules, reported side by side.</summary>
    public static CellWireframeResult CheckCells(CellWireframeFrame frame, CellWireframeOptions? options = null)
        => new(Check(frame.Frame, options?.Pixel, options?.Tolerance ?? 0f), CellRules.Judge(frame, options?.Rules ?? CellWireframeRules.All));

    /// <summary>One message for both kinds of finding.</summary>
    public static string Describe(CellWireframeResult result)
        => Wireframe.Describe(result.Findings) + string.Concat(result.CellFindings.Select(f => $"{System.Environment.NewLine}{f.Rule} at {f.Where}: {f.Message}"));

    internal sealed class Recorder((int Width, int Height) size)
    {
        private readonly List<WireframeText> _texts = [];
        private readonly List<WireframeFill> _fills = [];
        private readonly List<WireframeRegion> _regions = [];
        private readonly List<CellFact> _facts = [];
        private int _order;

        /// <summary>True while the host's drawFill callback runs.</summary>
        public bool Hosted { get; set; }

        /// <summary>Cells written to the observed buffer during the paint, by anyone.</summary>
        public int CellsWritten { get; private set; }

        /// <summary>The <see cref="CellBuffer.WriteObserver"/>: counts every run, records the hosted ones.</summary>
        public void Written(int column, int row, string run, VtStyle pen, bool reverse)
        {
            CellsWritten += run.Length;
            if (!Hosted)
            {
                return;
            }

            var rect = new Rect<int>(column, row, run.Length, 1);
            var background = reverse ? pen.Foreground : pen.Background;
            Fill(rect, background);
            if (!string.IsNullOrWhiteSpace(run))
            {
                Text(rect, run, run.Length, column, row, column);
            }
        }

        public ImmutableArray<CellFact> Facts => [.. _facts];

        public void Node(int depth, Rect<int> bounds, Rect<int> clipped, bool isText, bool ownFill, bool fillPainted, bool paintsContent = false, int paddingRows = 0, bool thinFill = false, int paddingColumns = 0, bool scrolls = false)
            => _facts.Add(new CellFact(depth, bounds, clipped, isText, ownFill, fillPainted, -1, 0, 0, paintsContent) { PaddingRows = paddingRows, ThinFill = thinFill, PaddingColumns = paddingColumns, Scrolls = scrolls });

        /// <summary>A declared border painted on the fact just recorded: part of its node, so neither text nor a fill.</summary>
        /// <param name="borderRows">How many of the border's Top/Bottom rows are visible in the clipped rect.</param>
        /// <param name="borderColumns">The columns the arrangement reserved for a declared Right border (1 pixel-authored, the rounded width cell-authored), else 0.</param>
        public void Border(int borderRows = 0, int borderColumns = 0)
            => _facts[^1] = _facts[^1] with { Bordered = true, BorderRows = borderRows, BorderColumns = borderColumns };

        /// <summary>A Box leaf's own fill, on the fact just recorded for it.</summary>
        public void BoxFill(bool painted, bool thinFill = false)
        {
            var last = _facts[^1];
            _facts[^1] = last with { OwnFill = true, FillPainted = last.FillPainted || painted, ThinFill = last.ThinFill || thinFill };
        }

        /// <summary>Where the text just recorded went, on the fact just recorded for its leaf.</summary>
        public void TextFact(int row, int textLength, int paintedLength)
            => _facts[^1] = _facts[^1] with { Row = row, TextLength = textLength, PaintedLength = paintedLength };

        public WireframeFrame Frame => new(
            new RectF32(0f, 0f, size.Width, size.Height), [.. _texts], [.. _fills], [.. _regions]);

        public void Fill(Rect<int> rect, RGBAColor32 color)
        {
            if (color.Alpha < OpaqueFrom)
            {
                return;
            }

            var cut = CutToViewport(rect);
            if (cut.Width > 0f && cut.Height > 0f)
            {
                _fills.Add(new WireframeFill(_order++, cut, color));
            }
        }

        public void Region(Rect<int> bounds, Rect<int> clipped, HitResult hit)
        {
            _regions.Add(new WireframeRegion(_order++, ToRect(bounds), CutToViewport(clipped), hit));
        }

        /// <param name="box">The leaf rect (already cut to any scroll clip).</param>
        /// <param name="painted">The string as written, after any trim.</param>
        /// <param name="untrimmedLength">The length of the whole run before the trim.</param>
        /// <param name="inkColumn">Where the whole untrimmed run would start, aligned in the box.</param>
        /// <param name="row">The row it is on.</param>
        /// <param name="paintedStart">The column <paramref name="painted"/> started at.</param>
        public void Text(Rect<int> box, string painted, int untrimmedLength, int inkColumn, int row, int paintedStart)
        {
            var ink = new RectF32(inkColumn, row, untrimmedLength, 1f);
            var written = new RectF32(paintedStart, row, painted.Length, 1f);
            _texts.Add(new WireframeText(_order++, painted, ToRect(box), ink, CutToViewport(written), 1f));
        }

        private RectF32 CutToViewport(Rect<int> r)
        {
            var x = Math.Max(0, r.X);
            var y = Math.Max(0, r.Y);
            var right = Math.Min(size.Width, r.Right);
            var bottom = Math.Min(size.Height, r.Bottom);
            return right > x && bottom > y ? new RectF32(x, y, right - x, bottom - y) : new RectF32(x, y, 0f, 0f);
        }

        private RectF32 CutToViewport(RectF32 r)
        {
            var x = MathF.Max(0f, r.X);
            var y = MathF.Max(0f, r.Y);
            var right = MathF.Min(size.Width, r.Right);
            var bottom = MathF.Min(size.Height, r.Bottom);
            return right > x && bottom > y ? new RectF32(x, y, right - x, bottom - y) : new RectF32(x, y, 0f, 0f);
        }

        private static RectF32 ToRect(Rect<int> r) => new(r.X, r.Y, r.Width, r.Height);
    }
}
