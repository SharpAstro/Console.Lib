using DIR.Lib.Diagnostics;
using System.Threading;
using System.Text;

namespace Console.Lib;

/// <summary>
/// Manages terminal lifecycle (alternate buffer, cursor, mouse tracking)
/// and provides platform-aware mouse input reading.
/// </summary>
public sealed class VirtualTerminal : IVirtualTerminal
    // Satisfied by members that already exist; declaring it is what lets the debug inspector be driven
    // against a fake screen in a test instead of only against a real console.
    , IInspectableTerminal
{
    private bool _initialized;
    private bool _noConsole;

    /// <summary>Test seam: when set, every byte on the Flush/caret path goes here instead of
    /// <see cref="System.Console.Out"/>, and <see cref="Size"/> / <see cref="ColorMode"/> never read the console.</summary>
    private readonly TextWriter? _outOverride;
    private readonly (int Width, int Height)? _fixedSize;
    private readonly ColorMode? _fixedColorMode;

    private TextWriter Out => _outOverride ?? System.Console.Out;

    /// <summary>Test seam: when set, input bytes come from this stream and "more bytes available" is answered
    /// by it (Position &lt; Length) instead of the console.</summary>
    private readonly Stream? _inputOverride;

    /// <summary>
    /// Which motion reports to ask the terminal for. <see cref="MouseTracking.AnyMotion"/> (the default)
    /// enables mode 1003 so hover works with no button held; hosts that do not want motion set
    /// <see cref="MouseTracking.ButtonMotion"/>. Read once, at <see cref="EnterAlternateScreen"/>.
    /// </summary>
    public MouseTracking MouseTracking { get; init; } = MouseTracking.AnyMotion;

    /// <summary>What <see cref="EnterAlternateScreen"/> enabled, so <see cref="DisposeAsync"/> disables only that.</summary>
    private bool _anyMotionEnabled;

    /// <summary>A parsed event held back because it ended a run of coalesced motion; returned first by the next read.</summary>
    private ConsoleInputEvent? _pending;

    public VirtualTerminal()
    {
    }

    /// <summary>Test constructor: output to <paramref name="output"/>, fixed size and colour mode, marked
    /// initialized with no probes, so a Flush is assertable as a byte stream with no console.</summary>
    internal VirtualTerminal(TextWriter output, int width, int height, ColorMode colorMode,
        bool synchronizedOutput = false)
    {
        _sync2026 = synchronizedOutput;
        _outOverride = output;
        _fixedSize = (width, height);
        _fixedColorMode = colorMode;
        _lastSize = (width, height);
        _initialized = true;
    }

    /// <summary>Test constructor with an input stream: bytes are read from <paramref name="input"/>, and
    /// <see cref="EnterAlternateScreen"/> writes its mode escapes to <paramref name="output"/> and marks the
    /// terminal in alternate screen with no console calls.</summary>
    internal VirtualTerminal(TextWriter output, int width, int height, ColorMode colorMode, Stream input)
        : this(output, width, height, colorMode)
    {
        _inputOverride = input;
    }

    /// <summary>The terminal answered DECRQM for mode 2026 (synchronized output) with "supported" (1 or 2).</summary>
    private bool _sync2026;

    /// <summary>Whether the real cursor is known to sit at <see cref="_parkedAt"/>: set once the caret is
    /// applied, cleared by any byte that could have moved it (a sink write, raw or immediate output, clear,
    /// resize). With it set, a Flush that painted nothing has no reason to re-place the cursor.</summary>
    private bool _cursorAtCaret;
    private (int Column, int Row) _parkedAt;

    /// <summary>A frame is open: the first sink write of this Flush has already started the 2026 bracket
    /// (or the fallback hide), so it is closed at the end of the Flush.</summary>
    private bool _frameOpen;

    private HashSet<TerminalCapability> _deviceCapabilities = [];
    private TerminalPalette _palette = TerminalPalette.Nominal;
    private TermCell? _cellSize;
    private bool _alternateScreen;
    private Stream? _stdIn;

    /// <summary>The pending caret request (<see cref="SetCaret"/>); null = no caret. Applied at the END of
    /// <see cref="Flush"/>, never at request time, so painting can never drag a visible cursor around.</summary>
    private (int Column, int Row, CaretStyle Style)? _caret;

    /// <summary>Whether the real cursor is currently shown BY THE CARET MACHINERY (DECTCEM ?25h emitted and
    /// not yet retracted). Deliberately not "is the cursor visible": in normal-buffer mode the cursor starts
    /// visible without us ever touching it, and this flag must not claim credit for that.</summary>
    private bool _caretShown;

    /// <summary>Last DECSCUSR shape emitted; null = never emitted (terminal still has the user's default).
    /// Doubles as the "was the caret ever used" fact <see cref="DisposeAsync"/> keys the shape restore on.</summary>
    private CaretStyle? _caretShape;
    private static readonly bool s_isInputRedirected = System.Console.IsInputRedirected;
    private static readonly bool s_isOutputRedirected = System.Console.IsOutputRedirected;
    private static readonly bool s_noColor = StreamColor.NoColorRequested;

    public bool IsInputRedirected => s_isInputRedirected || _noConsole;
    public bool IsOutputRedirected => s_isOutputRedirected || _noConsole;

    public async Task InitAsync()
    {
        if (_initialized) return;

        System.Console.InputEncoding = Encoding.UTF8;
        System.Console.OutputEncoding = Encoding.UTF8;

        // Seed terminal size before alternate screen
        try
        {
            _lastSize = (System.Console.WindowWidth, System.Console.WindowHeight);
        }
        catch (System.IO.IOException)
        {
            // Console handle is invalid (e.g. no TTY attached, or stdout redirected) — degrade
            // gracefully. CONOUT$ can often still measure the window (see ConsoleSize), and a
            // real size beats 80x24, but _noConsole stays set either way: the DA1 and cell-size
            // probes below WRITE to stdout and read the reply back, so under a redirected stdout
            // they would inject escape sequences into whatever is consuming our output and then
            // stall waiting for an answer that cannot arrive. Measuring is safe; asking is not.
            _noConsole = true;
            if (OperatingSystem.IsWindows()
                && WindowsConsoleInput.TryGetConsoleScreenBufferSize(out var seedWidth, out var seedHeight))
            {
                _lastSize = (seedWidth, seedHeight);
            }
            else
            {
                _lastSize = (80, 24);
            }
        }

        _cellSize = new TermCell(10, 20);

        if (_noConsole)
        {
            _initialized = true;
            return;
        }

        // The palette queries (OSC 10, 11 and 4) and DECRQM for mode 2026 ride in front of DA1 so the probe costs no
        // extra round trip: a terminal answers in order, what it does not know it leaves unanswered, and DA1, which
        // every terminal answers, comes last. The reply is read until DA1's own end, not to the first 'c': an OSC
        // answer such as rgb:cccc/cccc/cccc has 'c' in it as a hex digit.
        if (OperatingSystem.IsWindows())
        {
            // Classic conhost prints an escape it is not processing as text, and the queries are about 540 bytes;
            // the alternate screen only switches processing on later. Windows Terminal and ConPTY have it already.
            // Accepted: this is not restored on dispose (RestoreConsoleMode restores the mode EnterAlternateScreen
            // recorded, which is already 'VT on'). Leaving output processing on is harmless and is what StreamColor does.
            WindowsConsoleInput.EnableVirtualTerminalOutput(StandardStream.Output);
        }

        var daResponse = await GetControlSequenceResponseAsync(
            TerminalPalette.Queries + QuerySynchronizedOutputEscape + "\e[0c", EndsWithDeviceAttributes);
        var asked = TerminalPalette.FromReplies(daResponse, out daResponse);
        _palette = asked ?? TerminalPalette.FromEnvironment();
        (_sync2026, daResponse) = ParseSynchronizedOutputReply(daResponse);
        _deviceCapabilities = [.. daResponse
                .TrimStart('\e', '[', '?')
                .TrimEnd('c')
                .Split(';')
                .Select(s => Enum.TryParse<TerminalCapability>(s, out var cap) ? cap : (TerminalCapability?)null)
                .Where(cap => cap.HasValue)
                .Select(cap => cap!.Value)
        ];

        var csResponse = await GetControlSequenceResponseAsync("\e[16t", 't');
        var tIndex = csResponse.IndexOf('t');
        if (tIndex >= 0)
        {
            var parts = csResponse[..tIndex].TrimStart('\e', '[').Split(';');
            if (parts.Length == 3 &&
                parts[0] == "6" &&
                uint.TryParse(parts[1], out var height) &&
                uint.TryParse(parts[2], out var width))
            {
                _cellSize = new TermCell((byte)width, (byte)height);
            }
        }

        _initialized = true;
    }

    public ImageDisplayCapability ImageDisplayCapability
    {
        get
        {
            if (!_initialized) throw new InvalidOperationException("Call InitAsync() first.");
            return ResolveImageDisplayCapability(s_noColor,
                _deviceCapabilities.Contains(TerminalCapability.Color),
                _deviceCapabilities.Contains(TerminalCapability.Sixel));
        }
    }

    public bool HasSixelSupport
    {
        get
        {
            if (!_initialized) throw new InvalidOperationException("Call InitAsync() first.");
            return !IsOutputRedirected && ImageDisplayCapability == ImageDisplayCapability.Sixel;
        }
    }

    public bool HasColorSupport
    {
        get
        {
            if (!_initialized) throw new InvalidOperationException("Call InitAsync() first.");
            return _deviceCapabilities.Contains(TerminalCapability.Color);
        }
    }

    /// <summary>
    /// The colours this terminal shows: what it answered at <see cref="InitAsync"/> (OSC 4, 10 and 11), else
    /// <see cref="TerminalPalette.FromEnvironment"/>; <see cref="TerminalPalette.Nominal"/> before then, and when
    /// output is redirected (nothing is asked, and the colours a file shows are not a terminal's). Its
    /// <see cref="TerminalPalette.Description"/> says which, for the app's log.
    /// </summary>
    public TerminalPalette Palette => _palette;

    public ColorMode ColorMode => _fixedColorMode ?? ResolveColorMode(s_isOutputRedirected || _noConsole, s_noColor,
        _initialized && _deviceCapabilities.Contains(TerminalCapability.Color));

    /// <summary>
    /// How this terminal spells a named icon: <see cref="CellIconStyle.Plain"/> unless the host sets it. The terminal does not
    /// guess, since whether emoji are drawn two cells wide depends on the terminal and its font, which a host knows better
    /// (pilot-tui reads its environment the way its page bar does).
    /// </summary>
    public CellIconStyle IconStyle { get; set; } = CellIconStyle.Plain;

    internal static ColorMode ResolveColorMode(bool isOutputRedirected, bool noColor, bool hasColorCapability)
        => isOutputRedirected || noColor ? ColorMode.None
           : hasColorCapability ? ColorMode.TrueColor : ColorMode.Sgr16;

    internal static ImageDisplayCapability ResolveImageDisplayCapability(
        bool noColor, bool hasColorCapability, bool hasSixelCapability)
        => noColor || !hasColorCapability ? ImageDisplayCapability.NoColor
           : hasSixelCapability ? ImageDisplayCapability.Sixel
           : ImageDisplayCapability.AsciiBlock;

    public TermCell CellSize =>
        _cellSize ?? throw new InvalidOperationException("Call InitAsync() first.");

    /// <summary>
    /// Enters the alternate screen buffer, hides the cursor, and enables mouse tracking.
    /// </summary>
    public void EnterAlternateScreen()
    {
        if (_inputOverride is null && s_isInputRedirected) return; // No alternate screen when stdin is redirected

        if (_outOverride is null && OperatingSystem.IsWindows())
        {
            WindowsConsoleInput.EnableVirtualTerminalIO();
        }

        Out.Write("\e[?1049h"); // Enter alternate buffer
        Out.Write(HideCursorEscape); // Hide cursor
        _caretShown = false;
        // The alternate buffer is another screen: wherever the cursor was parked, it is not known to be there now,
        // so the next Flush with a caret places it again instead of only showing it.
        _cursorAtCaret = false;
        Out.Write("\e[?1000h"); // VT200 mouse tracking (basic button press/release and wheel)
        Out.Write("\e[?1002h"); // Button-motion tracking (drag reports while a button is held)
        _anyMotionEnabled = MouseTracking == MouseTracking.AnyMotion;
        if (_anyMotionEnabled)
        {
            Out.Write("\e[?1003h"); // Any-event tracking: motion with no button held, so hover works
            // Focus reporting: a terminal sends no leave report under SGR tracking, so focus-out (ESC[O) is the
            // signal that the pointer is gone and hover must clear. Same gate as 1003, which is what needs it.
            Out.Write("\e[?1004h");
        }
        Out.Write("\e[?1006h"); // SGR extended tracking
        Flush();

        _stdIn = _inputOverride ?? System.Console.OpenStandardInput();
        _alternateScreen = true;
    }

    public bool IsAlternateScreen => _alternateScreen;

    public (int Column, int Row) Offset => (0, 0);

    private (int Width, int Height) _lastSize;

    public (int Width, int Height) Size
    {
        get
        {
            if (_fixedSize is { } fixedSize) return fixedSize;

            // Read every time rather than cached, so a window resize lands on the next
            // frame; ConsoleSize falls through to CONOUT$ when stdout is redirected, which
            // is why this keeps tracking the real window even then.
            if (ConsoleSize.TryGetWindowSize(out var width, out var height))
            {
                _lastSize = (width, height);
            }
            // Otherwise the console handle is unusable — return the last known good size.
            return _lastSize;
        }
    }

    /// <summary>
    /// The front/back cell buffer, when this terminal is running buffered — see
    /// <see cref="EnableCellBuffer"/>. Null means immediate mode.
    /// </summary>
    public CellBuffer? CellBuffer { get; private set; }

    /// <summary>
    /// Running total of cells every <see cref="Flush"/> has sent to the terminal, and how many of those were
    /// <see cref="CellKind.Opaque"/> (re-sent because their pen could not be modelled, not because they
    /// changed). A host samples the totals and diffs across its own interval.
    /// <para>
    /// Exposed because "is it repainting too much?" is otherwise unanswerable from outside: a caller can see
    /// a flickering screen and can see its own paint calls, but not how much of the paint survived the diff.
    /// TOTALS, deliberately, not last-flush values: a frame can flush more than once, and a
    /// last-flush property reports only the final one — which is precisely how a mid-paint flush bug hid
    /// from the first version of this diagnostic while being the whole problem.
    /// </para>
    /// </summary>
    public long FlushedCellsTotal { get; private set; }

    /// <inheritdoc cref="FlushedCellsTotal"/>
    public long FlushedOpaqueCellsTotal { get; private set; }

    /// <summary>
    /// Switches this terminal to a buffered, DIFFING write path: writes accumulate in
    /// <see cref="CellBuffer"/> and <see cref="Flush"/> emits only the cells that changed.
    ///
    /// <para>Opt-in, and off by default, deliberately. Every widget and every consumer currently relies on
    /// writes reaching the terminal immediately, so flipping the default would change the behaviour of
    /// mdcat and of every hosted app at once. A caller that wants the diff — anything with a clock, or
    /// anything that wants the debug inspector's cell plane — asks for it.</para>
    ///
    /// <para>Sixel is the interaction to be careful with: a blit writes pixels over cells through
    /// <see cref="OutputStream"/>, which the buffer never sees, so its owner must declare the region with
    /// <see cref="Console.Lib.CellBuffer.MarkImage"/> and blit only AFTER a flush.</para>
    /// </summary>
    public void EnableCellBuffer()
    {
        var (width, height) = Size;
        CellBuffer = new CellBuffer { ColorMode = ColorMode };
        CellBuffer.Resize(width, height);
        _sink = new ConsoleCellSink(this);

        // Seed the size the resize-detection in Flush compares against. Without this it stays (0,0), so the
        // FIRST Flush always reads as a resize and calls Resize again -- which reallocates the back buffer
        // and fills it with blanks, discarding everything the frame had already painted. The screen then
        // shows only what happened to be written AFTER that flush.
        //
        // An app that repaints unconditionally per frame heals on frame two and never sees it. One that
        // paints on demand and leaves cells standing (a periodic table redrawn only on selection change)
        // loses that content permanently -- which is how this was found.
        _bufferedSize = (width, height);
    }

    private ConsoleCellSink? _sink;
    private (int Width, int Height) _bufferedSize;

    /// <summary>Writes a diffed run straight to the console — <see cref="CellBuffer"/>'s emit target.</summary>
    private sealed class ConsoleCellSink : ICellSink
    {
        private readonly VirtualTerminal _owner;
        private VtStyle? _pen;
        private bool _reverse;
        private bool _bold;
        private ColorMode _mode = ColorMode.Sgr16;
        private string? _link;
        private bool _linkKnown;

        public ConsoleCellSink(VirtualTerminal owner) => _owner = owner;

        public ColorMode Mode { set => _mode = value; }

        /// <summary>Forgets the pen, so the next run re-states it. Needed after anything that could have
        /// changed the terminal's state behind our back (a clear, a Sixel blit).</summary>
        public void Invalidate()
        {
            _pen = null;

            // An open hyperlink is terminal state as much as the pen is, and a clear does not close one.
            // Forgetting it -- rather than assuming it closed -- makes the next SetLink re-state whatever it
            // should be, including emitting the close for a link the terminal may still have open.
            _linkKnown = false;
        }

        /// <summary>
        /// Moves the cursor with a VT sequence in the SAME stream as the pen and the glyphs, rather than
        /// through <see cref="System.Console.SetCursorPosition"/>.
        /// <para>
        /// <b>A diff is one ordered sequence and has to be delivered as one.</b> SetCursorPosition is a Win32
        /// call on the screen buffer; the runs around it are VT bytes on stdout. Splitting the sequence across
        /// two delivery mechanisms makes the console host synchronise the buffer on every move, and a frame
        /// that emits a dozen small runs therefore costs a dozen of those -- visible as a flicker at exactly
        /// the rate the screen updates, which is how it was found (a clock ticking once a second, with the
        /// paint accounting showing only 15 cells emitted for it). As bytes it is also portable and correctly
        /// ordered by construction.
        /// </para>
        /// </summary>
        public void MoveTo(int column, int row)
        {
            _owner.OpenFrame();
            _owner.Out.Write(MoveEscape(column, row));
        }

        public void SetPen(VtStyle style, bool reverse) => SetPen(style, reverse, false);

        public void SetPen(VtStyle style, bool reverse, bool bold)
        {
            // Only re-state the pen when it actually differs: the whole point is to emit less.
            if (_pen == style && _reverse == reverse && _bold == bold) return;

            // Reverse has to be stated in BOTH directions. Turning it on without ever turning it off leaves
            // the terminal inverted for every run after it, because Apply emits colours and no attribute
            // reset -- one reversed cell (a text cursor is the usual source) inverted the whole screen from
            // that point on: headers came out as a solid bar of their foreground, the selection as dark text
            // on white. Emitted only on a CHANGE, so a screen with no reverse cells is byte-identical, and
            // also after Invalidate, when the terminal's attribute state is unknown rather than merely stale.
            _owner.OpenFrame();
            var wasUnknown = _pen is null;
            var mustStateReverse = wasUnknown || _reverse != reverse;
            _pen = style;
            _reverse = reverse;

            // Bold is stated in both directions for the same reason reverse is: Apply emits colours and no
            // attribute reset, so a bold run left on would embolden every run after it.
            var mustStateBold = wasUnknown || _bold != bold;
            _bold = bold;

            _owner.Out.Write(PenEscape(style, _mode, reverse, mustStateReverse, bold, mustStateBold));
        }

        /// <summary>
        /// States the hyperlink for the run about to be written, emitting only on a change — the same
        /// "emit less" rule <see cref="SetPen(VtStyle, bool, bool)"/> follows, and it matters more here: a list where every row
        /// is a link would otherwise pay an open and a close per row per frame.
        /// <para>
        /// The id is what makes a DIFFED link hold together; see <see cref="Osc8.Open(string, string)"/>.
        /// </para>
        /// </summary>
        public void SetLink(string? url)
        {
            if (_linkKnown && _link == url) return;

            _link = url;
            _linkKnown = true;

            // ColorMode.None means "no escapes at all" for the pen, and a hyperlink is no different.
            if (_mode == ColorMode.None) return;

            _owner.OpenFrame();
            _owner.Out.Write(url is null ? Osc8.Close : Osc8.Open(url, Osc8.IdFor(url)));
        }

        public void Write(ReadOnlySpan<char> run)
        {
            _owner.OpenFrame();
            _owner.Out.Write(run);
        }
    }

    /// <summary>
    /// CUP: move the cursor to a 0-based cell. VT rows and columns are 1-based, which is the whole reason this
    /// is a named function rather than an inline interpolation.
    /// </summary>
    internal static string MoveEscape(int column, int row) => $"\e[{row + 1};{column + 1}H";


    /// <summary>DECRQM: ask whether mode 2026 (synchronized output) is supported.</summary>
    internal const string QuerySynchronizedOutputEscape = "\e[?2026$p";

    /// <summary>Begin synchronized update: the terminal holds the frame until <see cref="EndSyncEscape"/>.</summary>
    internal const string BeginSyncEscape = "\e[?2026h";

    /// <summary>End synchronized update.</summary>
    internal const string EndSyncEscape = "\e[?2026l";

    /// <summary>
    /// Whether <paramref name="reply"/> ends with a whole primary device attributes reply, <c>ESC [ ? 61 ; 4 ; ... c</c>
    /// (the <c>?</c> taken as optional): the end of the start-up probe, whatever rode in front of it.
    /// </summary>
    internal static bool EndsWithDeviceAttributes(StringBuilder reply)
    {
        var i = reply.Length - 1;
        if (i < 0 || reply[i] != 'c')
        {
            return false;
        }

        i--;
        while (i >= 0 && (char.IsAsciiDigit(reply[i]) || reply[i] == ';'))
        {
            i--;
        }

        if (i >= 0 && reply[i] == '?')
        {
            i--;
        }

        return i >= 1 && reply[i] == '[' && reply[i - 1] == '\e';
    }

    /// <summary>
    /// Pulls the DECRQM reply (<c>ESC [ ? 2026 ; N $ y</c>) out of the combined DECRQM + DA1 response.
    /// N of 1 (set), 2 (reset) or 3 (permanently set) means supported; 0 (unknown) and 4 (permanently reset) do not, and an
    /// absent reply means unsupported. The remainder is the response without the DECRQM reply, ready for
    /// the DA1 capability parse.
    /// </summary>
    internal static (bool Supported, string Remainder) ParseSynchronizedOutputReply(string reply)
    {
        const string prefix = "\e[?2026;";
        var start = reply.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0) return (false, reply);

        var statusStart = start + prefix.Length;
        var end = reply.IndexOf("$y", statusStart, StringComparison.Ordinal);
        if (end < 0) return (false, reply);

        var status = reply[statusStart..end];
        return (status is "1" or "2" or "3", reply.Remove(start, end + 2 - start));
    }

    /// <summary>DECTCEM set: show the cursor.</summary>
    internal const string ShowCursorEscape = "\e[?25h";

    /// <summary>DECTCEM reset: hide the cursor.</summary>
    internal const string HideCursorEscape = "\e[?25l";

    /// <summary>
    /// DECSCUSR: select the cursor's SHAPE. The space before the <c>q</c> is an intermediate byte — part of
    /// the sequence, not a typo.
    /// </summary>
    internal static string CaretEscape(CaretStyle style) => $"\e[{(int)style} q";

    /// <summary>DECSCUSR 0: back to whatever shape the user configured their terminal to. Emitted on
    /// dispose iff a shape was ever set, because DECSCUSR is not alternate-screen state — an unrestored bar
    /// would survive into the user's shell prompt.</summary>
    internal const string ResetCaretShapeEscape = "\e[0 q";

    /// <summary>xterm title stack push (CSI 22;0 t): saves the current icon and window title.</summary>
    internal const string PushTitleEscape = "\e[22;0t";

    /// <summary>xterm title stack pop (CSI 23;0 t): restores the saved titles.</summary>
    internal const string PopTitleEscape = "\e[23;0t";

    /// <summary>
    /// The escape sequence that sets the window title (OSC 2), plus the state to remember. The user's title is
    /// pushed once, before the first set. C0, DEL and C1 controls are stripped so a title can never terminate
    /// the OSC early or inject a sequence. Same title again emits nothing; suppressed (redirected output or
    /// no colour) emits nothing and never pushes.
    /// </summary>
    internal static (string Escape, string? LastTitle, bool Pushed) TitleTransition(
        string? newTitle, string? lastTitle, bool pushed, bool suppressed)
    {
        if (suppressed || newTitle is null) return ("", lastTitle, pushed);

        var clean = new StringBuilder(newTitle.Length);
        foreach (var ch in newTitle)
        {
            if (ch >= 0x20 && ch != 0x7F && (ch < 0x80 || ch > 0x9F)) clean.Append(ch);
        }

        var title = clean.ToString();
        if (title == lastTitle) return ("", lastTitle, pushed);

        var escape = (pushed ? "" : PushTitleEscape) + "\e]2;" + title + "\e\\";
        return (escape, title, true);
    }

    /// <summary>The dispose-side half of <see cref="TitleTransition"/>: the pop, iff a push was emitted.</summary>
    internal static string TitleRestoreEscape(bool pushed) => pushed ? PopTitleEscape : "";

    private string? _lastTitle;
    private bool _titlePushed;

    /// <inheritdoc cref="ITerminalViewport.Title"/>
    public string? Title
    {
        set
        {
            // A writer handed in is the terminal for this instance, whatever the process's own stdout is, so only
            // the real console counts as redirected. The escape goes where every other byte goes (Out): the pop
            // on dispose is written there, and a push written elsewhere would leave the two on different streams.
            var (escape, last, pushed) = TitleTransition(value, _lastTitle, _titlePushed,
                (_outOverride is null && IsOutputRedirected) || ColorMode == ColorMode.None);
            _lastTitle = last;
            _titlePushed = pushed;
            if (escape.Length > 0) Out.Write(escape);
        }
    }

    /// <summary>
    /// The escape sequence that reconciles the terminal's cursor with the pending caret request, plus the
    /// state to remember afterwards. Shape and visibility are emitted only on a CHANGE — the pen's "emit
    /// less" rule — and so is the position, but only when <paramref name="cursorAtCaret"/> says the real
    /// cursor is already known to sit there: any paint moves it as a side effect of writing, so the caller
    /// clears that fact on every write, and a Flush that wrote nothing then re-places nothing (a re-placed
    /// cursor restarts the terminal's blink, #49). Pulled out of
    /// <see cref="ApplyCaret"/> so the protocol is assertable without a console.
    /// </summary>
    internal static (string Escape, bool Shown, CaretStyle? Shape) CaretTransition(
        (int Column, int Row, CaretStyle Style)? caret, bool shown, CaretStyle? shape, bool cursorAtCaret = false)
    {
        if (caret is not { } c)
        {
            return (shown ? HideCursorEscape : "", false, shape);
        }

        var escape = new StringBuilder(24);
        if (shape != c.Style) escape.Append(CaretEscape(c.Style));
        if (!cursorAtCaret) escape.Append(MoveEscape(c.Column, c.Row));
        if (!shown) escape.Append(ShowCursorEscape);
        return (escape.ToString(), true, c.Style);
    }

    /// <summary>
    /// The escape sequence that puts the terminal into <paramref name="style"/>, plus the reverse-video
    /// attribute when <paramref name="mustStateReverse"/> says the terminal's current attribute cannot be
    /// relied on. Pulled out of the sink so the both-directions rule is assertable without a console.
    /// </summary>
    internal static string PenEscape(VtStyle style, ColorMode mode, bool reverse, bool mustStateReverse, bool bold = false, bool mustStateBold = false)
    {
        // ColorMode.None is a plain-text capture: no pen escape at all, and the reverse-video attribute is one. Until
        // 5.36 the first run of every Flush carried ESC[27m there, because the attribute was added whatever the mode.
        if (mode == ColorMode.None) return "";

        var attribute = mustStateReverse
            ? reverse ? VtStyle.ReverseOn : VtStyle.ReverseOff
            : "";
        var weight = mustStateBold ? bold ? "\e[1m" : "\e[22m" : "";
        return $"{style.Apply(mode)}{attribute}{weight}";
    }

    public void Clear()
    {
        System.Console.Clear();
        _cursorAtCaret = false;
        if (CellBuffer is { } buffer)
        {
            // A clear leaves the terminal blank, which the front buffer knows nothing about: re-arm it so
            // the next flush repaints in full rather than trusting a front buffer that now describes
            // content the terminal has thrown away.
            var (width, height) = Size;
            buffer.Resize(width, height);
            _sink?.Invalidate();
        }
    }

    public void SetCursorPosition(int left, int top)
    {
        var (width, height) = Size;
        var col = Math.Clamp(left, 0, width - 1);
        var row = Math.Clamp(top, 0, height - 1);

        if (CellBuffer is { } buffer)
        {
            buffer.MoveTo(col, row);
            return;
        }

        // Immediate mode has no frame boundary to hide the caret at (buffered mode hides in Flush, before
        // the diff), so the first direct write of a new paint retracts it — otherwise the visible cursor
        // rides along with every cell the frame touches.
        if (_caretShown) HideCaretNow();
        _cursorAtCaret = false;
        System.Console.SetCursorPosition(col, row);
    }

    public void Write(string text)
    {
        if (CellBuffer is { } buffer)
        {
            buffer.Write(text);
            return;
        }

        if (_caretShown) HideCaretNow();
        _cursorAtCaret = false;
        Out.Write(text);
    }

    public void WriteLine(string? text = null)
    {
        // WriteLine bypasses the cell buffer even when one is enabled, so it retracts the caret either way.
        if (_caretShown) HideCaretNow();
        _cursorAtCaret = false;
        Out.WriteLine(text);
    }

    /// <summary>
    /// Parks the terminal's REAL cursor at a cell as the text caret; <see cref="Flush"/> applies it after
    /// the paint is out. See <see cref="ITerminalViewport.SetCaret"/> for the contract; the mechanism —
    /// DECSCUSR shape plus DECTCEM show, both emitted only on change — lives in <see cref="CaretTransition"/>.
    /// </summary>
    public void SetCaret(int column, int row, CaretStyle style)
    {
        var (width, height) = Size;
        _caret = (Math.Clamp(column, 0, Math.Max(0, width - 1)),
                  Math.Clamp(row, 0, Math.Max(0, height - 1)),
                  style);
    }

    /// <inheritdoc cref="ITerminalViewport.HideCaret"/>
    public void HideCaret() => _caret = null;

    public void Flush()
    {
        if (CellBuffer is { } buffer && _sink is { } sink)
        {
            // A resize invalidates the whole grid; the buffer re-arms itself so the next diff is a full
            // repaint (see CellBuffer.Resize).
            var size = Size;
            if (size != _bufferedSize)
            {
                _bufferedSize = size;
                buffer.Resize(size.Width, size.Height);
                sink.Invalidate();
                _cursorAtCaret = false;
            }

            // The frame is opened lazily by the sink's first write (see OpenFrame), so a Flush with an empty
            // diff opens nothing and a caret that is already parked is left alone.
            sink.Mode = ColorMode;
            try
            {
                FlushedCellsTotal += buffer.Flush(sink);
                FlushedOpaqueCellsTotal += buffer.LastFlushOpaqueCells;
            }
            catch
            {
                // Keep the 2026 bracket balanced if the sink throws (closed pipe). The close is a write to that
                // same sink and may throw too; the exception that says what happened is the first, so it is the
                // one rethrown. CloseFrame clears its flag before it writes, so the next Flush opens a new bracket.
                try
                {
                    CloseFrame();
                }
                catch (Exception closing) when (closing is IOException or ObjectDisposedException)
                {
                }

                throw;
            }
        }

        ApplyCaret();
        CloseFrame();
        Out.Flush();
    }

    /// <summary>
    /// Called by the sink before its first byte of a Flush. The diff moves the real cursor per run; with a
    /// caret showing that is a cursor visibly darting across the screen. Where the terminal supports
    /// synchronized output the frame is bracketed with mode 2026, so the caret stays shown and its blink
    /// untouched; elsewhere it falls back to hiding the caret for the paint (it re-appears in
    /// <see cref="ApplyCaret"/>). Only a Flush that actually paints gets here.
    /// </summary>
    private void OpenFrame()
    {
        _cursorAtCaret = false;
        if (_frameOpen) return;
        _frameOpen = true;

        if (ColorMode == ColorMode.None) return;

        if (_sync2026) Out.Write(BeginSyncEscape);
        else if (_caretShown) HideCaretNow();
    }

    private void CloseFrame()
    {
        if (!_frameOpen) return;
        _frameOpen = false;
        if (_sync2026 && ColorMode != ColorMode.None) Out.Write(EndSyncEscape);
    }

    /// <summary>Retracts the caret's DECTCEM show immediately — the paint-side half of the caret protocol;
    /// <see cref="ApplyCaret"/> is the flush-side half that brings it back.</summary>
    private void HideCaretNow()
    {
        Out.Write(HideCursorEscape);
        _caretShown = false;
    }

    /// <summary>
    /// Emits whatever the pending caret request requires — shape (on change only), position, visibility (on
    /// change only) — and records what the terminal now has. <see cref="ColorMode.None"/> means "no escape
    /// sequences at all" for the pen and the hyperlinks, and the caret is no different.
    /// </summary>
    private void ApplyCaret()
    {
        if (ColorMode == ColorMode.None) return;

        var atCaret = _caret is { } c && _cursorAtCaret && _parkedAt == (c.Column, c.Row);
        var (escape, shown, shape) = CaretTransition(_caret, _caretShown, _caretShape, atCaret);
        if (escape.Length > 0) Out.Write(escape);
        _caretShown = shown;
        _caretShape = shape;
        _cursorAtCaret = _caret is not null;
        if (_caret is { } parked) _parkedAt = (parked.Column, parked.Row);
    }

    /// <summary>
    /// Hands the terminal over to raw bytes: emits any pending cell diff FIRST, so buffered content cannot
    /// land on top of the picture afterwards, then moves the REAL cursor (not the buffer's) to where the
    /// blit must start.
    /// <para>
    /// The pen is forgotten as well. Raw output can leave the terminal in any SGR state it likes, so a
    /// remembered pen would be a lie and the next run would skip re-stating it.
    /// </para>
    /// </summary>
    public void BeginRawOutput(int column, int row)
    {
        var (width, height) = Size;
        var col = Math.Clamp(column, 0, Math.Max(0, width - 1));
        var r = Math.Clamp(row, 0, Math.Max(0, height - 1));

        if (CellBuffer is null)
        {
            if (_caretShown) HideCaretNow();
            _cursorAtCaret = false;
            System.Console.SetCursorPosition(col, r);
            return;
        }

        Flush();
        // Flush just re-applied the caret; raw bytes are about to stream, and a visible cursor would ride
        // the blit. Retract it — the next Flush brings it back.
        if (_caretShown) HideCaretNow();
        _cursorAtCaret = false;
        System.Console.SetCursorPosition(col, r);
        System.Console.Out.Flush();
        _sink?.Invalidate();
    }

    /// <inheritdoc />
    public void MarkRawRegion(int column, int row, int width, int height)
        => CellBuffer?.MarkImage(column, row, width, height);

    public Stream OutputStream { get; } = System.Console.OpenStandardOutput();

    /// <summary>
    /// Input injected by a driver rather than typed — the debug inspector's `key` and `click`. Kept
    /// separate from the real stream and drained FIRST, so a synthetic event cannot be interleaved into
    /// the middle of an escape sequence the parser is midway through reading.
    /// <para>
    /// Created lazily, on the first <see cref="Inject"/>, which only an opted-in inspector ever calls: a
    /// process that never opts in allocates nothing and the input path pays one null check.
    /// </para>
    /// </summary>
    private System.Collections.Concurrent.ConcurrentQueue<ConsoleInputEvent>? _injected;

    /// <summary>
    /// Queues a synthetic input event, to be returned by the next <see cref="TryReadInput"/> as though it
    /// had been typed. Thread-safe: the inspector's socket thread enqueues, the app's loop thread drains.
    /// </summary>
    public void Inject(ConsoleInputEvent evt)
    {
        if (!DebugInspectorCore.IsSupported) return;
        (_injected ?? Interlocked.CompareExchange(ref _injected, new(), null) ?? _injected).Enqueue(evt);
    }

    /// <summary>Whether more input bytes are waiting: the override stream when a test gave one, else the console.</summary>
    private bool MoreBytesAvailable() =>
        _inputOverride is { } input
            ? input.Position < input.Length
            : (s_isInputRedirected ? System.Console.In.Peek() != -1 : System.Console.KeyAvailable);

    public bool HasInput() =>
        (DebugInspectorCore.IsSupported && _injected is { IsEmpty: false }) ||
        _pending is not null ||
        MoreBytesAvailable();

    /// <summary>
    /// Attempts to read input from the terminal.
    /// Returns a mouse event if mouse input was received, or a raw key character if keyboard input was received.
    /// Mouse input takes precedence; both may be null if the consumed input was neither.
    /// </summary>
    public ConsoleInputEvent TryReadInput()
    {
        var evt = ReadOne();
        if (!IsPlainMotion(evt)) return evt;

        // Fold a run of motion reports into the last one. Only reads while bytes are already waiting,
        // so it adds no latency; the first non-motion event is held for the next call.
        while (MoreBytesAvailable())
        {
            var next = ReadOne();
            if (IsPlainMotion(next))
            {
                evt = next;
                continue;
            }
            _pending = next;
            break;
        }
        return evt;
    }

    private static bool IsPlainMotion(ConsoleInputEvent e) =>
        e.Mouse is { IsMotion: true, IsRelease: false, Button: < 64 };

    private ConsoleInputEvent ReadOne()
    {
        if (_pending is { } held)
        {
            _pending = null;
            return held;
        }

        // Injected events come first and never mix with the real stream — see Inject.
        if (DebugInspectorCore.IsSupported && _injected is not null && _injected.TryDequeue(out var synthetic))
        {
            return synthetic;
        }

        // only in alternate screen we enabled SGR mouse tracking, so we only attempt to parse it there
        if (_alternateScreen)
        {
            var result = ParseSgrInput();

            if (result.Mouse is not { } r || _cellSize is not { Width: var cw, Height: var ch })
            {
                return result;
            }

            // Normalize cell coordinates to pixels (preserve IsMotion — parsed from the xterm drag bit)
            return new(new MouseEvent(r.Button, r.X * (int)cw, r.Y * (int)ch, r.IsRelease) { IsMotion = r.IsMotion }, ConsoleKey.None, result.Modifiers);
        }
        else if (s_isInputRedirected)
        {
            var b = System.Console.In.Read();
            if (b == -1) return default;

            var (key, modifiers) = ByteToConsoleKey(b);
            // System.Console.In is text-decoded (UTF-8 once we set InputEncoding in InitAsync),
            // so a single Read() already yields a UTF-16 code unit. Promote BMP chars to a Rune;
            // surrogate halves are skipped here because pairing them across reads would require
            // a buffer the redirected path doesn't keep.
            var keyChar = TryPromoteCharToRune((char)b);
            return new(null, key, modifiers, keyChar);
        }
        else
        {
            var first = System.Console.ReadKey(intercept: true);

            if (first.Key == ConsoleKey.F1)
            {
                return new(null, ConsoleKey.None, first.Modifiers);
            }
            else if (first.Key != ConsoleKey.Escape)
            {
                return new(null, first.Key, first.Modifiers, TryPromoteCharToRune(first.KeyChar));
            }
            else
            {
                return new(null, ConsoleKey.None, first.Modifiers);
            }
        }
    }

    // Promotes a UTF-16 code unit to a Rune iff it represents a printable, non-surrogate
    // codepoint. Used by the non-byte input paths (System.Console.ReadKey / In.Read).
    private static Rune? TryPromoteCharToRune(char c)
    {
        if (c < 0x20 || c == 0x7F) return null; // C0 controls + DEL
        if (char.IsSurrogate(c)) return null;
        return new Rune(c);
    }

    public ValueTask DisposeAsync()
    {
        if (_caretShape is not null)
        {
            Out.Write(ResetCaretShapeEscape);
            // In normal-buffer mode there is no unconditional show below, and the caret machinery may have
            // left the cursor retracted mid-paint — hand the user's shell a visible cursor back.
            if (!_alternateScreen) Out.Write(ShowCursorEscape);
        }

        var restoreTitle = TitleRestoreEscape(_titlePushed);
        if (restoreTitle.Length > 0) Out.Write(restoreTitle);

        if (_alternateScreen)
        {
            Out.Write("\e[?1000l"); // Disable VT200 mouse tracking
            if (_anyMotionEnabled)
            {
                Out.Write("\e[?1004l"); // Disable focus reporting
                Out.Write("\e[?1003l"); // Disable any-event tracking
            }
            Out.Write("\e[?1002l"); // Disable button-motion tracking
            Out.Write("\e[?1006l"); // Disable SGR extended tracking

            Out.Write(ShowCursorEscape); // Show cursor
            Out.Write("\e[?1049l"); // Leave alternate buffer
        }

        if (_outOverride is null && OperatingSystem.IsWindows())
        {
            WindowsConsoleInput.RestoreConsoleMode();
        }

        if (_outOverride is null) OutputStream.Dispose();
        else Out.Flush();

        if (_stdIn is { } stdIn)
        {
            return stdIn.DisposeAsync();
        }
        return ValueTask.CompletedTask;
    }

    private static Task<string> GetControlSequenceResponseAsync(string sequence, char terminator)
        => GetControlSequenceResponseAsync(sequence, reply => reply.Length > 0 && reply[^1] == terminator);

    private static async Task<string> GetControlSequenceResponseAsync(string sequence, Func<StringBuilder, bool> isComplete)
    {
        if (s_isInputRedirected) return string.Empty;

        System.Console.Write(sequence);
        System.Console.Out.Flush();

        try
        {
            return await ReadResponseAsync(
                isComplete,
                () => System.Console.KeyAvailable,
                () => System.Console.ReadKey(true).KeyChar,
                d => Task.Delay(d));
        }
        catch (OperationCanceledException)
        {
            // Terminal did not respond in time
            return string.Empty;
        }
    }

    /// <summary>
    /// Reads a terminal reply up to <paramref name="terminator"/>. Waits for the first byte, then keeps polling
    /// (no spin: each empty poll awaits <paramref name="delay"/>) until the terminator arrives or
    /// <c>maxIdlePolls</c> consecutive empty polls pass since the last byte, so a reply split over several
    /// writes (DECRQM then DA1) is read whole. Once a first byte has arrived the terminal is known to be answering,
    /// so the rest is waited for up to <c>maxIdlePollsOnceReplying</c> polls (a slow link such as ssh or tmux
    /// delivers the 18 palette answers and DA1 spread out; giving up early would leave them to be read as typed keys).
    /// </summary>
    internal static Task<string> ReadResponseAsync(
        char terminator,
        Func<bool> keyAvailable,
        Func<char> readKey,
        Func<TimeSpan, Task> delay,
        int maxIdlePolls = 10,
        int maxIdlePollsOnceReplying = 50)
        => ReadResponseAsync(reply => reply[^1] == terminator, keyAvailable, readKey, delay, maxIdlePolls,
            maxIdlePollsOnceReplying);

    /// <summary>
    /// As the overload taking a terminator, but done when <paramref name="isComplete"/> says the reply read so far is
    /// whole; it is asked after each character.
    /// </summary>
    internal static async Task<string> ReadResponseAsync(
        Func<StringBuilder, bool> isComplete,
        Func<bool> keyAvailable,
        Func<char> readKey,
        Func<TimeSpan, Task> delay,
        int maxIdlePolls = 10,
        int maxIdlePollsOnceReplying = 50)
    {
        var response = new StringBuilder();
        var idle = 0;
        while (idle < (response.Length > 0 ? Math.Max(maxIdlePolls, maxIdlePollsOnceReplying) : maxIdlePolls))
        {
            if (keyAvailable())
            {
                idle = 0;
                var ch = readKey();
                response.Append(ch);
                if (isComplete(response)) break;
            }
            else
            {
                idle++;
                await delay(TimeSpan.FromMilliseconds(10));
            }
        }
        return response.ToString();
    }

    /// <summary>
    /// Parses an SGR mouse event (CSI &lt; Pb;Px;Py M/m), or returns the raw key character
    /// if the input was not an escape sequence.
    /// </summary>
    private ConsoleInputEvent ParseSgrInput()
    {
        if (_stdIn is not { } stdIn)
        {
            throw new InvalidOperationException("Standard input stream is not available.");
        }

        var sb = new StringBuilder();

        var @byte = stdIn.ReadByte(); // Consume the initial ESC

        if (@byte == -1)
        {
            return default;
        }
        else if (@byte != '\e')
        {
            var (key, modifiers) = ByteToConsoleKey(@byte);
            // Buffer UTF-8 continuation bytes for non-ASCII codepoints so non-US-layout
            // input (é, ñ, 中, 🙂, …) survives the byte stream. ASCII bytes return a
            // single-byte Rune; control bytes (< 0x20 or 0x7F) skip KeyChar entirely.
            var keyChar = TryReadRuneFrom(@byte, stdIn);
            return new(null, key, modifiers, keyChar);
        }

        while (MoreBytesAvailable())
        {
            var ch = stdIn.ReadByte();
            if (ch == -1)
            {
                return default;
            }

            // SGR mouse terminator: M (press) or m (release) — don't append, params are already in sb
            if (ch is 'M' or 'm')
            {
                var isRelease = ch == 'm';
                var parts = sb.ToString().TrimStart('[', '<').Split(';');
                if (parts.Length == 3 &&
                    int.TryParse(parts[0], out var pb) &&
                    int.TryParse(parts[1], out var x) &&
                    int.TryParse(parts[2], out var y))
                {
                    // Pb encodes button in bits 0-1, modifiers in bits 2-4, bit 5 = motion (drag), bit 6 = scroll wheel
                    var button = pb & 0x43;
                    var isMotion = (pb & 0x20) != 0;
                    var modifiers = (ConsoleModifiers)0;
                    if ((pb & 0x04) != 0) modifiers |= ConsoleModifiers.Shift;
                    if ((pb & 0x08) != 0) modifiers |= ConsoleModifiers.Alt;
                    if ((pb & 0x10) != 0) modifiers |= ConsoleModifiers.Control;
                    // SGR coordinates are 1-based
                    return new(new MouseEvent(button, x - 1, y - 1, isRelease) { IsMotion = isMotion }, ConsoleKey.None, modifiers);
                }
                return default;
            }

            sb.Append((char)ch);

            // Focus reports (mode 1004): ESC[O focus-out is the pointer leaving; ESC[I focus-in carries nothing.
            if (sb.Length == 2 && sb[0] == '[' && sb[1] is 'O' or 'I')
            {
                return sb[1] == 'O'
                    ? new ConsoleInputEvent(null, ConsoleKey.None, ConsoleModifiers.None) { PointerLeft = true }
                    : default;
            }

            // CSI sequences: \e[ ...
            if (sb[0] == '[' && TryParseCsiKey(sb, out var csiKey, out var csiMods))
            {
                return new(null, csiKey, csiMods);
            }

            // SS3 sequences: \eO{P|Q|R|S} → F1-F4
            if (sb[0] == 'O' && sb.Length == 2)
            {
                var ss3Key = sb[1] switch
                {
                    'P' => ConsoleKey.F1,
                    'Q' => ConsoleKey.F2,
                    'R' => ConsoleKey.F3,
                    'S' => ConsoleKey.F4,
                    _ => ConsoleKey.None,
                };
                if (ss3Key != ConsoleKey.None)
                    return new(null, ss3Key, ConsoleModifiers.None);
            }
        }

        // No bytes followed ESC → bare Escape key
        if (sb.Length == 0)
        {
            return new(null, ConsoleKey.Escape, ConsoleModifiers.None);
        }

        return default;
    }

    /// <summary>
    /// Converts a raw stdin byte to a <see cref="ConsoleKey"/> with <see cref="ConsoleModifiers"/>.
    /// Uppercase letters produce Shift, Ctrl+letter (0x01-0x1A) produces Control.
    /// </summary>
    /// <summary>
    /// Tries to parse a CSI sequence from the buffer (including final byte as last char).
    /// Buffer format: [ params final — e.g. "[A", "[1;5A", "[3~", "[3;5~".
    /// Modifier parameter: 2=Shift, 3=Alt, 4=Shift+Alt, 5=Ctrl, 6=Ctrl+Shift, 7=Ctrl+Alt, 8=Ctrl+Shift+Alt.
    /// </summary>
    private static bool TryParseCsiKey(StringBuilder sb, out ConsoleKey key, out ConsoleModifiers modifiers)
    {
        key = ConsoleKey.None;
        modifiers = ConsoleModifiers.None;

        if (sb.Length < 2)
            return false;

        var final = sb[^1];
        var param = sb.ToString().AsSpan(1, sb.Length - 2); // between '[' and final byte

        // Extract optional modifier after ';': e.g. "1;5" → n=1, mod=5
        var semiPos = param.IndexOf(';');
        if (semiPos >= 0 && int.TryParse(param[(semiPos + 1)..], out var mod))
        {
            if ((mod - 1 & 1) != 0) modifiers |= ConsoleModifiers.Shift;
            if ((mod - 1 & 2) != 0) modifiers |= ConsoleModifiers.Alt;
            if ((mod - 1 & 4) != 0) modifiers |= ConsoleModifiers.Control;
            param = param[..semiPos];
        }

        // Letter final byte: arrow keys, Home, End
        if (final is >= 'A' and <= 'D' or 'H' or 'F')
        {
            key = final switch
            {
                'A' => ConsoleKey.UpArrow,
                'B' => ConsoleKey.DownArrow,
                'C' => ConsoleKey.RightArrow,
                'D' => ConsoleKey.LeftArrow,
                'H' => ConsoleKey.Home,
                _ => ConsoleKey.End,
            };
            return true;
        }

        // CSI Z final byte: back-tab (Shift+Tab). Standard: \e[Z.
        // Some terminals also emit \e[1;2Z explicitly with the Shift modifier param.
        if (final == 'Z')
        {
            key = ConsoleKey.Tab;
            modifiers |= ConsoleModifiers.Shift;
            return true;
        }

        // Tilde final byte: ESC [ n ~ or ESC [ n;mod ~
        if (final == '~' && int.TryParse(param, out var n))
        {
            key = n switch
            {
                1 => ConsoleKey.Home,
                2 => ConsoleKey.Insert,
                3 => ConsoleKey.Delete,
                4 => ConsoleKey.End,
                5 => ConsoleKey.PageUp,
                6 => ConsoleKey.PageDown,
                15 => ConsoleKey.F5,
                17 => ConsoleKey.F6,
                18 => ConsoleKey.F7,
                19 => ConsoleKey.F8,
                20 => ConsoleKey.F9,
                21 => ConsoleKey.F10,
                23 => ConsoleKey.F11,
                24 => ConsoleKey.F12,
                _ => ConsoleKey.None,
            };
            return key != ConsoleKey.None;
        }

        return false;
    }

    // Given a leading input byte, decodes the rest of the UTF-8 codepoint (if any) by
    // reading continuation bytes from the supplied stream, and returns the resulting Rune
    // iff it's a printable codepoint. ASCII control bytes (< 0x20 or 0x7F) and decode
    // failures return null so the caller falls back to the (ConsoleKey, ConsoleModifiers)
    // path. Internal-and-static so tests can drive it with a MemoryStream.
    internal static Rune? TryReadRuneFrom(int firstByte, Stream stdIn)
    {
        if (firstByte < 0)
        {
            return null;
        }
        if (firstByte < 0x80)
        {
            return (firstByte < 0x20 || firstByte == 0x7F) ? null : new Rune((char)firstByte);
        }

        // UTF-8 lead-byte shape: 110xxxxx → 1 cont, 1110xxxx → 2 cont, 11110xxx → 3 cont.
        int contBytes;
        if ((firstByte & 0xE0) == 0xC0) contBytes = 1;
        else if ((firstByte & 0xF0) == 0xE0) contBytes = 2;
        else if ((firstByte & 0xF8) == 0xF0) contBytes = 3;
        else return null; // bare continuation byte or 5/6-byte sequence — not valid UTF-8

        Span<byte> buf = stackalloc byte[4];
        buf[0] = (byte)firstByte;
        for (var i = 1; i <= contBytes; i++)
        {
            var b = stdIn.ReadByte();
            if (b < 0 || (b & 0xC0) != 0x80) return null; // truncated or not a continuation byte
            buf[i] = (byte)b;
        }

        return Rune.DecodeFromUtf8(buf[..(contBytes + 1)], out var rune, out _) == System.Buffers.OperationStatus.Done
            ? rune
            : null;
    }

    // Maps a single ASCII input byte to the (ConsoleKey, ConsoleModifiers) pair the
    // rest of the input pipeline expects. Shifted-symbol bytes (e.g. '!', '@', '_', '<')
    // resolve to the unshifted ConsoleKey + ConsoleModifiers.Shift so that
    // InputKeyCharMapping.ToChar can recover the original character on a US layout.
    internal static (ConsoleKey Key, ConsoleModifiers Modifiers) ByteToConsoleKey(int b) => b switch
    {
        >= 'a' and <= 'z' => ((ConsoleKey)(b - 'a' + 'A'), 0),
        >= 'A' and <= 'Z' => ((ConsoleKey)b, ConsoleModifiers.Shift),
        >= '0' and <= '9' => ((ConsoleKey)b, 0),
        // NO '\b' case: 0x08 falls through to the Ctrl+letter range below, where it is Ctrl+H. A special case
        // here used to claim it as Backspace, which made Ctrl+H the ONE letter in 0x01..0x1A that an app could
        // not bind -- the binding looked broken with nothing wrong at the call site. Nothing is lost: a
        // terminal sends DEL (0x7F) for the Backspace KEY, which the line below has always handled, and that
        // is the byte every Backspace handler in this library actually receives.
        '\t' => (ConsoleKey.Tab, 0),
        '\r' or '\n' => (ConsoleKey.Enter, 0),
        ' ' => (ConsoleKey.Spacebar, 0),
        0x7F => (ConsoleKey.Backspace, 0), // terminals send DEL (0x7F) for Backspace key
        // Shifted digit row (US layout): the byte already carries the shifted character,
        // so we report the underlying digit key plus the Shift modifier.
        '!' => (ConsoleKey.D1, ConsoleModifiers.Shift),
        '@' => (ConsoleKey.D2, ConsoleModifiers.Shift),
        '#' => (ConsoleKey.D3, ConsoleModifiers.Shift),
        '$' => (ConsoleKey.D4, ConsoleModifiers.Shift),
        '%' => (ConsoleKey.D5, ConsoleModifiers.Shift),
        '^' => (ConsoleKey.D6, ConsoleModifiers.Shift),
        '&' => (ConsoleKey.D7, ConsoleModifiers.Shift),
        '*' => (ConsoleKey.D8, ConsoleModifiers.Shift),
        '(' => (ConsoleKey.D9, ConsoleModifiers.Shift),
        ')' => (ConsoleKey.D0, ConsoleModifiers.Shift),
        '-' or '_' => (ConsoleKey.OemMinus, b == '_' ? ConsoleModifiers.Shift : 0),
        '+' or '=' => (ConsoleKey.OemPlus, b == '+' ? ConsoleModifiers.Shift : 0),
        '.' or '>' => (ConsoleKey.OemPeriod, b == '>' ? ConsoleModifiers.Shift : 0),
        ',' or '<' => (ConsoleKey.OemComma, b == '<' ? ConsoleModifiers.Shift : 0),
        '/' or '?' => (ConsoleKey.Oem2, b == '?' ? ConsoleModifiers.Shift : 0),
        '\\' or '|' => (ConsoleKey.Oem5, b == '|' ? ConsoleModifiers.Shift : 0),
        ';' or ':' => (ConsoleKey.Oem1, b == ':' ? ConsoleModifiers.Shift : 0),
        '\'' or '"' => (ConsoleKey.Oem7, b == '"' ? ConsoleModifiers.Shift : 0),
        '[' or '{' => (ConsoleKey.Oem4, b == '{' ? ConsoleModifiers.Shift : 0),
        ']' or '}' => (ConsoleKey.Oem6, b == '}' ? ConsoleModifiers.Shift : 0),
        '`' or '~' => (ConsoleKey.Oem3, b == '~' ? ConsoleModifiers.Shift : 0),
        >= 0x01 and <= 0x1A => ((ConsoleKey)(b - 0x01 + 'A'), ConsoleModifiers.Control),
        _ => (ConsoleKey.None, 0),
    };
}
