# Changelog

Release notes for Console.Lib, one entry per `Major.Minor`, newest first.

The version NUMBER is not here: it lives in `src/Directory.Build.props` (`VersionMajorMinor`), and the
build job reads that property back rather than restating it, so a package can never declare a version
this file disagrees with. Bump it there and add the entry here, in the same commit.

Breaking changes carry their migration steps in [MIGRATION.md](MIGRATION.md); this file says what
changed and why.

## 7.4

**imgcat: a split opens where the caller's keyboard is, or not at all.** Starting imgcat takes seconds on a busy machine, and Windows
Terminal splits the tab the person has gone to by then.

- `--pane --if-focused <file>` splits only while the file says `focused`, read right before the split; else the exit code is 3 and no split
  opens. The next `--pane` replaces the list of images, so the caller passes them again.
- `--pane` prints `split` where it opened one, and `--close` closes this pane's viewer (4 where none is open).

Later in 7.4, the places that take words from elsewhere:

- `MarkdownOutput.LoadLocalImage` fetches nothing over the network, as its description says: on Windows a picture that a document names by
  a UNC path (`\\server\share\a.png`) or a device path shows its alt text. One beside a document that itself lies on a share is still read.
- `CellLayout` draws a `Content.Text`, and a field's value and placeholder, as words: a control character in them is a blank, so an escape
  sequence, a tab or a new line in a title is not acted on. What the node states itself (its colours, its weight, its `LinkHit`) is as
  before.
- `MarkdownRenderer`, and with it `MarkdownWidget` and mdcat, does the same with a document: every escape in what it gives is its own. Line
  ends and tabs are read as before.
- `Osc8.Open` percent-encodes a control character in a link's target, so whatever a document names there is one link's target.
- The widgets that draw a line by themselves do it as well: `TextBar` (both texts), `TextInputBar` (label and value), `TextArea`, the
  headers of `ScrollableList` and `TreeView`, `SoftText` (a span's look is its `Style`), a menu without a panel (`MenuBase`), and imgcat's
  status line. A new line in a bar's text is a blank of that bar.
- `TextArea` draws a tab of a document as the four cells that its caret and its click mapping count, so the text after it stands where
  the caret goes. Before, a tab took none in a buffered terminal.

## 7.3

**A text field inside a disabled node is disabled with it, as DIR.Lib 14.7 has it on pixels.** Takes SharpAstro.DIR 14.7.

- `CellInputSurface` registers no field for a `Content.TextInput` under `.Disabled(reason)`, its own or a container's: no press, Tab,
  shortcut or `FocusOnOpen` gives it the keyboard, and one that had the keyboard gives it up after that frame. Before, it could be
  typed in. What it registers instead names the field (`ClickableRegion.DisabledField`), so one whose `FocusOnOpen` was answered does not
  take the keyboard again when it is enabled. It marks the nodes it painted with `ArrangedNode<T>.IsDisabled`, so a shortcut inside a
  disabled container does not fire.
- `CellLayout` draws such a field at rest (no caret, no selection) in `TextInputColors.DisabledOver`'s colours; over the terminal's
  own background, whose colour is not known, its fill stays and only its text is dimmed. The text and icons of a disabled node are
  drawn as before: nothing else is dimmed on a cell surface.
- `CellLayout.HitTest` no longer runs the click of a node that is disabled or stands in one that is (it still returns its hit). A
  press with no hit of its own on a disabled field, or anywhere in a container that has a `DisabledReason`, returns a `ChromeHit`
  and runs no click of the row behind it. `CellLayout.TextInputs` leaves a disabled field out.
- `CellLayout.HitTest` clips to `Scroll` viewports, as `Paint` does: a node scrolled out of view takes no press from what is
  visible where its arranged rect lies.

## 7.2

**Dependencies only: SharpAstro.DIR 14.5, SharpAstro.Fonts 3.2 and the Codecs packages at 4.7.** Fonts 3.2's
`SmoothRasterizer` is an adapter over SharpAstro.Raster's `PolygonRasterizer` (SharpAstro/Fonts.Lib#54), so text, colour
glyphs and icons are drawn by the one scan converter the org keeps; it needs Raster 4.7, and Codecs, Svg and Vector move
with it under the transitive pinning. Fonts.Lib measured 8 of 654,468 covered glyph pixels one level off over 3,014
glyphs, every bitmap the same size and place.

## 7.1

CellMeter, background track, TrueColor: a label or marker cell on the fill's edge (cell whole, rest above 0, track and fill both stated) takes the track mixed toward the fill by the eighths covered (`RGBAColor32.Mix(track, fill, rest / 8f)`) as its background, one rule for both. A label's ink is judged on that mix (4.5:1); a marker keeps the caller's colour at 3:1 on it, else the more contrasting of black and white.

Why: the glyph there takes the place of the eighth block, so the colour has to carry the edge. The owner saw 22 % and 12 % drawn as two cells and one.

Unchanged, byte for byte: Sgr16 (a mix is none of the 16 slots and would be snapped, so the half rule stays), None, the Shade track, and every cell off the edge.

First consumer: sebgod/claude-statusline, which pins 6.1.3691 and so crosses 7.0's break to take it.

## 7.0

**Console.Lib takes SharpAstro.DIR 14.0, and the raster types come from SharpAstro.Raster.** Breaking: `RgbaImage`, `RGBAColor32` and
`ContentTransform` are no longer DIR.Lib's. They live in `SharpAstro.Raster` (namespace `SharpAstro.Raster`), which DIR.Lib's package
brings, and Console.Lib's public API takes and returns them (`VtStyle`, `MarkdownTheme`, `TerminalPalette`, `CellMeter`,
`CellWireframe`, `SixelRgbaImageRenderer : RgbaImageRenderer`) (#151).

- The `SharpAstro.DIR` and `SharpAstro.DIR.Debug` pins move to 14.0.*. 14.0 is built on Codecs 4.0 and Fonts.Lib 3.0, and carries
  DIR.Lib#435's text-selection fix. Every SharpAstro codec package is at 4.1.* (`SharpAstro.Codecs` is the one pinned here) and Fonts at
  3.0.*: a 3.x Raster beside Codecs.Abstractions 4.x defines `RGBAColor32` twice (CS0433).
- This repo took the types with one project-level `<Using Include="SharpAstro.Raster" />` per project (Console.Lib, its tests, ImgCat,
  MathPerf) rather than a `using` in each file. Two spellings of `DIR.Lib.RGBAColor32` (`SixelEncoderTests`, `MarkdownRenderer`) became
  `RGBAColor32`.
- A Console.Lib 6.x does not load beside DIR.Lib 13 or 14, so pilot, tianwen, LALR.CC and the apps take 7.0 together with DIR.Lib 14.0.
  See [MIGRATION.md](MIGRATION.md).

## 6.6

**The left and right triangles and the text cursor are characters every terminal font has.** Of Cascadia Mono, Cascadia Code,
Consolas, Lucida Console and Courier New, only the two Cascadias have U+25C0 and U+25B6, and none has U+2336, so a terminal on
another font showed a substitute or a box. `CaretLeft` and `CaretRight` are now U+25C4 and U+25BA, and `IBeam` is a capital I
(#103). The menus' marker and the tree's fold mark drew the same triangle and follow. `Pointer` had U+25BA and is now U+00A4, a
ring with four rays. A test that reads one of these characters from the screen needs the new one.

## 6.5

**The wireframe checks know a scroll viewport.** `EmptyRows` no longer reports a scrolled area that is taller than the lines it holds
now, nor a filled container with such an area inside: the room is for what it scrolls (#78). `EmptyRows` and `SolidStrip` no longer
judge a card that a scroll viewport cuts: the rest of what it holds is in the rows that are not shown (#108). An empty bar or a
half-empty card inside the viewport is still a finding. New on `CellFact`: `Scrolls` and `RowsCut`.

**A build from source takes `SharpAstro.AppShell` from its sibling clone** when that is there (`UseLocalAppShell`), as it takes DIR.Lib
and the codecs. It was always the package, so tianwen built against the siblings ended with two builds of AppShell and failed (#143).
The published package is as before.

## 6.4

**New: `SixelStrips.Encode`**, a picture as sixel in close to true colour. It returns one sixel image for each row of terminal
cells, each with 255 colours of its own, and dithers the rest. It is what imgcat 6.2 did for itself, now public.

**Photographs in Markdown keep their colours** (mdcat, `MarkdownRenderer`, `MarkdownWidget`). They went through `SixelEncoder`,
which keeps the 255 most frequent colours: a star field came out with no stars in it. They go through `SixelStrips` now.
`RenderLines` therefore returns **one line for each row of cells** of a Sixel image, as it always did for sextants and half
blocks, where it used to return one line for the whole image. Code that counted on the single line has to change; code that
prints the lines does not. Display math is as it was, byte for byte.

`MarkdownWidget` shows a Sixel image whole, scrolls and clips it by rows, and clears what stood beside it. The lines after an
image used to be drawn over all but its first row. Under `EnableCellBuffer` a Sixel image written as text is still not shown,
since a cell cannot hold one, but its data no longer lands in the cells as text.

The strips are worked out side by side, from tables that are rented: 12 ms for a 1800x780 view of a star field on 16 cores
and 40 ms on one, where imgcat 6.2 took over 100, and 7 MB allocated, most of it the result, where that took 159. That is a
redraw in the viewer; printing one picture from a fresh start takes as long as before, since most of that is not encoding.

## 6.3

Closes #144. Pins DIR.Lib 12.2 (a floor: the renderer reads `MdLink.IsAutolink`).

A bare `http://`, `https://` or `www.` address in Markdown is a link in the terminal (OSC 8, underlined, link-coloured) and
reads once, where it used to read as `https://example.com (https://example.com)`. A `[label](url)` link keeps its dim `(url)`.
Line breaks and table column widths are what they were for the address as text.

The text after a link, inline code, inline math or an image name in a heading, a table header or a `[text]{color}` span keeps the
style it had before: `RenderMdInlines` restates the span's pen after the full reset those write. It had been drawn plain.

## 6.2

**New tool: `SharpAstro.Imgcat`** (`src/ImgCat`, command `imgcat`), the sibling of mdcat for images. It prints images, shows
them full window (`--view`) or in a Windows Terminal split (`--pane`), where a viewer that is open takes over what later calls
send. The viewer zooms and pans, flips between images (those of one size keep zoom and place, to compare them) and reads a file
again when it changes. [src/ImgCat/README.md](src/ImgCat/README.md) has the rest.

The library's public API does not change. New and internal, for the tool: `ImageResampler` (a part of an image at a zoom) and
`SixelQuantizer`, which chooses a palette before `SixelEncoder` does. The encoder keeps the 255 most frequent colours, which in
a photograph are all background. The 255 are a limit of one sixel image and not of the screen, so imgcat sends a picture as one
image for each row of cells, each with a palette of its own: 5,992 colours instead of 255 on a 1800x780 view of a star field.

## 6.1

Closes #141. `TerminalPalette.FromEnvironment()` no longer falls back to the nominal CGA colours where it cannot tell
the terminal's palette (not Windows, not in Windows Terminal, an inherited `WT_SESSION`, no `WT_PROFILE_ID`, no
settings file, settings that cannot be read). It returns Windows Terminal's Campbell 16 colours as a guess, with
`Foreground` and `Background` still null (dark or light is not known), the new source
`TerminalPaletteSource.Assumed` and a `Description` that starts `not known: `, gives the reason and says Campbell's
16 colours are assumed. Why Campbell: its better text colour on yellow, green and red (black, black, white) is the
majority answer of Windows Terminal's built-in schemes, while the nominal yellow (#AA5500, a brown) gave the
minority one, so `CellMeter` wrote a white label on a yellow the terminal draws as #C19C00 (white 2.3:1, black 7.5:1).

This adds public API (`TerminalPaletteSource.Assumed`, the last member, value 3; the others keep 0, 1 and 2) and
changes what is painted: a label on yellow turns from white to black (`97;43` becomes `30;43`), in status lines
and in full-screen apps whose terminal answers nothing. Code that tests `Source == Nominal` to mean "not known" must
also test `Assumed`.

Not changed: `TerminalPalette.Nominal`, a viewport given no palette (still nominal), the escapes written (an escape
names a slot; only the colour judged changes), and `FromReplies` (a slot the terminal did not answer stays nominal).

## 6.0

**The packages move under the `SharpAstro.` prefix** (SharpAstro/.github#20), on DIR.Lib's own move. Only the
package ids change: the assemblies, the csproj files and the namespaces (`Console.Lib`, ...) are the same, and the
code is 5.54's. `Console.Lib` is now `SharpAstro.Console`, `Console.Lib.Debug` `SharpAstro.Console.Debug`,
`Console.Lib.Inspector` `SharpAstro.Console.Inspector` (command still `console-inspector`) and `mdcat`
`SharpAstro.Mdcat` (command still `mdcat`). The dependency moves from `DIR.Lib` 11.138 to `SharpAstro.DIR` 12.0
(12.0.14821, which is DIR.Lib 11.140 under its new id), and the twin from `DIR.Lib.Debug` to `SharpAstro.DIR.Debug`.
The old ids are deprecated on nuget.org. It is a major release because a graph holding an old id beside a package
that depends on the new one restores the same assembly twice; [MIGRATION.md](MIGRATION.md) has the port.

## 5.54

Fix; closes #47. A non-BMP glyph is two cells (high half, low half), and the diff compares cell by cell, so a
glyph changing to one with the same high half (U+1F4CB to U+1F534) went out as a lone low surrogate, which a
terminal draws as a replacement character; the mirror (U+1F4CB to U+1F0CB) went out as a lone high half. A run
in `CellBuffer.Flush` now never starts or ends inside a surrogate pair: a run starting on a low half is widened
back to its high half, one ending on a high half is widened forward to its low half. Widening stays inside the
row, needs the same pen, bold, reverse and link, and never reaches into an Image cell; the re-sent clean cell is
counted in the return value but is not Opaque. A host's blank-frame workaround for this (pilot PIL1025) is no
longer needed. New tests in `CellBufferTests`: both halves, a pair after unchanged text, a pair beside a changed
BMP cell, the widened start in `LastFlushRuns`, and no joining across rows.

## 5.53

Additive; closes #129.

TianWen's live-session progress row and Az/Alt gauge rows sit in a `ScrollableList`, whose rows painted their Fill leaves with `drawFill: null`, so a `CellMeter` or `CellGauge` in a row stayed blank unless the host ran its own paint pass over the list's geometry.

- **Shape:** `IRowLayout.PaintFill(ITerminalViewport, Layout.Content.Fill, Rect<int>, in RowContext)` and the same on `ITreeNode<TSelf>`, both default interface members that paint nothing. `ScrollableList` and `TreeView` call it once per Fill leaf of each visible row, with the `RowContext` the row was built with; leaves are told apart by `fill.Key`.
- **Clip:** the rect is viewport-relative and clipped to the row's content (the tree's: the slice after indent and twirl), never the scrollbar column, because `CellMeter` and `CellGauge` clip to the viewport only. A hidden or scrolled-out row is not called.
- **ColorMode.None:** the cursor row's text stays reverse video; the Fill's cells are not reversed (a reversed full block would read as empty).
- A row with no Fill leaf paints as before and is never called.
- A base record implementing `IRowLayout` (or `ITreeNode`) needs `public virtual void PaintFill(...) { }` so derived records can override it; a derived class's public method does not implement the interface default by itself.
- Tests: `ScrollableListRowFillTests` and `TreeViewRowFillTests` (meter and gauge at widths 24 and 80, the scrollbar column with an overflowing Fill, scrolled-out and collapsed rows, plain rows, `ColorMode.None`).

## 5.52

Not purely additive: the painted marker colour of a meter (label or not) changes where its fallback would have been the label's colour (the Shade notch test flips black to white); no other 5.51 golden cell changed, the capture gained rows for the Shade track's markers on the fill. Closes #134. A pace marker on the fill never takes the colour a label on that fill takes. The marker keeps the caller's colour at 3:1 or better, as before; under 3:1 its fallback leaves out the label's colour on that fill, as `LabelInk` resolves it for a fill cell whether or not a label is drawn, so the marker's colour does not depend on the label.

- **Shade track:** the fallback is the most contrasting of fill, track, black and white that is not the label's colour (the next best, even when under 3:1). **Background track:** the fallback is the track colour as before when the caller's colour fails 3:1, unless that is the label's colour on the fill; then the more contrasting of black and white that is not.
- Why: a marker in the label's colour beside it reads as a second item, "55%" then the bar, not a mark on the bar. On Windows Terminal's Campbell, yellow is #C19C00, where white has 2.3:1 and black 7.5:1; a white marker used to fall back to black, beside the black label. It now stays white.
- A meter with no label: its marker's fallback changes too, where it would have been the colour a default label takes there (the label colour is resolved either way). Where that colour does not arise, it paints as 5.51.
- Tests: `CellMeterPaletteTests` on Campbell under Sgr16 (white on yellow with and without a label, green and red keep white, a passing black marker keeps its colour, fills where only the label's colour reaches 3:1, the Background track with a black track); `CellMeterLabelTests` Shade notch test now expects white; the capture lists each Shade marker on the fill.

## 5.51

Additive. The terminal's own colours, so 16-colour contrast is judged on what the terminal shows rather than on the nominal VGA colours. Windows Terminal's Campbell shows SGR 33 as #C19C00, where black text (slot Black, #0C0C0C) has 7.5:1 and white (slot BrightWhite, #F2F2F2) 2.3:1, not the nominal #AA5500, where it has 4.0:1, so a `CellMeter` label on a yellow fill was white and is now black. A viewport that knows no palette judges exactly as 5.50 did: the golden captures are unchanged.

- New dependency: **SharpAstro.AppShell 1.9.\*** (pure managed, AOT and trim friendly; its one dependency, Microsoft.Extensions.Logging.Abstractions, already came through DIR.Lib). Console.Lib reads only `DesktopAppearance.Mode` from it, for a Windows Terminal scheme pair that follows the system's light/dark mode.
- `TerminalPalette`: the 16 colours, the default foreground and background (null where not known), `Source`, a `Description` for an app's log, and `Shown(color, mode)`, the colour the terminal draws for a colour written in a mode. `TerminalPalette.Nominal` is the old assumption.
- Where a palette comes from:
  - **Asking the terminal.** `VirtualTerminal.InitAsync` sends OSC 10, 11 and 4 (all 16) in the round trip it already made for DECRQM and DA1, and reads to the end of DA1's own reply rather than to the first `c`, since an answer such as `rgb:cccc/cccc/cccc` has `c` as a hex digit. A terminal answers in order and leaves unanswered what it does not know, so DA1 still comes last. Windows Terminal 1.25 answered all 18 on 2026-12-12, and DA1 still parsed: truecolor and Sixel as before. Checked on Linux on 2026-12-12 as far as the read goes: under a pty (WSL Ubuntu, .NET 10) `Console.ReadKey(true).KeyChar` returns the ESC of an `ESC ]` OSC reply, its BEL, and the ESC of the DA1 reply `ESC [ ? 64 ; 1 ; 4 c` intact, so the DA1 end is matched there. A real Linux terminal emulator and macOS were not tried, and neither was a terminal that answers only some of the 18. `VirtualTerminal.Palette` has the result.
  - **`TerminalPalette.FromEnvironment()`**, for a program that cannot ask because its input and output are pipes (a status line under Claude Code; asking through the console would put the answer in its parent's input). Under Windows Terminal (`WT_SESSION`, `WT_PROFILE_ID`) it resolves the tab's profile scheme the way the terminal does: the profile's `colorScheme`, else `profiles.defaults`', else the built-in profile's, else Campbell; a `{ "light", "dark" }` pair by the terminal's theme (`theme`, else the built-in "dark"; "system" by AppShell's desktop mode, unknown taken as light); the user's scheme over the built-in one colour by colour, read from `defaults.json` in the terminal's package (found with `GetPackagesByPackageFamily` and `GetPackagePathByFullName`); the profile's own `foreground` and `background` over the scheme's. Anything else is `Nominal`, with the reason in its description. About 2 ms a call. `VirtualTerminal` falls back to it when the terminal does not answer, and stays `Nominal` when output is redirected (it asks nothing and a file has no palette). `FromEnvironment` returns `Nominal` when `TERM_PROGRAM` is set, since `WT_SESSION` is inherited by another terminal host started from a tab (VS Code) whose scheme is its own; a host that does not set it is not caught. The probe turns on VT output processing first on Windows, and once a first reply byte has arrived waits up to 500 ms of silence (not 100) for the rest. The wait for that first byte is still about 100 ms, kept short so a console that answers nothing delays start-up no longer than before; over ssh or tmux with a round trip above that, the answers arrive after the read gave up and are read as typed keys.
- `ITerminalViewport.Palette`, a default interface member returning `Nominal`, so every existing implementer compiles and paints as before. `TerminalViewport` forwards its parent's; `LineViewport` takes one in a new three-argument constructor (the 5.50 two-argument one stays).
- `CellMeter` writes 16-colour escapes by the nominal colours as before (an escape names a slot) and judges every contrast on the palette's colours. On the shade track, where a marker or label sits on the terminal's own background, it now judges them when the palette knows that background: a marker under 3:1 takes the most contrasting of the track colour, black and white, and a label under 4.5:1 the most contrasting of the fill, the track, black and white. This answers 5.50's open question about the unjudged track label (the 4.44:1 of #C4502F on #FAFAFA): judged once the background is known, unjudged as before when it is not.
- Not in it: a 256-colour mode, the console's own colour table (`GetConsoleScreenBufferInfoEx`; under Windows Terminal it is ConPTY's, not the scheme), and `COLORFGBG`, which gives a light or dark hint only. Not followed from Windows Terminal's settings: `unfocusedAppearance`, transparency and background images.
- Tests: `TerminalPaletteTests` (colour specs, the answers Windows Terminal gave, BEL and ST, other and unfinished OSCs, the DA1 end, reading past a hex `c`, and the settings: no scheme, profile over defaults, a built-in profile, the light/dark pair across seven theme and desktop cases, layering, the profile's own colours, the legacy layout, missing built-ins, an unknown profile or scheme, and this machine under Windows Terminal), `CellMeterPaletteTests` (the label on Campbell's yellow, truecolor unaffected, the shade track's label and marker on a known light and dark background, the palette through `LineViewport` and `TerminalViewport`).

## 5.50

Additive; closes #130. What an app needs to build its own line (a status line, a log line) on Console.Lib rather than paint a screen: the owner's Claude Code status line ([sebgod/claude-statusline](https://github.com/sebgod/claude-statusline)) is the first such consumer. With no label and the background track, `CellMeter` paints exactly what 5.49 painted: the 5.49 `Paint` overload is kept, and `Golden/CellMeter.capture.md`'s 5.49 sections are unchanged.

- `CellMeter` label (#130): `Label(string?)` and `LabelStyle(VtStyle)` on the widget, and a `Paint` overload taking `label`, `labelStyle` and `trackForm`. The label starts on the bar's first cell, goes just past the marker when the marker is inside that span, and is not drawn where it fits nowhere clear of the marker, nor when it is longer than the bar or has a character not one column wide. Each label cell keeps what lies under it (fill where the fill covers half the cell, else track), and its text is the label style's colour at 4.5:1 against that, else the most contrasting of fill, track, black and white, judged on the colours the terminal shows. No bold. #130's third placement rule, "directly before the marker", cannot hold once the first has failed (the marker is inside the first span, so no span ends before it), so there is no code for it.
- `CellMeterTrack.Shade`: the track as ░ in the track colour on the terminal's own background, the fill's edge as a quarter shade ░ ▒ ▓, and no background colour except under a marker or label on the fill, so the bar reads on dark and light palettes in the theme's 16 colours. Its labels sit on whole fill cells, else in the track one plain ░ in, else touching the fill's edge, in the track colour on the track. The 4.5:1 guarantee of the label text holds on the background track and on the fill under `Shade`; a label in a `Shade` track is in the track colour on the terminal's own background, which is not judged (the golden records #c4502f on #fafafa at 4.44:1 in the light TrueColor palette, accepted). The status line's usage bars, moved in.
- `LineViewport`: a one-row `ITerminalViewport` that collects what is painted as a string, written left to right.
- `VtText`: `RuneWidth`, `Width` and `Clip` for text that carries its own escapes. Escapes (CSI, OSC, DCS and the other string escapes, short escapes) and controls take no columns; East Asian Wide and Fullwidth characters take two (Unicode 15.1, checked against Python 3.13's `unicodedata`), combining marks, format characters and variation selectors none. `Clip` cuts on a character boundary outside any escape, adds the ellipsis, and closes a style or an OSC 8 link open at the cut.
- `Osc8` is public. `VtStyle.BoldOn` and `BoldOff` sit beside `ReverseOn` and `ReverseOff`.
- Not in it: a 256-colour `ColorMode`, and bold or reverse as `VtStyle` fields. Bold and reverse are pen attributes here (`Cell.Bold`, `Cell.Reverse`), not colours, so they stay out of the colour pair; a 256-colour mode would need `CellBuffer` to parse `38;5;N` back into a pen, and the first consumer has its fixed colours as exact RGB values, which `TrueColor` writes.
- Tests: `CellMeterLabelTests` (fill only, track only, straddling, the marker, 0 and 100 %, too narrow, wide characters, the 4.5:1 fallback under Sgr16 and TrueColor, null, empty and absent labels agreeing, the widget, and the shade track's glyphs, marker and label placement), `VtTextTests`, `LineViewportTests`, and two capture sections: labels at 12 and 40 cells in Sgr16 and TrueColor in a dark and a light palette, each label cell's contrast listed and held to 4.5:1, and the shade track as the status line draws it.

## 5.49

Additive; closes #127.

- `CellMeter`: a cell progress bar (a fraction over a width, the edge rounded to an eighth block, fill and track as separate caller styles) with an optional pace marker drawn as a heavy bar on its own cell. One static `Paint` serves a Layout Fill leaf and the widget.
- `CellGauge`: the zero-centred variant for a signed value, a needle left or right of a centre tick on a track (TianWen's polar-alignment gauge), painted the same two ways.
- The eighth-block helper `CellLayout.PaintFill` now calls is shared with `CellMeter`.
- `CellMeterCaptureTests` composes Claude Code's /usage screen and TianWen's Az/Alt gauge rows at 40 and 100 cells in Sgr16 and TrueColor, measures fill, track, marker and text contrast from the recorded cells, and keeps the capture as `Golden/CellMeter.capture.md`.

## 5.48

Additive. SharpAstro/DIR.Lib#406 (DIR406): no CopyReserve column on a cell grid, and `IsHoverRow` counts as a row scope.

- Pins DIR.Lib and DIR.Lib.Debug at 11.138.14491 (from 11.119.12211).
- `CellLayout.HiddenByReveal` pushes a row scope for a node with DIR.Lib 11.137's `Node.IsHoverRow`, as DIR.Lib's `LayoutDamage` and `PixelWidgetBase` do: a `RevealOnRowHover` child of an `HStack(...).HoverRow()` paints and presses only while the pointer is anywhere inside that container. Paint, Declare and HitTest follow, as they share the rule.
- A terminal draws no Copy marker (closes #125): a Markdown code block built by `Builder.Markdown` with `MarkdownStyle.OnCopy` set keeps its full width on the cell surface, cuts a long line at the same column as with `OnCopy` null, and no cell hit-tests to a `markdown-copy` button, at rest or hovered. Pinned by `CellLayoutMarkdownCopyTests`.

## 5.47

Additive. SharpAstro/DIR.Lib#270 part 5: one editor for pixels and cells.

- Pins DIR.Lib and DIR.Lib.Debug at 11.119.12211 (from 11.118): the piece-tree `TextBuffer` under `TextEditorState`.
- New `TextArea.Editor`: the widget draws and edits DIR.Lib's `TextEditorState`, the state `TextEditorRenderer` draws in a window, so a document is one state in a window and in a terminal and a consumer needs no GUI-or-TUI branch.
  - Only the rows on show are read from the buffer, so a long document costs a screenful a frame.
  - Keys go through the editor's own handling: Shift extends a selection, Ctrl+Backspace deletes a word, Ctrl+Z and Ctrl+Y undo and redo, Ctrl+A selects all, and Tab is still four spaces.
  - A press places the caret and a drag with the primary button held selects.
  - A selection is drawn in reverse video, with a reversed space where it runs past a line break.
  - The block caret and the caret mode (`Caret`) work as for a `TextAreaState`, with the same cell accounting (a tab is four cells, a surrogate pair one).
  - Rows are logical lines, not soft-wrapped. `Editor` wins over `State` when both are set.
- `TextAreaState` is `[Obsolete]`, superseded by `TextArea.Editor`. It still works, and `TextArea` still draws it; a major release removes it. LALR.CC's TUI is its one consumer and moves to the editor in its own change.
- Tests: `TextAreaEditorTests` cover the gutter and the caret cell, a selection over a line break, keys (typing, Enter, Tab, undo, redo, Shift selection, Backspace over a selection), a press and a drag, the caret mode past a tab, the screenful around the caret in a 100 thousand line document, and the editor winning over a state.

## 5.46

- Pins DIR.Lib and DIR.Lib.Debug at 11.118.12191 (from 11.115). No break from 11.116..11.118.
- Fix: a one-row `Builder.Button` (or off `Builder.Chip`, or any bordered stack) draws its label, fill and hover fill, and no ring, closing the limit 5.44 named. DIR.Lib 11.118 gives a border its rect cannot hold around one cell back to the children on a cell grid and marks the node `ArrangedNode.BorderDropped`; `CellLayout` draws no ring for such a node. A button given three rows keeps its ring.
- `CellMeasureContext.IsCellGrid` is true, so the engine takes a node's `CellForm` on a terminal: `Builder.Segmented` now draws its one-row cell form (DIR.Lib 11.116, SharpAstro/DIR.Lib#299 and #301) instead of a track the cells cannot hold, and the border give-back above applies.
- `CellLayout.IconGlyph` gives DIR.Lib 11.116's two new kinds a glyph all five faces (Cascadia Mono, Cascadia Code, Consolas, Lucida Console, Courier New) carry, read from the fonts 2026-12-05: InPlay U+203A (apart from Pointer U+25BA and CaretRight U+25B6), Everything U+2211 (apart from List U+2261).
- Tests: `CellLayoutOneRowButtonTests`: `AStandardButtonOnOneRowStillDrawsOnlyItsRingKnownLimit` flipped to `AStandardButtonOnOneRowDrawsItsLabelAndNoRing`, and a three-row button that keeps its ring.

## 5.45

- Pins DIR.Lib and DIR.Lib.Debug at 11.115.11821 (from 11.111). No break from 11.112..11.115 beyond the fifteen
  new `IconKind` members below.
- `CellLayout.IconGlyph` gives each of the fifteen new kinds a glyph that Cascadia Mono, Cascadia Code, Consolas,
  Lucida Console and Courier New all carry (character maps read 2026-12-03): Desktop U+25AC, Laptop U+2584,
  Tablet U+25A0, Phone U+2590, Terminal U+00BB, Rotate U+21A8, Refresh U+2248, Pointer U+25BA, Copy U+00B6,
  Help U+00BF (not `?`, the placeholder), Link U+221E, OpenInWindow U+2557, Log U+2550, Canvas U+253C,
  Night U+25D8. The device four differ; Refresh/Rotate, OpenInWindow/OpenInPage (U+2192) and Night/ThemeDark
  (U+25CF) are kept apart. No emoji entries.
- Refused from DIR.Lib's `IconGlyphs.For` offers for font coverage: U+25AD, U+25AF, U+25AE, U+25A6 (Cascadia only),
  U+21BB, U+2316, U+2398, U+2370, U+27F3, U+26AD, U+29C9, U+2630, U+2605 (none of the five). U+25AC and U+00BB kept.
- Tests: `CellLayoutIconTests` pins each new glyph and the distinct pairs.

## 5.44

- Fix: a text or icon leaf too short for its border ring draws no ring. A leaf's content is drawn in its whole rect and the border after it, so a ring on fewer rows than a top line, a content row and a bottom line was drawn over the content. DIR.Lib's icon toggle is a bordered square of the theme's button height, one row in a pixel-authored tree, so pilot-tui's For you header showed its pin and open-in-page buttons as two empty arcs (`╭──╮`). Such a leaf now keeps its glyph, its fill and its hover fill: a one-row button, as a terminal bar draws one. The rule is the content row, not a row count: a leaf taller than its ring whose content row (from the text's vertical alignment, in the scroll-clipped rect) lands on a drawn ring line, such as a 3-row Near-aligned text leaf with a Top and Bottom border, loses its whole ring, all four sides, where 5.43 drew the ring over the text; a leaf whose content row is inside its ring is drawn as before. Only a leaf is fixed: DIR.Lib's bordered stacks (`Builder.Button`, Chip, Dropdown) on one row still draw their ring with no label, because the engine insets their children by the border and leaves them no row; that needs a DIR.Lib change.
- New: `CellIconStyle` and `ITerminalViewport.IconStyle` (a default member, `Plain`), settable on `VirtualTerminal` and forwarded by `TerminalViewport`. A host that knows its terminal draws emoji two cells wide sets `Emoji`, and the kinds a person presses in a bar take their emoji: the pin (both forms) 📌, open in page ↗️ and the bell 🔔. Every other kind keeps its plain glyph, as does an icon given fewer than two columns. The default is unchanged for every consumer.
- Tests: `CellLayoutOneRowButtonTests` (pilot's header at its 28-unit button height, plain and emoji, a pressed toggle's fill, a hovered ringed toggle keeping its hover fill, a Top-only ring on a two-row leaf by alignment, a kind with no emoji, a one-column icon, an icon with one visible column at the viewport edge, a three-row button that keeps its ring, a scroll cutting a ringed leaf's bottom row, the one-row `Button` limit pinned).

## 5.43

- Fix (pilot #1215): the wireframe's CutWithRoom no longer counts a container's own padding as room. It measured the room to a cut line's right up to its container's outer edge, padding included, so a line cut at a padded page's content edge reported the padding cell as free. The recorder now keeps each node's horizontal padding in cells (`CellFact.PaddingColumns`, mapped as the arrangement maps it: at most one column a side on a pixel-authored tree) and the room ends at the content edge. The columns the arrangement reserved for a declared right border are subtracted too (`CellFact.BorderColumns`: one on a pixel-authored tree, the rounded width on a cell-authored one, recorded whatever a scroll clip shows). pilot's 101-column docked pages (a page of 63 columns) cut their header lines there.
- Tests: `CellWireframeTests.LabelCutAtItsContainersPaddingIsNotCutWithRoom`, and `LabelCutShortOfItsContainersPaddingIsStillCutWithRoom` for the room before it, `LabelCutAtItsContainersRightBorderIsNotCutWithRoom`, `LabelCutAtAWideRightBorderOnACellTreeIsNotCutWithRoom`. Known limit: padding is recorded through the per-arrangement `IsPixelAuthored` guess, so a pixel tree with no Fixed extent arranged under its design units records the raw padding and the rule goes quiet there (a missed finding, never a false one).

## 5.42

- Fix (pilot #1071): the wireframe's SolidStrip rule no longer reports a one-row leaf that paints its own content on its own fill, such as a button group's icon segment. It asked whether a filled strip held content by its descendants only, so an icon leaf (fill and glyph on one node) read as an empty bar. It surfaced once DIR.Lib 11.112 gave an inset group's face its row in a terminal.
- Test: `CellWireframeTests.OneRowIconOnItsOwnFillIsNotASolidStrip`.

## 5.41

- DIR.Lib pin 11.110.11121 to 11.111.11211, in lockstep with DIR.Lib.Debug.
- Fix #116: a hovered row that is also the cursor's row keeps its selection. The cell painter resolves a node's fill as `FocusHoverBackground` (cursor's row and under the pointer), else `FocusBackground` / the focus ring, else `HoverBackground`, else `Background`, following DIR.Lib #349 and #350. `HiddenByReveal` treats `FocusHoverBackground` as a row scope.
- Test: `CellLayoutFocusHoverTests`, the four fill states.

## 5.40

- DIR.Lib pin 11.105.10381 to 11.110.11121, in lockstep with DIR.Lib.Debug.
- Fix #113 and #114: a `Builder.Modal` whose Top took its `NarrowForm` (`Builder.ConfirmChoices` narrow, DIR.Lib 11.109) is still modal on the cell surface. `CellInputSurface` matches the Top through `Node.IsArrangedFormOf`, so a press outside the card and Escape still dismiss. This settles DIR347:R1.4, the point DIR.Lib #347's review deferred to Console.Lib.
- Test: `CellModalRoutingTests.ATopThatTookItsNarrowFormIsStillModal` and the Escape twin.

## 5.39

- **DIR.Lib 11.105.** The cell painter takes DIR330's additions. `Content.Text.Weight`: a `Bold` text leaf is drawn in SGR
  bold, modelled by `CellBuffer` as a pen attribute beside Reverse; `Face` is ignored on purpose (a terminal has one face).
- **Row hover-reveal and selection on the cell surface.** `Node.RevealsOnRowHover` / `Node.IsSelected` follow DIR.Lib's own
  rule: a revealed node is shown only while the pointer is inside its nearest enclosing row (a node with a Hit, a
  HoverBackground or IsSelected), or always when that row is selected. Hidden means not painted, not recorded and not
  registered (regions, fields, shortcuts, list rows), and its room is kept, so nothing moves. One resolver,
  `CellLayout.HiddenByReveal`, serves `Paint`, `CellInputSurface.Declare` (its `Pointer`), `HitTest` (the asked cell is the
  pointer) and the wireframe recorder.
- **`IconKind.Spinner`** (DIR.Lib 11.105) paints as a still U+25DC `◜` arc glyph in `CellLayout`.
- **Tree-row ellipsis checked.** A long name in an Ellipsis `Node.Wrap` beside a trailing note ends in U+2026 at the cut,
  the note is painted whole, and `CellWireframe.CheckCells` reports nothing; pinned in `CellLayoutRowRevealTests`.

## 5.38

- **DIR.Lib pin moves from 11.90.8582 to 11.98.9901** (`DIR.Lib` and `DIR.Lib.Debug` in lockstep). 11.98 adds
  `Node.FocusRing` and moves Button, Chip, SplitButton and ToggleTile focus onto it. No cell snapshot changed with
  11.91 to 11.98: the repo keeps no snapshot baselines (its cell tests assert cells in code), and the pin commit
  touched no test file; the existing cell suites passed on 11.98 unchanged.
- **Fix: themed controls showed no focus in a terminal (#107).** `CellLayout.Paint` now draws `Node.FocusRing`. A pixel
  surface strokes the ring outside the node's edge; a cell surface has no room out there, so the ring is drawn inside
  the node's own cells: while the declared (or surface) list cursor is on the node's hit, **the ring colour becomes the
  node's fill**, as `FocusBackground` does. A node already filled in the ring's colour (an Accent button under the
  default `UiPalette.Focus`, which is Accent) would not change, so it **reverses** instead: the fill becomes whichever
  of black and white contrasts most. Text under a lit node keeps WCAG-AA (4.5:1) ink: its own colour when that reads,
  else the best of the node's own fill, white and black. Nothing is drawn for a disabled node (or one under a disabled
  ancestor, the pixel painter's rule), a ring with alpha 0 or width 0, or a cursor elsewhere; `FocusBackground` wins
  when both are set. `ResolveFill`, sub-cell fills and the cell wireframe read the same decision. Chip, SplitButton
  (each half lights alone) and ToggleTile are covered along with Button.

## 5.37

The cell half of two DIR.Lib releases. Pins DIR.Lib and DIR.Lib.Debug 11.90.8582 (was 11.86.8251). Additive.

- **Fix: the arrows could not get past a run of disabled rows taller than a scrolled list's viewport.** A scrolled
  stack lays out only the rows near its viewport, so such a run holds no row the cursor can take and the rows after it
  are not in the frame: Down was refused as if the list had ended. `CellInputSurface.RevealListEdge` (DIR.Lib 11.90's
  `IPixelWidget.RevealListEdge`) scrolls the farthest row it holds that way into view and answers whether the list
  moved; DIR.Lib's router asks it for a declared list and `MoveListCursor` asks it for the surface's own. At the real
  end of a list the key is still refused.
- **Twelve icon kinds had no glyph and drew as `?`**: the kinds DIR.Lib 11.88 and 11.89 added (a toast's Info, Warning,
  Error and Success, Close, Pin and PinFilled, OpenInPage, and the four compare modes). Each now has a character that
  Cascadia Mono, Cascadia Code, Consolas, Lucida Console and Courier New all carry, read from the fonts' character
  maps. Success is the exception: it shares Check's tick, U+2713, which only the two Cascadia faces carry (#103).

Not in this release: the cell LOOK of DIR.Lib 11.89's segmented control and icon toggle, and of 11.88's toast (tint,
edge, Close cross), which 11.88 and 11.89 asked of this repo. They arrange and paint in cells as any node does; nobody
has looked at them there yet.

## 5.36

The points Console.Lib's reviews left for later, worked through (issues #52 to #72 titled "Follow-up of"). Six of them
were covering defects, fixed here. Pins DIR.Lib and DIR.Lib.Debug 11.86.8251 (was 11.81.7751). Additive.

- **Fix: Enter could activate a disabled row.** A row under a disabled group that a `Scroll` had scrolled out of view
  was noted enabled, because the group's disabled state was read only for nodes on screen. The arrows could reach it and
  Enter ran its handler. `CellInputSurface` now reads a disabled node whether or not it is on screen (#52).
- **Fix: a popover scrolled out of view did not close on Escape.** `CellInputSurface` noted an open popover as painted
  only when its content claimed the pointer, so one a `Scroll` clipped away was missing from the router's Escape walk.
  It is noted where it is met, as on the pixel surface. A clipped popover claims nothing and a later node is not
  mistaken for its content; both are now tested. Since 5.16, Escape closes an open popover through the router, which
  that entry did not say: a cell host that handled Escape itself for a popover no longer needs to (#59).
- **Fix: `ColorMode.None` wrote a pen escape.** The first run of every cell-buffer `Flush` carried `ESC[27m` (reverse
  video off), because `PenEscape` added the attribute whatever the mode. It writes nothing under `None` now. What is
  left there is the cursor move that places each run; `CLAUDE.md` said "all escape sequences" and now says which (#56).
- **Fix: the terminal title was written to the process console, not the terminal's stream.** `VirtualTerminal.Title`
  wrote its OSC 2 with `System.Console.Write` while the pop on dispose went to the terminal's own writer. Both go to the
  same stream now, and a writer handed to the terminal counts as that terminal, so the setter and the pop are tested
  through a real `VirtualTerminal` (#54).
- **Fix: a sink that fails twice lost the first failure.** When a `Flush` threw and closing the synchronized-output
  bracket threw too (a closed pipe fails every write), the second exception replaced the first. The first is kept. A
  test also pins that the next `Flush` opens its own bracket (#56).
- **Fix: `Record(viewport, arranged, null)` did not compile.** Since the buffer overloads of `CellWireframe.Record` and
  `RecordCells` (5.19), a bare `null` third argument was ambiguous between a null `drawFill` and a null buffer (CS0121).
  The older overloads carry `OverloadResolutionPriority`, so the call binds as it did before (#68).
- **`EnterAlternateScreen` places the caret again.** It hid the cursor without forgetting that it was parked, so its
  own `Flush` only showed the cursor where the alternate buffer had it (#56).
- **`CaretIndexAt` answers only for the frame the field was declared in**, like `HitTest` and
  `GetRegisteredTextInputs` beside it (#52).
- **The bell has a cell glyph.** `IconKind.Bell` (DIR.Lib 11.83) is the eighth note, U+266A: U+237E BELL SYMBOL is in
  none of Cascadia Mono, Cascadia Code, Consolas, Lucida Console or Courier New, and the note is in all of them.
- **No delegate per painted node.** `CellLayout.Paint` built a closure for every node to hand `ExactStarSpan` a fill
  lookup; the focus cursor is passed down instead (#63).
- **Tests that pin what they claim.** The gapped pair of filled Star siblings is painted at 21 cells, where both inner
  edges fall inside a cell, and each of the three cells is asserted; a fill that starts and ends inside one cell reaches
  that branch; a fill wider than its scroll area stops at the area's edge (it fails with the clip removed) (#63). A
  24 unit padding tells the floored padding from a rounded one (it fails with `Round`) (#72). Rows a `Scroll` clips are
  asserted absent from the cells (#52).

## 5.35

F1 shows the menu's keys in `MenuBase`'s panel mode (additive). Pins DIR.Lib and DIR.Lib.Debug 11.81.7751 (was
11.79.7701), whose `MenuModel.ShowingHelp` this builds on. F1 turns the card into the key list, F1 or Esc returns to the
rows, and Esc there closes only the list, never going back a step. The list ends with what Esc and Backspace do in this
step ("Esc, Backspace: Go back" when Back is offered, "Esc: Close" when Esc closes). `MenuWidget` passes `ShowingHelp`
and `HostHelp` through. New `protected virtual void RedrawBackdrop()`: called when the list opens or closes and when the
terminal is resized while a menu is up, so a subclass drawing a picture behind the card (a board) can repaint what the
card no longer covers. **Fix:** a resize while the menu was up never redrew what was behind it.

## 5.34

Tab and Shift+Tab reach the panel's header controls (additive). Pins DIR.Lib and DIR.Lib.Debug 11.79.7701 (was 11.76.7571), whose `MenuModel.Focus` this builds on. In `MenuBase`'s panel mode the
keys now go to `MenuWidget.HandleKey(InputKey, InputModifier)` with their modifiers, so Tab moves the keyboard to
"< Back" and the close mark and Shift+Tab moves it back; arrows stay on the rows, as in dialog/whiptail. Enter on a
focused control returns `MenuChoice.OfBack` / `OfClose`, exactly as a press on it does. A step with no header control
leaves Tab alone. No footer hint is drawn.

## 5.33

Backspace returns Back in `MenuBase.ShowMenuAsync` (Console.Lib #98, additive). In panel, alternate and line modes a step whose actions include `MenuActions.Back` now treats Backspace as Back; without Back it is ignored and never closes. Esc is unchanged.

## 5.32

`MenuWidget.RenderPanel` (Console.Lib #96): the card's content is centred on every step (centred card column,
a fixed marker gutter so item texts share one centre), and each row is one terminal line. DIR.Lib sizes rows in
font units for a pixel surface, which left a blank line under every item and made long menus overflow short
terminals. Header, title, prompt and items now take one row each, with one blank row between prompt and items and
one blank row of padding inside the top and bottom border. When the viewport is too short the gap goes first, then
the padding. The card is sized to those rows and re-centred vertically.

## 5.31

- `MenuBase<T>.OnIdle()` (#94): a protected virtual hook (empty by default) called on every pass of the wait loop with no
  input waiting, in normal, alternate rows and panel modes, so a host can pump `ConsoleDebugInspector` while a menu is up.

## 5.30

- `MenuWidget.Back` / `MenuWidget.Close` (#92): the panel's header controls. `RenderPanel()` shows a "< Back" control at the
  left and a close mark at the right of a header row when the action is set; a press runs the action and confirms no row.
  `MenuWidget.CloseMark` swaps the default U+00D7 for an ASCII mark such as `[x]`. DIR.Lib pin is 11.76.7571.
- `MenuBase<T>` (#92): additive `ShowMenuAsync(title, prompt, items, MenuActions actions, ct)` returning a `MenuChoice`
  (`Index`, `Action`, `IsRow`/`IsBack`/`IsClose`). In panel mode it sets the widget's Back and Close, so a press returns
  that choice. The int overload is unchanged (it is the new one with `MenuActions.None`).
- Esc in `MenuBase<T>` (#92), in panel, alternate-rows and normal mode: Back when the step has it, else Close when it has
  it, else ignored.

## 5.29

- `MenuWidget.RenderPanel()` (#89): the menu as DIR.Lib's `MenuLayout.BuildPanel` card, painted through `CellLayout`
  over whatever the host drew first, with no clear. Keys and mouse are as `MenuWidget` has them; a press outside the card
  is consumed. Look is set by `MenuWidget.PanelStyle`.
- `CellLayout.Paint`: a fill of alpha 0 is transparent and writes no cell, so a scrim of alpha 0 leaves the cells beneath
  untouched (a cell viewport cannot read cells back, so there is no dimming).
- `MenuBase<T>` panel mode (#89): override `protected virtual bool UsePanel` to return true and the alternate-screen menu
  is `RenderPanel` over the host's screen with no `Clear()`, redrawn on resize, a press on a row returns that row. The
  default and normal mode are unchanged.

## 5.28

- `ConsoleDebugInspector` and `VirtualTerminal`'s injected-input queue are now trimmed out of a trimmed or NativeAOT
  publish by default (#88), on DIR.Lib's inspector feature switch (`DebugInspectorCore.IsSupported`, DIR.Lib 11.73):
  no second switch or property. An app that wants the inspector in a published build passes
  `-p:DirInspectorSupport=true`. Run-time behaviour of a non-trimmed build is unchanged (still `DIR_INSPECTOR=1` plus
  `DIR_INSPECTOR_TOKEN`).
- Pins DIR.Lib and DIR.Lib.Debug at 11.73.7261.
- `tools/inspector-aot-probe` (manual, outside the solution) is a minimal NativeAOT app that attaches the inspector.
  Measured with `dotnet publish -c Release -r win-x64`: the default publish is 1,184,768 bytes, and with
  `-p:DirInspectorSupport=true` it is 2,531,840 bytes. The default ILC map keeps only the shell the app's own `Attach`
  call references (constructor, `Attach`, `Dispose`); every verb (`Invoke`, `Screen`, `Key`, `Click` and the rest) is
  gone, against 24 methods in the `=true` map. Neither publish has an IL2xxx or IL3xxx warning. Run with
  `DIR_INSPECTOR=1` and a token, the default build prints DIR.Lib's one `trimmed out of this build` line on stderr and
  starts nothing; the `=true` build prints the command-server banner.
- The `Console.Lib.Inspector` sidecar's "no debuggable terminal app found" messages now name a trimmed or NativeAOT
  publish without `-p:DirInspectorSupport=true` as a likely cause.

## 5.27

- The live inspector (`ConsoleDebugInspector`, `IInspectableTerminal`, `VirtualTerminal`'s injected-input queue)
  now compiles into Release, not only Debug (#86). It is inert: it starts only when the process sets
  `DIR_INSPECTOR=1` and `DIR_INSPECTOR_TOKEN` (the run-time gate from DIR.Lib#242); with them unset nothing
  listens, and `DIR_INSPECTOR=1` without a token refuses to start and says why on stderr.
- Pins DIR.Lib and DIR.Lib.Debug at 11.70.7051, which carries that gate.
- The `Console.Lib.Inspector` sidecar sends the token (`DIR_INSPECTOR_TOKEN`, or one passed to
  `InspectorSocketClient.SendAsync`) as a top-level `token` field, and turns the app's refusal into an error
  that says whether the token was missing or wrong. Docs and comments that said the inspector never ships are
  corrected; the Debug twin stays.

## 5.26

- **`CellRules.EmptyRows` no longer counts a declared border's visible Top/Bottom rows as empty (#84).**
  A filled container with a border, cut by its scroll clip to its top border row plus one text row (or shown
  whole as border, one text row, border), was reported as having empty rows inside its fill, though the
  border row is painted. `CellFact.BorderRows` records how many declared Top/Bottom rows are visible in the
  clipped rect, and the rule's allowance is vertical padding plus those rows. A bordered container still
  taller than border, content and padding is reported. A consumer that baselined this (the pilot CardsView
  case) can drop the baseline.

## 5.25

- **A border is one cell a side under `CellMeasureContext.PixelAuthored` (#82).** `MapExtent` now handles
  `ExtentKind.Border` explicitly: one row for Top/Bottom and one column for Left/Right whatever the node
  holds. Before, a border on a node holding text read its design units as a content extent and inset the
  content by the node's line count and no column, so a bordered block of N lines grew to far more than N+2
  rows and a `BorderBottom` rule landed well below the text. pilot's empty-node border workaround can go.

## 5.24
Pins DIR.Lib and DIR.Lib.Debug at 11.69 (declared modal routing). `CellInputSurface` now records a painted
`Builder.Modal` (a `Layout.Node.Overlay` with `Modal: true`) through `Ui.NoteModalPainted` when its Top begins, as
DIR.Lib's pixel painter does, so a cell host gets modal routing (the card and nothing beneath, a press outside or
Escape runs `OnDismiss`) with no call of its own. Closes #79.

## 5.23

`CellLayout` paints the border a node declares (DIR.Lib 11.68, `Node.BorderStyle`, set with `Border`, `BorderTop`
and the other sides), on the cells the engine reserved for it. DIR.Lib and DIR.Lib.Debug pin 11.68.6951.

- Light box glyphs, arc corners (`╭╮╰╯`) when the radius is above zero, in the border colour over the node's own
  fill (else the enclosing background). A single side is a rule; a corner glyph needs both its sides, otherwise the
  run of the side present continues to the edge. A transparent colour paints nothing.
- Painted after the fill, so an arc replaces the quadrant clip a rounded filled node puts on its corner cell.
- The cell wireframe records the border as part of its node (`CellFact.Bordered`, an init property): no text, no
  fill, so a bordered node holding text checks clean, and a border-only frame is not `NothingRecorded`.
- Bordered siblings that meet join into one frame. Each border cell carries the arms it draws (up, down, left,
  right); a cell takes the arm toward a neighbour that draws the arm back at it, and the glyph for the union comes from
  `BorderChars` (corner, run, tee or cross), all inside one `Paint` pass. A list whose first item has a full border and
  the rest Left|Right|Bottom reads as one frame with `├───┤` separators; a rounded corner stays an arc until it becomes
  a junction, which is the light tee or cross. A joined cell keeps the border colour of the node painted last.
- No public member removed or renamed.

## 5.22

Hover works in a terminal without a held button, and cannot stick.

- `VirtualTerminal` enables any-event mouse tracking (`?1003h`) beside `?1000`/`?1002`/`?1006` and turns it off on
  dispose. `VirtualTerminal.MouseTracking = MouseTracking.ButtonMotion` opts out (drag reports only).
- A run of motion reports already waiting in one read batch is folded into the last one; the first non-motion event
  is held for the next `TryReadInput`, so no latency is added.
- Focus reporting (`?1004h`, same gate): focus-out (`ESC[O`) is read as `ConsoleInputEvent.PointerLeft` (an init
  property, so the record's constructor is unchanged) and maps to `InputEvent.PointerLeft`; focus-in (`ESC[I`) is
  swallowed. A terminal sends no leave report under SGR tracking, so this is what clears hover and the tooltip.
- `CellLayout.Paint(viewport, arranged, surface, ...)` lights a node's `BgHover` at the surface's pointer.
- Debug inspector: a `hover` verb moves the unheld pointer to a cell (motion with no button, once per cell);
  `move` stays the held half of a drag.

## 5.21

- `CellWireframeRules.SolidStrip` (included in `All`): a filled node one row tall that spans its container's full clipped width, holds no text or painted content and is painted with whole cells is a finding. A rule drawn as a grey bar (pilot's `Spacer().Bg(Faint).WStar().RowH(16f)`) lands here. A pixel-authored fill under 8 design units is painted as upper half blocks, a thin line, and is exempt, so the fix for a finding is `RowH(4f)`-style thin rules. `Where` is the clipped rect. `CellFact.ThinFill` (an init property, so the constructor keeps its 5.20 shape) records how the fill was painted. Console.Lib #70, found by pilot #1065 / PIL1049.

## 5.20

- **`CellWireframeRules.EmptyRows`** (on in `All`). A filled container whose content all sits on one row, while the container is
  arranged taller than that row plus its own vertical padding, is a finding. This is the pilot bar defect: an `HStack` of labels
  stretched to 12 of 24 rows, two one-row labels at the top and ten empty rows inside its fill. The rule is deliberately limited
  to content on a single row: a sparse vertical page (labels on several rows with room left below) is legitimate, so it is not a
  finding. `CellFact` gained a trailing optional `PaddingRows` (top plus bottom padding in cells) for the allowance. A one-line
  text leaf that is too tall still reports `DoubledRow` only. Console.Lib #69, found by pilot #1065 (PIL1032).

## 5.19

The cell wireframe recorder sees every write, not only `CellLayout.Paint`'s own calls (#65). `CellBuffer` gains a
`WriteObserver` (each contiguous run with its pen), and `CellWireframe.Record` / `RecordCells` take the `CellBuffer`
(a `VirtualTerminal`'s is its `CellBuffer` property) and observe it for the paint, detaching on the way out even on a
throw. Cells a hosted widget writes from the `drawFill` callback through its own `TerminalViewport` are recorded as
text and opaque fills at the write, so a label overlapping a hosted widget now fails the check. A new
`CellWireframeRules.NothingRecorded` (on in `All`) fails a frame that wrote cells but recorded no text, fill or
region, instead of letting it pass unjudged; an empty frame that wrote nothing still passes. The buffer is a separate overload, so the 5.18 signatures keep
their binary shape; recording a hosted widget, and `NothingRecorded`, only work when the caller passes `buffer:`.

Known limits, left as ideas: a hosted widget that redraws the same cells twice in one paint records two overlapping
texts (`Visible` is not computed per write), so it could report a `TextOverText` the terminal never shows, and a padded
run is recorded whole, spaces included, as ink. Regions are recorded by `CellLayout.Paint` only for a node that carries a `Hit`, and the sweep reported 0 for all six
tianwen tabs; the likely reason is that their hosted widgets own their own input and the arranged trees declare no hit
(not verified per tab), so the non-zero texts and fills are the evidence there and regions are not expected.

## 5.18

Additive. Wireframe checks for a cell frame: `CellLayout.Paint` can record what it painted, in cells, and
DIR.Lib's own `Wireframe.Check` judges it at a tolerance of 0 cells, so text over text, text half over a control
and a cut label with no ellipsis fail on the cell surface as on a pixel one. Three cell-only rules sit beside
those, because the pixel rules cannot see them: `DoubledRow` (one-line text arranged taller than one row with an
empty row inside its own fill), `VanishedFill` (a filled node that is arranged but paints no cell) and
`CutWithRoom` (text cut while its row has free cells to its right in the same container). They have their own
flags enum and finding record (`CellWireframeRules`, `CellWireframeFinding`); `WireframeRules` is not extended.

```csharp
var frame = CellWireframe.RecordCells(viewport, arranged);
var result = CellWireframe.CheckCells(frame);   // DIR.Lib findings + cell findings, tolerance 0
result.IsEmpty.ShouldBeTrue(CellWireframe.Describe(result));
```

## 5.17

PixelAuthored cells (#60). `CellMeasureContext.PixelAuthored` now keeps one row for one line of content: a
Fixed height over one-line content takes the content's rows, vertical padding rounds down, horizontal padding
gives at most one cell a side, an empty spacer under a cell adds nothing and a filled node thinner than a
cell keeps one row. This needs DIR.Lib's `IMeasureContext.MapExtent` hook, so the `DIR.Lib` and
`DIR.Lib.Debug` pins move to 11.63.6591. `CellAuthored` and every cell-scale layout are unchanged.

`CellLayout.Paint` no longer drops or snaps a fill thinner or narrower than a cell, at a pixel-authored
scale: a fill under half a row (by design height) paints upper half blocks, and a Star child of a horizontal
stack ends in one eighth-block glyph (U+258F..U+2589, fg the fill, bg the colour under it), so a meter shows
its fraction to 1/8 cell.

## 5.16

Additive: a list that declares its own cursor works on the cell surface with no host code (#57). DIR.Lib pin
11.40 to 11.61 (DIR.Lib.Debug with it). A list declared with `Node.ListOf(cursor, listId)` is stepped (Up/Down),
activated (Enter) and revealed by DIR.Lib's `InputRouter`, which applies its own active-list rule (the focused
list, else the last pressed, else the only one); `CellInputSurface` gains `CollectClippedListRows` and
`RevealListRow` so rows a `Scroll` viewport clips stay reachable, and `CellLayout.Paint` lights
`Node.FocusBackground` from the nearest enclosing declared cursor, so the row the keys step is the row painted.
A tree that declares no list keeps routing through `CellInputSurface.ListCursor` as before, and is lit too: with no declared cursor in scope, `CellLayout.Paint` resolves `FocusBackground` against that surface cursor, so an undeclared tree now paints its cursor row where it did not before. An open popover's claim is made through `NoteFrameBegin` plus `ClaimPointer` (public in 11.61), which sets `PointerOwner` and settles, so `AfterPaint` asks for no further frame while a popover is open, and a press on its padding keeps, rather than clears, the declared list that owns the arrows. The consumer loop,
with two widgets each owning a `ListCursor`:

```csharp
var router = CellInputRouter.Create(surface, tasks, redraw);
while (reading) { CellLayout.Paint(viewport, arranged, surface); router.Handle(evt.ToCellInputEvent(cell)); }
```

Earlier in 5.16: DIR.Lib pin 11.40 to 11.60 (DIR.Lib.Debug with it), and an open popover claims
the pointer for its content on the cell surface (#57). `CellInputSurface.Declare` registers a region over the
popover content's rect (the first child of its anchored node), so a press on the content's empty padding is
no longer the dismissing scrim's and never reaches a list row painted under it, nor moves the list cursor;
a press outside the content still dismisses as the popover declares. The cell surface also registers that claim with
DIR.Lib's `ClaimPointer` and `NoteFrameBegin` (public in 11.61) so `PointerOwner` is set. Rows a
`Scroll` viewport clips out stay rows of their list for the keyboard, as before (the clipped-rows hook was
already here).

## 5.15

Additive (no public API change; tianwen picks it up in its own build): the parked caret no longer restarts its
blink (#49). A `Flush` with no changed cells and an unchanged caret now writes nothing (the cursor position is
re-emitted only when it may have moved), and a `Flush` that paints is wrapped in synchronized output
(`ESC[?2026h` ... `ESC[?2026l`) instead of hiding and re-showing the caret, where the terminal supports it.
Support is probed in `InitAsync` with DECRQM (`ESC[?2026$p`) sent just before the DA1 query, so it costs no
extra round trip. Terminals without mode 2026 keep the old hide/show around a paint, but only when there is a
paint.

## 5.14

Additive: a terminal title API. `ITerminalViewport.Title` (a set-only property, default no-op, forwarded by
`TerminalViewport`) sets the window title with OSC 2 in `VirtualTerminal`. The first title pushes the user's
current one onto the xterm title stack (`CSI 22;0 t`) and disposing the terminal pops it (`CSI 23;0 t`), so the
previous title comes back on exit. The same title twice writes once, control characters are stripped from the
title, and nothing is written when output is redirected or `ColorMode` is `None`.

## 5.13

Additive: a cell-painted `Layout.Node` tree now registers what it declares into DIR.Lib's `InputRouter`, so a
terminal host gets list keys, shortcuts, field focus, Tab and clicks with no host-side routing. No existing public
signature changed; the DIR.Lib pin is unchanged (11.40).

Why: a cell-painted tree registered nothing, so every terminal host had to route list keys, shortcuts and field
focus itself (SharpAstro/pilot#1052).

What `CellInputSurface` (an `IPixelWidget`, cells held as float units) registers each `CellLayout.Paint`: click
regions and hit tests, text fields (focus, caret by pointer column), shortcuts, list rows (a list cursor with
Up/Down/Enter) and `Layout.Node.Scroll` viewports, which `CellLayout` clips and binds so the cursor scrolls the
row it lands on into view and the wheel scrolls through the router. `CellInputRouter.Create` builds the
`InputRouter` around it, and `ConsoleInputEvent.ToCellInputEvent(TermCell?)` maps an event to cells.

The consumer loop:

```csharp
var surface = new CellInputSurface(ui);
var router = CellInputRouter.Create(surface, tasks, requestRedraw, fallback);
// per frame: CellLayout.Paint(viewport, arranged, surface, ...)
// per event: read ConsoleInputEvent, map to cells (a probed VirtualTerminal reports mouse in pixels),
// then route; always pass terminal.CellSize after InitAsync (a failed probe keeps its 10x20 default); null only for a source already in cells
if (evt.ToCellInputEvent(terminal.CellSize) is { } inputEvent) router.Handle(inputEvent);
```

## 5.12

Additive: a second package, **Console.Lib.Debug**, the same library built Debug, at the same version as
Console.Lib and pushed with it. It depends on DIR.Lib.Debug (never DIR.Lib), and the DIR.Lib pin moves to 11.40,
the first version that publishes that twin.

A published Console.Lib is built Release, so every `#if DEBUG` type in it (`ConsoleDebugInspector` and the rest
of the debug-inspector layer) is absent. A Debug consumer that restored it failed to compile, and on a plane,
where no sibling sources are found, that was the only package it could get. Console.Lib.Debug carries those
types. A consumer switches with a Configuration-conditioned reference:

```xml
<ItemGroup Condition="'$(Configuration)' == 'Debug'">
  <PackageReference Include="Console.Lib.Debug" Version="5.12.*" />
</ItemGroup>
<ItemGroup Condition="'$(Configuration)' != 'Debug'">
  <PackageReference Include="Console.Lib" Version="5.12.*" />
</ItemGroup>
```

Visual Studio needs a restore after switching configuration. CI packs the twin (`-p:DebugTwin=true`) and builds
`tools/debug-twin-check` against it, which fails if the restore pulled DIR.Lib instead of DIR.Lib.Debug.

## 5.11

**mdcat's way of writing Markdown to standard output is a library API, `MarkdownOutput`**, so every CLI that prints
Markdown decides the same way. `RenderAsync` takes the colour and theme (truecolor detection, `NO_COLOR`), one
terminal probe for display math and images, local images and `file://` links, and writes the raw text when the
pipeline throws. `OutputFormat` (`Auto`, `Rich`, `Markdown`, `Plain`) and `ResolveFormatAsync` back an
`--output-format` option: `Auto` is rich only when standard output is a terminal, `NO_COLOR` is unset and the terminal
shows Sixel, and plain otherwise. The redirect is checked before anything is asked, so a pipe never waits on a probe.
The pieces are public too (`ResolveColorAndTheme`, `SupportsTrueColor`, `ProbeAsync`, `BuildImageOptions`,
`LoadLocalImage`, `ResolveLocalLink`, `DocumentBaseDir`). mdcat now calls `RenderAsync`, and its output is
byte-for-byte what it was. pilot's `status` is the first other caller.

## 5.10

**DIR.Lib 11.26's math reaches mdcat through the pin**, which moves from `11.25.*` to `11.26.*`. Stretchy delimiters,
radicals and big operators are drawn the size asked for: a radical over a tall radicand grows with it, where STIX Two
Math's stopped at 80 rows at 32 px, and DejaVu Sans's delimiters are no longer up to four times too tall. A root's
index (`\sqrt[3]{x}`) no longer touches the radical. Math rasterizes 13 to 32 times faster once warm, because the font
is parsed once per process rather than once per formula. The Markdown parse, 50 to 190 times faster, already reached
5.9 through its floating pin (DIR.Lib 11.25.x). The parity golden did not move. DIR.Lib's own `## 11.25` and
`## 11.26` entries say how and why.

**The math corpus states the width-fit cases it covers**: three passes, rastering just above the two-thirds floor,
and falling back just past it. A test fails by the case's name when a DIR.Lib release moves one off its target, as
11.23's math italic once moved two of them unnoticed. The renderer records each fit in an internal trace for it; no
public API changes.

## 5.9

**Display math that holds `\text` or an escaped brace rasters.** The renderer prepared the raster path's source with
its own copy of DIR.Lib's preparation, which turned away `\text` and every escaped brace, so most formulas a document
writes for KaTeX (eight of the nine display formulas in a real architecture note) printed as one row of Unicode. It
now calls DIR.Lib's `MarkdownMacros.TryPrepareMathBoxSource`, which turns away only environments; a set's braces
raster as curly brackets (DIR.Lib 11.24). This reverses 5.8's routing of escaped braces to the Unicode path.

**Display math is centred**, as KaTeX and LaTeX centre it: in the width for a block, and in the item's text column for
one inside a list item, where it used to sit at column 0, left of the item's own text. The Unicode fallback is centred
too where its line fits. Every rastered entry of the math parity golden moved by its indent.

**A list item keeps its marker when it opens with no paragraph.** DIR.Lib now parses an item's lines like a document,
so an item may open with a heading, a fence or a nested list, or hold nothing (`1. ## Step`, `- - foo`, an empty
`-`). The marker used to print only ahead of a paragraph, so such an item lost it; it now takes a line of its own.

**DIR.Lib 11.25's Markdown and math fixes reach mdcat through the pin**, which moves from `11.24.*` to `11.25.*`. A
heading, a list, a fence, a table or display math interrupts a paragraph, as CommonMark and GFM set them, so a heading
written straight under a paragraph line no longer folds into it. On both math paths: `\text`, accents (`\hat`, `\bar`,
`\vec`, ...) drawn over their base, primes, `\lfloor` `\lceil` `\langle` pairs that stretch, `\mathbf`, TeX's spacing for
operator names and juxtaposition, and an operator with no operand on a side (`8\times`, `\to`). The radical keeps whole
clear rows over its radicand. DIR.Lib's own `## 11.24` and `## 11.25` entries say how and why.

## 5.8

**Display math written inside a paragraph rasters as a block.** `$$..$$` and `\[..\]` are display math wherever they
sit, as in Pandoc, so a paragraph that holds one now splits into its text before, the raster, and its text after; a
one-line `$$x$$` rasters byte for byte as the fenced block does. Before, display math rasterized only when its
delimiters sat on lines of their own, and anything else printed as one row of Unicode. A list item's paragraph splits
the same way (its marker leads the first text, or takes a line of its own when the item opens with the raster).
`$x$` and `\(x\)` are inline math and stay one row of Unicode, as does display math inside emphasis or a link;
display math in a heading or a table cell stays inline too, since a raster cannot fit in that one row. A span the
raster path turns away (`\text`) stays in its text as Unicode, and under `ColorMode.None`, or with no raster mode,
nothing changes.

**Escaped curly braces keep display math on the Unicode path.** The raster path has no curly-brace glyphs, and an
escaped brace reduces to a bare group on the way to it, so 5.7 already rastered `\{a\}` as `a` and
`\left\{ x \right\}` as `x`. A set with a comma, such as `\{1, 2, 3\}`, kept its braces only because the comma sent it
to the Unicode path; DIR.Lib 11.23 lexes `[`, `]` and `,`, so it would have lost them too. A source with `\{`, `\}`,
`\lbrace` or `\rbrace` (which also catches `\left\{` and `\right\}`) now takes the Unicode path, so `\{1, 2, 3\}`
keeps its braces and `\{a\}` gets them back. Known gap: on that path `\left\{ x \right\}` and
`\left\{ 1, 2 \right\}` still lose theirs (`x`, `1,2`), and `\lbrace x \rbrace` prints raw (`\lbracex\rbrace`),
because DIR.Lib's alias table maps `\left\{` to a bare group and knows no `\lbrace`. That predates this release and
is DIR.Lib's to fix; the tests pin only the routing, so they stay green when it is.

**DIR.Lib 11.23's math fixes reach mdcat through the pin**, which moves from `11.1.*` to `11.23.*`, a floor, since the
renderer reads `MdMathInline.IsDisplay` and that property does not exist before 11.23. On the raster path the
radical's bar joins its flag as one stroke; variables are set in math italic with STIX Two Math, while `\mathrm{..}`
and chemistry (`\ce{H2O}`) stay upright; `\sqrt[n]{x}` and `[a, b]` raster instead of falling back. In text, a `$`
is math only by Pandoc's rule, so `It costs $5 today.` prints as written, and an unmatched delimiter is text where it
used to blank its whole paragraph. DIR.Lib's own `## 11.23` entry says how and why.

**Display math costs less, with the same bytes out.** Fitting a formula to the width used to rasterize it at each
size it tried; it now parses once, sizes each candidate from the box, and rasterizes only the size that fits, or
nothing when even the smallest is too wide and the formula goes to the Unicode path (across the test corpus,
measured on DIR.Lib 11.1, 170 rasterizations became 117; on 11.23 the corpus rasterizes 116 times, since with the
wider italic glyphs one formula no longer fits at half-block width 30 and falls back). The Sixel encoder is about
2.3 times as fast on a math raster and emits the same stream byte for byte; on other images 2.3 to 3.1 times, except
those with tens of thousands of colours, where the nearest-colour search dominates and is unchanged. A golden of the
corpus in Sixel, sextant and half-block at three widths, captured before the rework, pins the output; it was
re-captured once, on purpose, for the 11.23 pin, and every entry that moved traced to one of DIR.Lib's PRs.

A minor, not a major: no public API was removed or changed in shape. `MarkdownRenderer.Render`, both `RenderLines`
overloads, `BoxRenderer` and `SixelEncoder.Encode` keep their 5.7 signatures, and everything added is internal. What
changes is output: a paragraph with display math in it renders differently, as it should, and a rastered formula
differs from 5.7's wherever DIR.Lib 11.23 draws it differently. The pin brings along 11.23's four new `Visit`
overloads on the public `Latex.IVisitor<T>`, which break only code that implements that interface itself; nothing in
the SharpAstro org does.

None of this is new to a consumer of the latest 5.7 build. CI publishes Console.Lib and mdcat on every push to main,
so #37 went out in 5.7.2131 (on DIR.Lib 11.1) and #38, with the 11.23 pin, in 5.7.2151. 5.8 is the release that names
them.


## 5.7

**`list_instances` finds a DEBUG terminal app that binds nothing but loopback.** From DIR.Lib 11.21 an app's
inspector registers a descriptor file in a per-user folder (`DIR.Lib/inspector` under `LocalApplicationData`) and no
longer answers the UDP multicast query unless asked to, because that bind is what made Windows Firewall prompt once
per executable path, so once per git worktree. The `Console.Lib.Inspector` sidecar now reads that folder first, which
needs no network at all, and then multicasts as before, for an app on another machine and for builds older than
11.21, which answer the query and do not register. The folder is read by the contract in DIR.Lib's
`src/DIR.Lib/Diagnostics/inspector-registry.md`, without referencing DIR.Lib: a descriptor whose process has exited,
or whose pid now belongs to a later process (its start time is more than 2 s from the recorded one), is not listed,
and nothing in the folder is ever deleted, since the apps sweep it themselves. The second kind of skip is said, on
stderr and at the end of `list_instances` (`descriptor skipped: start-time mismatch (<file>)`), because on Linux a
wall-clock step moves a live process's start time too, and that instance would otherwise just vanish. An app found
both ways is listed once, at 127.0.0.1; an app on another machine is kept even when it has the same pid as a local
one. A query that cannot be sent now yields an empty multicast result instead of failing the whole listing.

The library itself is unchanged. Its `ConsoleDebugInspector` starts its core with the defaults, so it registers, and
stops answering multicast, as soon as it is built against DIR.Lib 11.21.


## 5.6

**A command-line tool colours its own stdout or stderr through `StreamColor`.** `StreamColor.For(StandardStream)`
answers whether a plain stream, written line by line rather than owned by a `VirtualTerminal`, may take a colour
escape: not when it is redirected to a file or a pipe, not when `NO_COLOR` asks for none, and on Windows only once the
console accepts virtual-terminal processing on that stream's own handle, which it switches on the first time it is
asked. `StreamColor.Paint(text, color, mode)` wraps the text in the colour and a reset, or leaves it alone under
`ColorMode.None`. TianWen's CLI printed its errors in red through the Pastel package for this one line; it needs only
Console.Lib now. Stderr was the gap: the existing Windows switch covered stdin and stdout together, and gave up when
stdin was redirected.

**`NO_COLOR` is read in one place, as https://no-color.org states it** (`StreamColor.NoColorRequested`): set to
anything but the empty string. `VirtualTerminal` treated an EMPTY `NO_COLOR` as a request for no colour while mdcat did
not; both now follow the convention, so `NO_COLOR=` with no value leaves colour on in the TUI too.


## 5.5

**A table fits the width, and a long word breaks where the host wants it to.** A Markdown table was
never given the render width, so each column was as wide as its widest cell. One long prose cell (mdcat
on a package list, 2026-09-25) put every line of the table past the terminal's edge, and the terminal
wrapped the borders along with the text. A table now fits: its widest columns shrink first, so a short
column keeps its natural width while a prose column wraps. Cells wrap between words, and a word too long
for its column breaks after a hyphen or slash, mid-character only as a last resort. When any row wraps,
every row is ruled off from the next. A table that already fitted renders byte for byte as in 5.4.

A word too long for a line of its own is now the caller's call. By default it stays whole and overflows,
which is right for scrollback: the terminal soft-wraps it and rejoins it on copy, so a URL stays
copyable. `MarkdownWidget` breaks it instead, because a viewport clips what overflows and the URL lost
its tail.

Two fixes to how escapes are measured. An OSC 8 hyperlink was skipped only up to the first `m`, and
URLs routinely contain one (`.com`, `.md`). So a link's column came out too wide, and a paragraph that
wrapped inside a link started its next line with a truncated, unterminated link sequence. A wrapped line
now closes the link it is inside and the next line re-opens it with the full URL, so neither the line
break nor the indent is clickable.

Additive, as overloads rather than new optional parameters, so a consumer compiled against 5.4 still
binds: `TextTable.Render(..., output, maxWidth, ...)` and
`MarkdownRenderer.RenderLines(markdown, width, breakLongWords, ...)`. The existing forms keep their 5.4
behaviour for long words; only tables change, and only when they did not fit.

## 5.4

**On DIR.Lib 11.1, and its new tick has a glyph.** `IconKind.Check` spells U+2713 on a terminal: the
plain check mark, not the heavy one and never the emoji, so it takes the cell's pen like every other
mark. Without it the kind fell back to the `?` placeholder. DIR.Lib 11.1 is additive (declared button
groups, checkboxes and double-clicks), so Console.Lib's own API is unchanged.

## 5.3

**On DIR.Lib 11.0, and a terminal pointer move carries its modifiers.** The SGR mouse report states
the held modifiers on motion as on a press; they were dropped on the way into a `MouseMove`, which
until DIR.Lib 11.0 had nowhere to put them. They now reach `MouseMove.Modifiers`, so a hover that
answers to a held key works in a terminal as it does on the desktop. Console.Lib's own API is
unchanged; the DIR.Lib pin moves from 10.2 to 11.0 (whose one break, the frame-counted caret, never
reached a terminal: a terminal's caret is the terminal's).


## 5.2

**Without colour the selection is reverse video.** A list's cursor row states itself through its pens, and
`ColorMode.None` (`NO_COLOR`, or output that is not a terminal) suppresses every pen, so a selected row
looked exactly like the rest: in the TianWen planner a click appeared to select nothing (2026-09-19).
`ScrollableList` now paints its cursor row, and `TreeView` its selected row from the twirl on, in reverse
video when there is no colour. Reverse video is an attribute rather than a colour, so `NO_COLOR` leaves it
alone; the cell buffer already modelled it apart from the pen and the flush already stated it in every
mode. With colour nothing changes, and a coloured frame is byte-identical to 5.1's.

Additive: `CellLayout.Paint(viewport, arranged, drawFill, reverse)` paints a tree in reverse video, every
run and fill carrying the attribute after its pen. It is an overload rather than a new optional parameter,
so a consumer compiled against 5.1's three-parameter form still binds.


## 5.1

**Rebuilt against DIR.Lib 10.2**, which is additive: popover triggers and groups (`Node.Opens`,
`PopoverGroup`), presses declared on a tab item (`TabItem.OnPress`, `OnClose`, `TabBar.OnNewTab`), and
layout scroll containers (a `.WithScroll` stack now tells its controller the extent and slides its rows).
Nothing in this library changed and all 527 tests pass as they were; the minor keeps the chain in step,
so a consumer taking 5.1 gets the DIR.Lib this was built and tested against. Two router behaviours move
with it for every host, and neither needs anything here: a press whose own handler focuses a field no
longer has that focus blurred by the same press, and a declared dropdown longer than its `maxHeight`
scrolls instead of overflowing with its hidden rows still taking presses.


## 5.0

**Rebuilt against DIR.Lib 10.0, and one list model instead of two.**

**The major is not the dependency's**, and it is worth saying so because the reflex is wrong here:
DIR.Lib 9.0 was a major too and this library went 4.32 to 4.33 across it, as SdlVulkan.Renderer went
7.x to 7.x. A rebuild is a minor. It is a decision taken for the 10.0 chain: `ScrollableList<T>` is
the most-used widget in this library and its navigation and scrolling are a different implementation
underneath, so the number says "the model moved" even though the API did not. Nothing here was removed
or renamed, and every existing test passed through untouched.

- **`ScrollableList<T>` is a `ListCursor` and a `ListScrollController`**, where it used to hold its own
  index, its own clamp and its own ensure-visible beside the engine's. It shared the tree and the hit
  test with a pixel list already; navigation and scrolling were the halves written twice, and "the same
  list steps differently under the arrows depending which surface it is on" is a difference nothing
  would have reported. Every one of the 36 existing cursor tests passed through the rebase unchanged,
  which is the evidence that the behaviour was already the engine's.
  - The walk is `ListCursor.Step`, handed the window of rows the list shows -- the cell-surface answer
    to what a pixel widget reads off its registered regions. So a step onto a row below the fold, a gap
    in the indices, and the stop at either end all behave the same on both surfaces by construction.
  - Scrolling into view hangs off `ListCursor.Moved` once, rather than being remembered at each of the
    four places that move the cursor.
  - The scrollbar is still drawn HERE, in box-drawing characters: the controller's painter works in
    pixel rects, which a cell grid cannot express. What is shared is the model the bar reports.
  - New: `ScrollableList<T>.CursorListId`, the list id the cursor is opened in.
- **`CellLayout` states its (absent) painted geometry** on the `TextInputHit` it registers.
  `HitResult.TextInputHit.Painted` is required in 10.0, and `default` now SAYS that this surface does
  not resolve a press to a character -- a terminal reports a cell, and the caret moves with the arrows.
- **A field is focused through `TextInputFocus`**, `TextInputState.Activate` and the `IsActive` setter
  having become internal. No production code here did either; the paint tests say it the way a host does.

## 4.37

**Rebuilt against DIR.Lib 9.4.** Three additions to `Layout.Node.Wrap`, all of which a cell surface
gets for free because the wrap engine is shared: `FirstLineReserve` (only the FIRST line stops short,
so a run flows UNDER a floated corner instead of beside it on every line the way a `Dock` would),
`LeadingGap` on a child (group separation that is suppressed when the child starts a line, where a
spacer node between groups would indent the wrapped row), and `MaxLines` (past the cap the tail is
DROPPED rather than clipped -- a clipped child still registers its region and keeps taking the clicks
aimed at whatever covers it).

Nothing in Console.Lib calls them yet. This is a currency rebuild, so the declared dependency range
moves and nothing else does.

## 4.36

**Rebuilt against DIR.Lib 9.3**, which adds `Layout.Builder.Dropdown` and `PopoverState.ContentKeys`.
Nothing here changes: the rebuild exists because a consuming surface has to be compiled against the same
engine the rest of the chain is, and 9.1 is the reason that is mandatory rather than a nicety -- an
optional parameter added to a record's primary constructor is source-compatible and a BINARY break, so a
Console.Lib built against 9.0 threw `MissingMethodException` on every terminal hit test against the
published 9.1.

The cell surface gains nothing automatically. `ScrollableList<T>` is still a second implementation of
`ListCursor` + `ListScrollController`, and rebasing it on those two is C1, still outstanding.

## 4.35

Rebuilt against **DIR.Lib 9.2** (from 9.1), the wave that gave the engine the router, the slider and the
popover. Nothing in 9.2 is a source break for this library and no cell code changed to accommodate it, so
the rebuild is mostly hygiene. One thing is not.

**The caret family grew a horizontal pair, and a cell glyph is the other half of adding one.**
`IconKind.CaretLeft` and `CaretRight` are new in 9.2, drawn there as filled triangles for the pixel
surface; this release spells them `◀` and `▶`, from the same block as the vertical pair so all
four share a weight. Without them both kinds fall back to the placeholder in every terminal.

Worth stating plainly, because it is the running cost of the one-node-two-drawings design: **adding an
`IconKind` upstream is a two-repo change**, and this is the half that is easy to forget, since DIR.Lib's
own tests pass without it. What catches it is
`CellLayoutIconTests.EveryIconKindHasAGlyph_SoNoneFallsBackToThePlaceholder`, which enumerates the enum
rather than listing the kinds it already knows, so a kind added upstream fails it the moment the pin
moves. That is how these two were found, before 9.2 shipped rather than after.

## 4.34

Rebuilt against **DIR.Lib 9.1** (from 9.0), and this time the rebuild is the fix, not the hygiene.

DIR.Lib 9.1 turned `HitResult.TextInputHit(TextInputState)` into `TextInputHit(TextInputState,
TextInputGeometry Painted = default)`. In source that is additive, and the 9.1 notes say so; in the
assembly it is not, because an optional parameter on a record's primary constructor REPLACES the old
constructor rather than adding beside it. `CellLayout.HitOf` constructs that record with one argument,
so 4.33, compiled against 9.0, throws `MissingMethodException` from every mouse hit test the moment a
consumer resolves DIR.Lib 9.1 next to it. It is the only site in this library that constructs the type,
and no source here changes: recompiling against 9.1 binds the new constructor.

Found on the package path, where CI and every consumer live. It is invisible on a dev box that builds
DIR.Lib from the sibling checkout, which is why it shipped: a sibling that pins `9.0.*` and a consumer
that moves to `9.1.*` unify silently on 9.1, and only the runtime notices. The lesson is DIR.Lib's to
carry (a record a sibling constructs gains a parameter through an explicit old-arity constructor, or
through a major); this entry is the half a consumer can act on.

## 4.33

Rebuilt against **DIR.Lib 9.0** (from 8.20).

**No code change here, and none was needed.** DIR.Lib 9.0's break is in the pre-layout scale's
currency: `ListScrollController.SetExtent`, `TapOrDragGesture.Arm`, `FloatingPalette`'s offsets and
the layout helpers' `dpiScale:` argument now take a `DesignScale` — surface units per design unit, per
axis — instead of a bare float. This backend calls none of them, which was checked rather than
assumed.

It is released anyway, and that is the point of a lockstep: a consumer holding two backends that pin
different DIR.Lib majors does not get a choice about which one wins, it gets whichever NuGet unifies
to. 9.0 is the first DIR.Lib major where that would be a break rather than a surprise.
*Later in 4.33:* `Console.Lib.Inspector` joined central package management. It had pinned inline on
the reasoning that a sidecar referencing nothing from the library should own its versions — true of
the dependency, but it put the numbers where no repo-wide sweep reads them, and both had drifted.
Versions are unchanged, so consumers see nothing.

*Later in 4.33:* republished so the **DIR.Lib floor this package declares** moves onto the 9.0 build
that takes `SharpAstro.Fonts` 1.12.901, and with it `SharpAstro.Png` 3.14. Nothing here changed: the
pin is `9.0.*` and floats onto it by itself. The publish is the whole of it. A package declares the
floor its own pack resolved, and NuGet hands a consumer exactly that floor for a transitive
dependency, never the newest — so anyone reaching Png only through this backend was restoring a
decoder six published families behind the Codecs repo, and would have kept restoring it however often
Fonts.Lib or DIR.Lib republished.

## 4.31

Rebuilt against **DIR.Lib 8.19** (from 8.9) and **SharpAstro.Codecs 3.14** (from 3.8), so the backend
is compiled and tested against the versions a consumer will actually load rather than relying on
NuGet unifying it upward by luck.

Ten minors of DIR.Lib is the widest gap any backend had. Two of them are worth naming:

- **8.13 moved the text baseline onto the FACE** rather than the measured ink of each run, which is a
  flagged behaviour change and the reason this bump is not a formality. It needed no code here: the
  cell surface positions text by cell, not by baseline, so the change lands entirely in the pixel
  renderer's favour — rows that used to stair-step now line up — and all 521 tests pass unchanged.
- **8.11 and 8.12 added three `IconKind`s** (`Search`, `Pan`, `IBeam`) for a tool palette, which the
  cell surface had no glyphs for. `CellLayoutIconTests` caught it exactly as designed: they were
  falling back to the "?" placeholder. Now mapped, each to a block a monospace face actually covers
  rather than to the pictograph that most resembles the pixel drawing — U+2315 TELEPHONE RECORDER for
  the lens (DIR.Lib's own note names it as the narrow-cell choice, and a cell is permanently the
  narrow case), U+271C HEAVY OPEN CENTRE CROSS for the pan, and U+2336 APL FUNCTIONAL SYMBOL I-BEAM,
  which is named for the shape it is asked to draw.

## 4.30

Local Markdown links didn't open. `[docs](docs/foo.md)` rendered as an OSC 8 hyperlink the same as any
`https://` link, but the target was the raw href verbatim -- a bare relative path, not a URI -- and
Windows Terminal (rightly) refuses to Ctrl+Click one, reporting "invalid link". Images already had a
host-supplied resolver for exactly this (`MarkdownImageOptions.Resolver`); links had no equivalent.

`MarkdownRenderer.Render` / `RenderLines` (and `MarkdownWidget.LinkResolver`) now take an optional
`Func<string, string>? linkResolver`, threaded through every place a link can appear -- paragraphs,
headings, lists, table cells. It rewrites only the OSC 8 target; the visible `(url)` text after the
label still shows the original href, so plain-text dumps and copy-paste are unaffected.

mdcat wires one up: an href that already parses as an absolute URI (`http(s)://`, `mailto:`, an
already-`file://` link, a rooted Windows path) passes through unchanged; a `#anchor`-only href is left
alone too, since there's nothing on disk to point at; everything else resolves against the document's
directory -- the same base dir local images already resolve against -- into a `file://` URI.

## 4.29

The debug inspector can drive a DRAG. It had exactly one pointer verb, `click`, which injects a press
and a release at the same cell with no motion between them, so no terminal app could have a drag
synthesized against it at all -- which meant anything that follows the pointer (a drag ghost, a
rubber band, a pan) was unverifiable end-to-end no matter how well it worked.

Four verbs now: `press`, `move`, `release`, and an atomic `drag` built from them.

**Prefer the stepped verbs, and this is the whole reason they exist.** An atomic `drag` lands in the
input queue all at once, so a consumer that coalesces motion -- drop the render when another event is
already queued, carry its damage forward -- correctly renders NONE of the intermediate positions. The
gesture completes, every report arrives, and nothing mid-drag is ever painted. So `drag` can prove a
gesture but can never prove the thing that follows the pointer; only one event in flight at a time
reproduces a human drag closely enough to observe it. Coalescing is what a well-behaved consumer does,
so this is not a niche case.

Two details keep the synthesized stream faithful to what a terminal can actually emit:

- **`move` is refused when no button is held**, rather than injected anyway. Mode 1002 is BUTTON-motion
  tracking, so a terminal never sends a hover report. Synthesizing one would let hover-driven behaviour
  pass a test through a door that is nailed shut in production -- the failure this prevents is a GREEN
  test, not a red one. This is a deliberate divergence from SdlVulkan.Renderer's inspector, which does
  have a bare `move`, because on a GPU host hover is real.
- **Motion is reported once per cell CROSSED**, not once per interpolation step: a terminal reports a
  position when it changes, and its resolution is a cell. Asking for more `steps` than the path has
  cells yields the cells, not repeats.

The MCP server exposes all four as tools.

## 4.28

Honours `TextTrim.Middle`, added in DIR.Lib 8.9 for a run whose two ENDS both carry meaning -- a file
path, or a filter-curve provenance line naming a product and its measured peak. Unlike `Shrink` and
`None`, this policy needs no degradation on a character grid: it is a character-count cut like `Start`
and `End`, so `CellLayout` implements it exactly rather than falling back to end-trimming.

The tie-break matches the one the single-cell case already made: the ellipsis takes the odd cell and
the head keeps the remainder, so at width 2 the tail is what goes.

## 4.27

Rebuilt against DIR.Lib 8.8, whose layout capture is now unconditional -- the arranged tree is what
damage-based repaint diffs against, so it is no longer gated on the inspector being attached. Nothing
in Console.Lib changes behaviour: a cell surface already paints by diffing (`CellBuffer`), which is the
model the pixel side has now adopted, and `LayoutInspection` survives as an obsolete no-op so no call
site here needed touching.

## 4.26

CellLayout maps DIR.Lib 8.3's IconKind.Plus and Minus: ASCII "+", and U+2212 MINUS SIGN rather than
the ASCII hyphen. The pair exists so the two marks line up in a stepper, and hyphen-minus is the one
character that reliably breaks that -- most faces draw it shorter and higher than the plus's crossbar,
being a hyphen first and an operator second. U+2212 sits on the same axis by definition, and comes
from the Mathematical Operators block the list icon already draws from.

It also fills a hole that had been open for four minor versions. CaretUp and CaretDown arrived in
DIR.Lib 7.23 and were never mapped here, so both rendered as the "?" placeholder on every terminal.
Nothing failed, which is exactly the problem: the fallback exists so a forgotten kind degrades rather
than throws, and that also makes it silent. They are U+25B2 and U+25BC now, filled to match the pixel
drawings, whose reason for being filled rather than chevrons applies here too -- one cell holds a
two-stroke chevron as a hairline with a hole in it, and hinting closes the hole first.

So the change that matters is the test. EveryIconKindHasAGlyph enumerates IconKind and fails on any
kind that falls back, which turns "the next person remembers" into something the build says out loud.
The vocabulary is documented as costing a drawing upstream and a glyph here, and nothing was
collecting the second half.

Requires DIR.Lib 8.3, a FLOOR rather than a follow, since the two enum members do not exist before it.
The pin therefore cannot move ahead of a published DIR.Lib: 8.3 goes to nuget.org first, this second.

## 4.25

No-code lockstep rebuild against DIR.Lib 7.29. Required rather than bookkeeping this time:
7.29 is binary-breaking (TextInputRenderer.Render returns the caret rect and takes a fallback
resolver, DropdownMenuState is generic, IPixelWidget gains Ui), and CellLayout links against
that assembly. Nothing in the TUI changes -- the cell painter reads TextInputRenderer.Colors,
which is untouched -- and the point of moving is that the graph keeps resolving ONE DIR.Lib
rather than two.

## 4.24

CellLayout paints DIR.Lib 7.28's Layout.Content.TextInput, so an editable field is ONE
declaration that works on a terminal and a GPU surface alike. Three things a cell surface
has to answer differently, each a decision rather than a limitation: the FILL is the field
(a one-row box cannot also carry a border, so focus is the background alone), the caret is
the terminal's REAL one via SetCaret (a painted block can be neither thin nor blinking), and
an over-long value SCROLLS rather than ellipsizing -- an ellipsis in an editable field sits
exactly where the text being edited belongs, and the caret would have no real cell to land
on. CellLayout.HitTest derives a field's hit from the CONTENT, matching the pixel painter, so
a field is clickable because it is a field. CellLayout.TextInputs(arranged) is the cell
answer to IPixelWidget.GetRegisteredTextInputs: it feeds TextInputInteraction's TabFields, so
a terminal host shares Tab cycling instead of hand-rolling it, in the order the fields were
painted. Describe names a focused field, because "which box has the keyboard" is the
question a text-input bug starts from and is otherwise invisible in a text dump.

## 4.23

Follows DIR.Lib to 7.21, whose Layout.CrossAlign this library gets for free: the cell
painter arranges through the same engine, so a TUI row can now centre its controls across
its axis with .CrossCenter() instead of padding the container. DIR.Lib 7.20 is in this range
too (an icon draws at its declared size, not stretched to its cell), which affects only the
pixel painter. No code change here.

## 4.22

The cell half of DIR.Lib 7.19's three theme marks. CellLayout maps ThemeLight /
ThemeSystem / ThemeDark to the geometric-shapes circles U+25CB / U+25D0 / U+25CF, so a theme
control authored once paints a sun, a divided disc and a crescent on a GPU surface and an
empty, half and full circle here. Deliberately NOT the sun and moon of U+2600..263F, which is
where the pixel drawings point: that block is pictographic and a monospace face is under no
obligation to carry it, and not gambling on coverage is the whole reason an icon names its
meaning instead of spelling a codepoint. The circles keep the light-to-dark ordering, which
is what survives the crossing to a single cell.

## 4.21

CellLayout paints DIR.Lib 7.18's Content.Icon: the same node the pixel painter constructs
from rectangles becomes a centred glyph here, because a character grid cannot draw those
rectangles. Grid is U+259E (quadrant blocks), List is U+2261, Auto is plain ASCII A -- one
cell has no room for its viewfinder brackets, and the meaning is what has to survive the
crossing. Every glyph is drawn from the ranges a terminal font is relied on to carry, which
is the same well every border, scrollbar and tree marker in this library already draws from.
Re-pins DIR.Lib 7.14 -> 7.18. Also adds a shared CellBufferViewport to the test project:
four test files each carried a private copy, and a fifth was the wrong answer.

## 4.20

Lockstep rebuild against DIR.Lib 7.14 (7.11 -> 7.14). No Console.Lib code change. Two of the
three minors in that range change measured text WIDTH, which reaches this package because it ships
pixel painters (RgbaImageRenderer, SixelRgbaImageRenderer) as well as the cell grid. The CELL surface
is untouched by both: there one character is one cell, whatever the font's metrics say.
DIR.Lib 7.12 is additive -- TextInputRenderer takes a palette, the shape TabBar got in 7.10 -- and is
the upstream half of this package's own TextInputBar theming.
DIR.Lib 7.13 bounds the SDF atlas's rasterize retry (a glyph that can never rasterize is given up on
instead of pinning IsDirty true forever) and ALSO, unannounced at the time and only written up in
7.14's notes, takes a whitespace advance from the font instead of borrowing the 'n' glyph's. In DejaVu
every measured space had been 1.99x too wide, so on a pixel surface a space-padded run now measures
nearly half a space narrower per space. Any column lined up with space padding therefore moves; pad
with U+2007 FIGURE SPACE instead, which a font defines to advance like a digit.
DIR.Lib 7.14 makes TextFit.ShrinkToWidth return a size it actually measured, so a run fitted with
TextTrim.Shrink no longer draws a fraction of a pixel past the rect it was just fitted to. Shrink is
opt-in and the default is End, so a caller that never asks for it renders byte-identically.
Released alongside SdlVulkan.Renderer 7.11 and WebGl.Renderer 1.18 rather than alone: a consumer
holding two backends built against different DIR.Lib minors unifies on the higher one by luck, not
by intent, which is how WebGl.Renderer twice ended up two minors behind.

## 4.19

TextBar.Caret(column, style): the caret for a bar whose text the CALLER composes. TextInputBar
derives the column from its own TextInputState, but a bar packing several fields into one line (tianwen's
site row: Lat / Lon / Elev) composes the string itself, so it passes the column in. The bar owns the
CLIPPING decision, because it owns the truncation -- a column the ellipsis ate, or one past the room the
right text left, withdraws the caret instead of parking it on a cell that shows something else. Caret is
opt-in per bar and, once called, that bar reasserts or withdraws every Render: a bar that never calls it
never touches the caret, so a status bar painted after the focused editor cannot erase the editor's
caret. A row squeezed to zero width withdraws too. ADDITIVE. 7 test cases.

## 4.18

The caret is the terminal's REAL cursor. TextInputBar and TextArea gain an opt-in
Caret(CaretStyle) that parks the actual cursor at the insertion point (DECSCUSR shapes 1-6;
BlinkingBar is the thin editor bar) instead of painting a reverse-video cell -- the terminal draws
and blinks the caret itself, which no cell paint can imitate: a painted caret can never be thinner
than a cell, nor blink without repaint traffic. Plumbing: ITerminalViewport.SetCaret/HideCaret
(default no-ops, so fakes and capture surfaces ignore them), TerminalViewport translates like any
cell write, and VirtualTerminal applies the request at the END of Flush -- after the cell diff,
retracted during the paint so a visible cursor never rides the runs (or a raw Sixel blit). Shape and
visibility emit only on a CHANGE (the pen's emit-less rule); position emits every time, because the
paint just moved the real cursor as a side effect of writing. Sticky until HideCaret: the focus
owner decides when the caret goes away, since an on-demand painter may not re-render every frame.
ColorMode.None suppresses it like every other escape. Dispose restores the user's configured shape
(DECSCUSR 0) iff one was ever set -- the shape is NOT alternate-screen state and would otherwise
survive into the shell prompt -- and hands a normal-buffer session its cursor back. Widgets land the
caret on the exact cell the painted block occupied: label + separator for the bar (surrogate pair =
one cell), gutter + the click mapping's cell accounting for the area (tab = TabWidth, pair = 1), so
a click and the caret it places round-trip to the same cell; a cursor clipped off the content area
withdraws the caret rather than leaving it standing on the wrong cell. Terminals without DECSCUSR
show their default cursor at the parked cell -- degraded to a block, never wrong. ADDITIVE: new
CaretStyle enum + default interface members. 24 test cases.

## 4.17

ConsoleSize reads the terminal's real size when stdout is REDIRECTED, which is the case
System.Console cannot answer: WindowWidth/Height size via GetStdHandle(STD_OUTPUT_HANDLE), and that
handle IS the pipe once output is piped or captured, so the properties throw "handle is invalid"
exactly when something is consuming our output. mdcat caught that and rendered at a hard-coded 80
columns; the console was still attached and still 120 wide, only the handle asked was the wrong one,
and because the number is a fallback rather than a failure nothing ever looked wrong -- output was
merely narrower than the window forever. CONOUT$ opened with CreateFileW names the ATTACHED CONSOLE's
active screen buffer independent of stdout, so GetConsoleScreenBufferInfo still answers; size comes
from srWindow (Right-Left+1, the edges being INCLUSIVE) and NOT from dwSize, whose height is the
scrollback -- commonly 9001 rows against a 25-row window, a wrong answer that looks like a right one.
Read at call time, so a live RESIZE lands on the next read instead of being baked in at startup; a
width passed at invocation could not do that. The handle is opened once per process and cached,
failure included (no console at all: a detached service, CI), because VirtualTerminal.Size is read on
every idle poll and nothing here attaches/detaches a console mid-run. VirtualTerminal keeps setting
_noConsole under a redirected stdout even though CONOUT$ can now measure the window: the DA1 and
cell-size probes WRITE to stdout and read the reply back, so clearing it would inject escape
sequences into the consumer's pipe and then stall ~200ms awaiting an answer that cannot arrive.
Measuring is safe; asking is not. mdcat's GetConsoleWidth and its byte-identical twin in
examples/MarkdownConsole both delegate to ConsoleSize.GetWidth() and are deleted. Non-Windows
behaviour is unchanged (System.Console throughout; no /dev/tty work). ADDITIVE: new public type, no
existing signature moves. 6 tests over the srWindow arithmetic -- the inclusive +1 and the dwSize
confusion are the two ways to be plausibly wrong here; the CONOUT$ handle path needs a real console
and stays untested by design, as the rest of WindowsConsoleInput is.

## 4.16

CellLayout states what the two NEW TextTrim members mean on a character grid (DIR.Lib 7.8, which
teaches the pixel painter to fit a run to its arranged rect). Neither is expressible here, so each gets
the nearest cell behaviour instead of falling through Ellipsize's not-Start branch by accident: Shrink
asks for a smaller face and a grid has exactly one size, so it end-trims (a shorter WHOLE run being
unavailable, the head is the next best thing); None asks to overflow, which here would overwrite the
neighbouring cells, so it hard-clips -- the same cut with NO ellipsis, because nothing should claim a
removal the author asked not to make. That degradation is what keeps one authored tree meaning the same
thing on a pixel surface and a cell one, which is the whole premise of sharing the tree. Repins DIR.Lib
7.7.* -> 7.8.*. 3 tests, one of which pins Shrink against End so the two cannot silently diverge.
Later in 4.16, no X.Y bump and NO published value changes: VersionPrefix and AssemblyVersion moved out
of the csprojs and into src/Directory.Build.props, next to the number they derive from. Both were
already derived here, so Console.Lib still builds 4.16.0.0 -- this is about there being one place
instead of four to forget. DIR.Lib and SdlVulkan.Renderer had the same restatement NOT derived and
shipped 6.4.0.0 and 6.11.0.0 for two majors; the family now states the rule once per repo, in the props.
One behaviour change, local only: Console.Lib.Inspector no longer carries VersionPrefix 1.0.0. It was
there to mark the inspector as separately versioned, but CI's solution-wide -p:Version overrode it on
every run, so nuget.org has only ever had it in lockstep (4.3.1341 first, 4.16.1511 latest, never a
1.0.0). The literal delivered no separate versioning and only made local packs disagree with published
ones; a local pack now reads 4.16.0, matching CI. Genuine divergence would need its own
VersionMajorMinor and pack step.

## 4.14

CellLayout honours Layout.Content.Text.Trim (DIR.Lib 7.7), so a run says which end it loses
when it does not fit. The painter always had to cut somewhere -- a cell surface measures in whole
characters -- and it always cut the tail, which is right for a label and useless for a path: every
path on a machine shares its head, so "C:\Users\seb\repos\so…" identifies nothing where
"…\ftw\Program.cs" is the part being read. Callers used to pre-truncate against the column width to
get the other behaviour, and a row's width is exactly what the engine took over in 4.10, so the
workaround stopped existing and path columns silently lost their filenames. At a width of one there
is no room for a glyph AND an ellipsis, so the cell goes to the surviving end's character rather than
to a lone "…" that says less. ADDITIVE: TextTrim.End is the default and the previous behaviour, so
every existing run paints byte-identically. Repins DIR.Lib 7.5.* -> 7.7.*. 10 tests.
4.15! - FIX: TreeView drew its scroll bar wherever the row left the cursor. The bar is written with a
bare Write, which was correct until 4.10 because a row was then one string of exactly contentWidth
cells emitted in sequence, so the cursor arrived at the bar's column by itself. Rows are layout trees
now: CellLayout positions per text run and leaves the cursor after the LAST GLYPH it drew, so the bar
landed immediately right of each row's rightmost text -- a different column on every row, reading as a
stray block beside every label rather than as a scroll bar. ScrollableList already positioned its own
bar; TreeView was missed in the 4.10 port. The widget's own class comment has documented
"col width-1: scrollbar" throughout, so the contract never changed -- only the code drifted from it.
It appears ONLY once the tree overflows, and looks exactly like a font that cannot draw a glyph, which
is how it survived being stared at directly. First TreeView tests in the repo: 4, two of which fail
without the fix, over a fixture with deliberately RAGGED label widths -- uniform labels put the
misplaced bar in one column and look identical to a correct one.

## 4.12

Lockstep rebuild against DIR.Lib 7.5, no code change here. 7.5 resolves a font by its DECLARED
family rather than by file identity, so every face in a family is reachable and a run that a face
cannot cover falls back per run instead of per request. Rebuilt to keep the whole sibling family on
one DIR.Lib.
4.13! - OSC 8 HYPERLINKS on the cell path. A node states a link by carrying a HitResult.LinkHit -- the
hit it already needed for the click -- and CellLayout paints that leaf's text inside an OSC 8 pair,
resolved through the same nearest-enclosing walk as the background, so a link stated on a wrapper
reaches the text under it. Reusing the hit rather than adding a Layout.Node property is what makes the
drawn region and the clickable region the same arranged rect by construction. Cell gains Link, and
CellBuffer MODELS OSC 8 instead of giving up on it: a link used to make the pen unmodellable, so every
linked cell was Opaque and re-emitted every frame -- invisible on one link, and on a file list where
every row carries one it bypasses the diff for the whole column while the emitted-cell count still
looks small. A linked row now diffs like any other. BREAKING: ICellSink gains SetLink(string?) with no
default implementation -- a sink that dropped it would emit frames that look complete and have lost
every link in them. The console sink emits an id= so a link the diff splits across runs stays one link
to the terminal. mdcat's inline links ride the same sequences (Osc8) and become diffable with them; the
inspector's `cell` verb reports "link" when there is one.

## 4.11

Lockstep rebuild against DIR.Lib 7.4, no code change here. 7.4 closes the asymmetry around
CellMeasureContext: since 4.10 a PIXEL-authored tree could be carried onto cells via
CellMeasureContext.PixelAuthored, but nothing carried a CELL-authored tree the other way, so
PixelMeasureContext gains per-axis scales and a matching CellAuthored factory (same nominal 8x16
cell). It also adds PixelWidgetBase Arrange/Paint/RenderLayout overloads that take the measure
CONTEXT rather than a bare dpiScale, which is what makes per-axis safe: dpiScale used to be threaded
separately into the measure context and the paint loop, two copies kept in step by hand, and a
per-axis context would have turned that into text painted at a size it was never measured at. All
additive; the scalar overloads delegate to the context ones with an isotropic context, so existing
callers paint byte-identically. Rebuilt so the whole sibling family sits on one DIR.Lib.

## 4.10

List and tree rows are LAYOUT TREES. IRowFormatter is deleted; ITreeNode.FormatNodeContent is
deleted. Both are replaced by a method returning a DIR.Lib.Layout.Node and taking the shared new
RowContext(Selected, SelectedColumn, ColumnCount). No compatibility shim, on purpose: a
default-implementation bridge is what lets a codebase sit half-ported, and a row that quietly kept the
old shape would keep all three defects below while appearing to work. The old contract was
`string FormatRow(int width, ColorMode, ...)` documented as "must include VT escape codes and pad to
the full width", so every row hand-rolled its own layout, padding, truncation and escapes. That cost:
(1) an inline button on a row had NO hit region -- no arranged rect to bind to, so a caller re-derived
its columns beside the drawing code, and since the row's usable width is not the viewport width (the
scrollbar takes a column once the list overflows) a right-aligned button drifted by one column exactly
when the list scrolled; (2) a row could not state a colour it did not own, because foreground-only
writes leaned on leftover SGR state -- which a real terminal forgives and 4.8's diffing cell buffer
cannot; (3) the same row is often also a GPU row, so authoring it twice let the two drift, which is how
a terminal row ended up missing a button its GPU twin had. `width` and `ColorMode` are gone as
parameters (the widget owns the rect it already computed; CellLayout owns the pen), and the
three-overload cascade collapses to fields on RowContext so the next capability adds a field rather
than a fourth rung an implementation can silently ignore. RegisterRowHits / RegisterRowSpanHits /
RowSpan are DELETED -- hits ride on .Clickable and resolve through the new DispatchRowHit, which tests
against the trees as last ARRANGED. That is what makes it correct: the four ways the old helpers could
silently disagree with the paint (pixel origin from the viewport offset, the header row, the SCROLLED
item index, the scrollbar column) are no longer expressible. HitTestRow is unchanged. ITreeNode keeps
Children / HasChildren / EnsureChildrenLoaded defaults -- those are optional BEHAVIOUR, not a second
way to satisfy one obligation. Port recipe in MIGRATION.md.

## 4.9

EnableCellBuffer seeds the size that Flush's resize-detection compares against. It did not, so the
field stayed (0,0) and the FIRST Flush of a buffered app always read as a RESIZE: it called Resize again,
which reallocates the back buffer and fills it with blanks, discarding everything the frame had already
painted. What reached the screen was only whatever happened to be written AFTER that flush. The reason
this hid behind 4.8's five fixes is that the two consumers that found those repaint unconditionally every
frame, so frame two restored the loss and the bug was a one-frame flicker at startup. An app that paints
ON DEMAND and leaves cells standing has no frame two: periodic-table-viewer renders on selection change,
so its table, header, detail panel and status bar were destroyed permanently and the terminal showed only
its orbital panel -- which survived precisely because it blits Sixel BEFORE writing its text, putting that
text after the wiping flush. Diagnosed with 4.8's own accounting: ~12.7k flushed cells for a 202x63 grid
is exactly one full-screen repaint, and CollectFlushDiagnostics named the surviving runs as the orbital
column alone. NOT unit-tested: the seed is only observable through Flush, which needs Size, which needs a
real console -- the same wall 4.8 hit for its cursor-move fix, and there is no pure function to extract
here. Verified against the running TUI through the debug inspector instead.

## 4.8

The diffing cell buffer survives contact with a real app. TianWen's TUI turned it on and exposed
five latent bugs, four of them the same shape: RELYING ON LEFTOVER TERMINAL STATE, which a live terminal
forgives and a buffer that must name a colour per cell cannot. (1) VtStyle treated alpha zero as a colour
and emitted it as opaque BLACK; a terminal cell does not composite, so alpha zero means UNSTATED and now
emits SGR 39/49 (the terminal's default), which the buffer's parser round-trips as a modelled pen rather
than degrading the cell to Opaque. (2) CellLayout painted text foreground-only, inheriting the background
from whatever SGR the previous write left behind -- so a row's colour depended on which SIBLING painted
first, and rows following a Reset went black-on-black (TianWen's Guider/Camera rows rendered as gaps).
Paint now resolves a text cell's background from the TREE via a depth-keyed stack of enclosing
backgrounds; the rounded-corner clip states its quadrant's backdrop the same way. (3) The cell sink
emitted ReverseOn and never ReverseOff, so one reversed cell (a text cursor) inverted everything painted
after it -- headers became solid bars. Reverse is now stated in both directions on change. (4) THE BIG
ONE: TerminalViewport.SetCursorPosition called parent.Flush() per cursor move, which on a buffered
terminal ships the HALF-PAINTED diff -- background blanks over the old text, then each label flushed back
one by one. On screen that is erase-then-redraw at exactly the repaint cadence: TianWen's once-per-second
top-bar flicker, which survived four fixes aimed at the emitted bytes because the bytes were right and
their TIMING was not. A cursor move now does nothing but translate and forward; only the frame's owner
flushes, and the sink's own moves ride the SAME byte stream as the glyphs (CUP escape, not Win32
SetCursorPosition -- one ordered sequence, one delivery mechanism). (5) Unrelated but found by the same
user: the byte table special-cased 0x08 as Backspace, SHADOWING the general 0x01..0x1A -> letter+Ctrl
rule three lines below it -- Ctrl+H was the one letter no app could bind, while the Backspace KEY sends
DEL 0x7F, which the table already handled. The special case is deleted, nothing else changed.
Diagnostics shipped with the fixes, because the flicker was only found by measuring: VirtualTerminal
exposes FlushedCellsTotal / FlushedOpaqueCellsTotal (TOTALS, deliberately -- a per-last-flush read is how
the mid-paint flush hid from the first version of the accounting while being the whole problem), and
CellBuffer.CollectFlushDiagnostics records each emitted run's position and text, answering WHICH cells
went out -- the question the front buffer cannot answer after the fact, because its final state always
looks right. Re-pins DIR.Lib 7.2.* -> 7.3.*.

## 4.7

The inspector's `key` verb carries MODIFIERS, so a chorded binding is drivable at last. It hardcoded
ConsoleModifiers zero, which made every chord unreachable -- Chess.Console flips its board on Ctrl+F and
no driver could ask for it. The real byte parser already handled this (a terminal sends Ctrl+letter as one
control byte, decoded to (ConsoleKey.A + n, Control) at VirtualTerminal.cs:732), so what is injected now is
exactly what a keypress produces and the app's genuine binding is exercised, not an inspector-only path.
Spelling follows the SDL inspector's `mods` string -- substring-matched, case-insensitive, so "Ctrl",
"ctrl+shift" and "CtrlShift" all work -- so one convention covers both inspectors. DIVERGES from SDL in
one way, on purpose: unrecognised modifier text is REFUSED rather than resolved to None. Dropping it would
deliver a bare key, and a bare key is often a different valid binding rather than a no-op (bare `f` is
chess's file-f selector), so the failure would read as the app ignoring a correct chord. The reply echoes
the resolved modifiers for the same reason. The sidecar's `key` tool gains an optional `mods` parameter and
a Json.Obj to build it, mirroring SdlVulkan.Renderer.Inspector's.

## 4.6

The MCP sidecar stops using reflective JSON. Library UNCHANGED; the sidecar rides this version
prefix, so shipping it needs a bump. It escapes its own strings now instead of calling
JsonSerializer.Serialize, which throws at runtime under trimming or AOT (both set
JsonSerializerIsReflectionEnabledByDefault=false) even for a plain string. That is not hypothetical: the
same call in the APP half failed exactly that way against Chess.Console, surfacing as a socket that closed
the instant it was written to. A `dnx` tool is a plausible future AOT candidate, so leaving it armed on the
driver side made no sense. It cannot reuse DebugInspectorCore.Quote -- that is behind #if DEBUG and so is
absent from a published DIR.Lib -- hence a local copy, which also keeps this project referencing nothing
from the framework. (SdlVulkan.Renderer's in-process inspector already avoids the serializer for the same
reason, with a comment about IL2026/IL3050; its sidecar still has the call.)

## 4.5

The discovery `kind` for a terminal is "tui", not "console". DIR.Lib 7.2 introduced the field so a
sidecar can filter replies to surfaces it knows how to drive, and "tui"/"sdl"/"webgl" is the vocabulary
worth keeping -- "console" named the library rather than the surface, and pairs badly with "sdl". Renamed
while nothing outside these repos depends on it. The sidecar accepts BOTH, because 4.4 shipped the older
word for one afternoon and dropping it would make that build invisible rather than merely mislabelled.

## 4.4

ConsoleDebugInspector.Detached: the same verbs with NO transport, no TCP listener and no multicast
bind. Added because the 4.3 tests opened a real socket for EVERY assertion, and almost none of them were
about the wire: what a row of cells reads back as, how a key name maps, where a click's pixel centre
lands. Driving that through a socket makes each one depend on port availability and on joining a
multicast group, for nothing. Invoke() was already the seam; only construction had to stop starting the
server. The unit tests now run socket-free (11 in ~50ms, down from ~300ms) and ONE test carries
Trait Category=Functional for the wire contract -- id echoed back, unknown verb answered as an error.
`dotnet test --filter Category!=Functional` is now a meaningfully hermetic run.

## 4.3

A front/back CELL BUFFER with a diffing flush, plus the terminal backend for DIR.Lib 7.1's
DebugInspectorCore. Console.Lib was immediate-mode: a widget wrote its whole region as one string of SGR
plus padded text, which is invisible for a redraw the user asked for and very visible once a second on a
clock -- every cell in the row repainted, padding included, which reads as a FLASH. TianWen hit exactly
that. CellBuffer emits only what changed: a 40-cell clock row rewritten in full per tick emits ONE cell.
Write() parses the SGR Console.Lib itself generates back into a pen; anything outside that vocabulary
(an OSC hyperlink from mdcat, a cursor move, \e[1m bold) makes the pen unmodellable and its cells Opaque
-- always re-emitted, never diffed, degrading to the old behaviour instead of being modelled wrongly. An
unrecognised SGR PARAMETER goes opaque too, because a pen that is only mostly right shows up as a MISSING
repaint, the one failure a diff must not have. A Sixel blit writes pixels through OutputStream, which the
buffer never sees, so MarkImage declares that region and the diff never writes a glyph into it.
OPT-IN via VirtualTerminal.EnableCellBuffer(): every consumer currently relies on immediate writes, so
flipping the default would change mdcat and every hosted app at once. Unbuffered cost is one null test.
ConsoleDebugInspector is the inspector's first backend, and its CELL PLANE is what a GPU surface cannot
offer: the screen readable as TEXT ("the status bar reads `White to move.`") straight off the FRONT
buffer -- what was actually emitted, not a parallel model that can drift. Verbs: screen, row, cell,
appState, inputLog, key, click, size. Injected input goes through a DEBUG-only queue on VirtualTerminal,
drained ahead of the real stream so a synthetic event cannot land mid escape sequence. Inspector and
queue are both #if DEBUG (401 tests in Release, 412 in Debug); the cell buffer ships in both.
Console.Lib.Inspector 1.0 ships alongside: a published MCP-server package (PackageType=McpServer,
consumed via `dnx Console.Lib.Inspector`) that DISCOVERS running Debug-build TUI apps and drives them.
It references nothing from Console.Lib -- it speaks the JSON protocol -- because the in-process half is
#if DEBUG and a sidecar linking the library would be coupled to a configuration it cannot see. Tools:
list_instances, screen/row/cell, app_state, input_log, key/keys/click, size, ping. Filters discovery to
kind=="console" (DIR.Lib 7.2), so a GPU app answering the same multicast group is not offered `screen`.
Re-pins DIR.Lib 6.23.* -> 7.2.* for DebugInspectorCore + discovery.

## 4.2

SixelEncoder.Encode takes a `reserved` colour list: entries claim palette indices 0..n-1 before
any frequency ranking, and keep them whether or not the frame contains a pixel of them. The palette is
otherwise chosen purely by pixel FREQUENCY, which is right for flat regions and wrong for anything that
carries meaning in a few pixels. Measured on a real chess board render: 1966 distinct colours for 255
slots, THREE of them (background + the two square fills) covering ~95% of the surface, and the
255th-ranked colour occupying twelve pixels -- the rest of the budget consumed by glyph antialiasing. A
selection tint or a 3px last-move border is ranked against that tail on area alone, and when it loses,
FindNearest snaps it to the closest survivor; since the survivors are overwhelmingly near-duplicates of
the background and the board, losing does not shift the hue slightly, it makes the accent INVISIBLE.
Reserving also makes the index stable, which two things need: a partial strip re-derives its palette
from that strip's histogram alone and could otherwise represent the same accent differently from the
full frame before it, and an animated stream would reshuffle indices every frame as the histogram
shifts (shimmer, plus no possibility of inter-frame delta encoding). A list of 255 entries leaves the
frequency pass nothing to allocate and so IS a fixed palette -- the limit case is deliberate, so
animation needs no separate mode. SixelRgbaImageRenderer.ReservedColors feeds BOTH encode paths.
Default empty = historical behaviour byte for byte, which the pinned output hashes assert.

## 4.1

ALSO: CellLayout softens a filled rect's corners with three-quadrant blocks (U+2599, U+259B,
U+259C, U+259F) instead of the arc glyphs 3.14 introduced. A filled rect and a bordered one want
different glyphs and this is the filled one: an arc is a thin STROKE, so a corner cell drawn that way is
~90% parent colour and reads as a bite punched out of the card rather than a softened corner (on
TianWen's home board -- a blue card on a near-black page -- it read as damage). A three-quadrant block
covers three quarters of the cell, so the corner loses a QUARTER cell rather than a whole one, which is
the smallest bite a character grid can express. No arc branch remains: both FillCells call sites are
gated on a fill and the layout DSL has no border chrome, so an unfilled rounded box is currently
unexpressible -- if Layout.Node gains a border, the arcs are what should render ITS corners, at that
call site. RoundCorners -> ClipFilledCorners (private).

ConsoleInputMapping stops classifying mouse MOTION as a press. xterm mode 1002 reports pointer
movement with the HELD BUTTON still in the button field and IsRelease false, and ToInputEvent asked only
"is this a release?", so every motion report became an InputEvent.MouseDown at the pointer. MouseEvent has
documented IsMotion as a drag report since it was added; the mapping simply never consulted it, and
InputEvent.MouseMove existed in DIR.Lib and was never produced. For a consumer that acts on MouseDown this
is not cosmetic: a click whose pointer drifts one pixel is delivered TWICE, and a drag is delivered as a
click on every cell crossed. Found in Chess.Console, where the second delivery landed after the engine had
already replied and so re-selected the piece the player had just moved (legal-move hints and all), and
where dragging with a piece selected would play a move at whatever square the pointer passed over.
Thumb-drag consumers improve too: ListScrollController wants MouseMove and was never getting it in a
terminal. Motion now maps to MouseMove; the wheel check still comes first, so a wheel report carrying the
motion bit stays a Scroll.
4.0! - a layout tree can finally cross surface kinds. CellMeasureContext hardcoded one design unit =
one cell, which is right for every hand-written TUI tree (RowH(1) is one row) and wrong for a tree
authored on a pixel surface (RowH(16) is one line of text). The convention belongs to the TREE, so it
is now a constructor parameter with two presets: CellAuthored (1:1, the default) and PixelAuthored (a
nominal 8x16 cell). MAJOR because this is the capability the layout stack had been claiming without
delivering -- Layout.Node was always shared and Engine.Arrange always generic, but no tree had ever
crossed between a pixel surface and a terminal, since a 250-unit card became 250 COLUMNS: type-correct
and geometrically meaningless. Needs DIR.Lib 6.23 because the conventions differ by a DIFFERENT factor
PER AXIS (250 units is 31 columns across but 8 rows down) and one scalar could not say that, hence
ToSurfaceX / ToSurfaceY; the axis-free ToSurface (corner radius) resolves against the COLUMN size, the
finer of a terminal's two resolutions. Proven end to end by TianWen's home board: one HomeBoardLayout
tree, one palette, one card projection, rendered by both the GPU tab and the TUI tab. Existing callers
are unaffected -- the default is still 1:1 -- so the break is in what the type MEANS, not in what
compiles.

## 3.16

ScrollableList.HitTestRow: the same geometry read in the opposite direction, for a host that
resolves a click when one arrives rather than registering regions up front and so has nowhere to put
a ClickableRegionTracker. Pixel point in; item index, item, and the column WITHIN the content area
plus the content width out. Null for the header, the scrollbar column, outside the viewport, or a row
past the last item. The scrollbar column is why this belongs in the widget: Widget.HitTest reports it
like any other column, so a host dividing a row into fields by Viewport.Size.Width treats clicks on
the track as content -- and whether a scrollbar shows depends on the item count, so it changes under
the caller. Returning the content width alongside the column is what keeps them out of it.

## 3.15

ScrollableList.RegisterRowSpanHits: clickable spans WITHIN a row (inline buttons), the
column-range counterpart to 3.14's whole-row RegisterRowHits. Both now share one ForEachVisibleRow
walk, so the four things that must be right (origin from the viewport OFFSET, the header row, the
SCROLLED item index, the scrollbar column) are computed once instead of per call site. Spans clamp
to the content width, so int.MaxValue means "to the end of the row" and cannot overlap the
scrollbar. New public RowSpan record struct.

## 3.14

CellLayout honours DIR.Lib 6.21's Layout.Node.CornerRadius: a non-zero radius knocks one
cell off each corner of a background fill and draws an arc glyph there (U+256D..U+2570), so one
tree renders rounded on both the pixel and cell surfaces. The radius MAGNITUDE is ignored -- a grid
cannot round by fractions of a cell, and Unicode has arc forms for corners only (no rounded tee or
cross), so one cell is the honest approximation; skipped below 3x3 where the corners are the shape.
ScrollableList.RegisterRowHits binds a clickable region per visible row, so a host stops
reconstructing the widget's geometry: the pixel origin is viewport OFFSET x cell size, row 0 is
ScrollOffset and not item 0, the header steals a row, and the scrollbar column must be left alone
or the thumb can never be grabbed. Every host had a slightly different version of that arithmetic.
Lockstep rebuild against DIR.Lib 6.21.

## 3.13

Shared table rendering. BorderStyle / BorderChars (Light, Heavy, Double, Rounded,
Ascii) and TextTable.Render are the one place box-drawing junctions and column-width
arithmetic live; the markdown renderer's four private table helpers were deleted in favour
of it, so mdcat picks it up transitively with no change of its own. Column widths measure
via VisibleLength, so SGR escapes in a cell do not inflate the column. TerminalViewport.UpdateGeometry
widens internal -> public so a layout tree can host a widget at a Fill leaf and re-point it
per frame. Lockstep rebuild against DIR.Lib 6.20.

## 3.3

Lockstep rebuild against DIR.Lib 6.0 (layout namespace + Layout.Builder DSL).

## 3.1

Markdown images. MarkdownRenderer gains a MarkdownImageOptions
parameter: an image alone on its own line (![alt](src)) rasterises via the
same Sixel / sextant / half-block path as display math (BoxRenderer.EncodeImage),
decoding through StbImageSharp; inline / unresolvable images fall back to alt
text. mdcat wires a local-file resolver (no network). Repins DIR.Lib -> 5.1.*
for the new MdImage AST node.

## 2.17

ScrollableList and TreeView gain opt-in AutoHandleWheel / WheelStep
properties. When set, HandleMouse auto-routes wheel events (button 64/65)
into HandleWheel at the configured step. Default off keeps existing wheel
consumers — which do their own button-64/65 dispatch — unaffected.

## 2.16

MarkdownWidget gains MathMode + MathFontPath properties, so widget
consumers can opt display-math blocks ($$ … $$) into the pixel-render path
(Sixel / sextant / half-block) without bypassing the widget and reaching
for MarkdownRenderer.RenderLines directly. Defaults stay at single-row
Unicode, so existing callers are unaffected.

## 2.15

Mhchem Phase-2 picks up box layout in display math. TryRenderMathBox
now expands \ce{...} via DIR.Lib.Markdown.Mhchem.ToLatex (paired with the
DIR.Lib 4.2 chem-to-LaTeX rewrite). Display chem inside $$ … $$ rasterises
via the same Sixel / sextant / half-block dispatcher as math.
