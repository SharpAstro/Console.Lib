# Console.Lib

A .NET library for building terminal applications with dock-based layouts, widgets, mouse/keyboard input, VT styling, and Sixel graphics rendering. AOT-compatible, targeting .NET 10.

This repo also ships **[mdcat](src/MdCat/README.md)** — a `cat`-for-Markdown CLI built on the library (see [below](#mdcat--cat-for-markdown)), and **[imgcat](src/ImgCat/README.md)**, the same for images.

[![CI/CD](https://github.com/SharpAstro/Console.Lib/actions/workflows/dotnet.yml/badge.svg)](https://github.com/SharpAstro/Console.Lib/actions/workflows/dotnet.yml)

## Features

- **Dock-based layout** — top/bottom/left/right/fill panels that recompute on terminal resize, built on DIR.Lib's surface-neutral `DockLayout<T>` engine
- **Cell-surface layout** — `CellLayout` paints DIR.Lib's arranged `LayoutNode` trees (the same ones the pixel painter uses) to character cells, with click-region hit-testing
- **Widget system** — `TextBar`, `TextInputBar`, `TextArea`, `ScrollableList<T>`, `TreeView<T>`, `Canvas<TSurface>`, `MarkdownWidget`, `MenuWidget`, `CellMeter`, `CellGauge` (a `ScrollableList` or `TreeView` row hosts either through `PaintFill`: the row keeps a keyed Fill leaf and paints it itself, clipped to the row's content; `CellMeter` is a progress bar with an optional pace marker, meaning an even pace, and an optional label such as the percentage written inside the bar, its text colour chosen per cell to read at 4.5:1 on a background track and on the fill under `Shade`. Its track is either an opaque background colour, with an eighth-block edge, or `CellMeterTrack.Shade`: a ░ track and a quarter-shade edge with no background, which reads on dark and light palettes in the theme's own colours; a label in a `Shade` track takes the track colour on a background the terminal chooses, so the 4.5:1 guarantee does not cover it unless the palette knows the terminal's background)
- **Lines an app builds itself** (a status line or a log line rather than a screen): `LineViewport` paints a widget such as `CellMeter` into a string; `VtText.Width` counts the columns text takes with its escapes skipped (East Asian Wide and emoji as two), and `VtText.Clip` cuts it to a width with an ellipsis, closing a style or an OSC 8 link left open; `Osc8` writes hyperlinks, and `VtStyle.BoldOn`/`BoldOff` and `ReverseOn`/`ReverseOff` the pen attributes
- **The terminal's own colours** (`TerminalPalette`): a full-screen app's `VirtualTerminal` asks the terminal (OSC 4, 10, 11); a program that cannot ask takes `TerminalPalette.FromEnvironment()`, which reads the Windows Terminal profile's scheme, following a light/dark pair by the desktop's mode (SharpAstro.AppShell), and where the palette is not known assumes Windows Terminal's Campbell 16 colours. `CellMeter` judges contrast on it, so a 16-colour label picks the right side on the theme in use
- **Sixel graphics** — high-performance encoder (14× faster than ImageMagick's built-in Sixel writer); plus Unicode sextant and half-block fallbacks for terminals without Sixel
- **VT styling** — `VtStyle` with 16-color SGR and TrueColor modes, automatic capability detection; `StreamColor` colours a CLI's plain stdout or stderr (off when redirected or under `NO_COLOR`, Windows VT switched on per stream)
- **Markdown + LaTeX rendering** — headings, tables, lists, fenced code, inline `[text]{color}` syntax, OSC 8 hyperlinks for clickable links, inline + display math (`\(...\)`, `$$...$$`, `\[...\]`), `\ce{...}` chemistry markup, and images (`![alt](path)` rasterized to Sixel / blocks, with alt-text fallback). Parsing is driven by LALR.CC grammars in [DIR.Lib.Markdown](https://github.com/SharpAstro/DIR.Lib); Console.Lib is the VT-output layer. `MarkdownOutput` writes it to a CLI's standard output as mdcat does, with an `OutputFormat` (`auto`, `rich`, `markdown`, `plain`) for an `--output-format` option.
- **Input handling** — unified keyboard + mouse events with UTF-8 codepoint decoding, SGR mouse tracking in alternate screen
- **Menu system** — arrow-key navigation, digit shortcuts, mouse support, alternate/normal mode
- **Cross-platform** — Windows VT I/O via Win32, native VT100 on Unix/macOS

## Quick start

```bash
dotnet add package SharpAstro.Console
```

```csharp
var terminal = new VirtualTerminal();
await terminal.InitAsync();

terminal.EnterAlternateScreen();

var panel = new Panel(terminal);
var statusBar = new TextBar(panel.Dock(DockStyle.Bottom, 1));
var main = panel.Fill();

statusBar.Text(" Ready").Style(new VtStyle(SgrColor.BrightWhite, SgrColor.BrightBlack)).Render();
```

## mdcat — `cat` for Markdown

**mdcat** is a tiny CLI that renders a Markdown file (or stdin) to styled terminal
output using Console.Lib's `MarkdownRenderer` — headings, bold/italic, lists, tables,
fenced code, OSC 8 hyperlinks, LaTeX math, and local images (Sixel / sextant /
half-block, auto-detected). Color support is auto-detected, with a richer GitHub-Dark
palette on truecolor terminals.

```bash
dotnet tool install --global SharpAstro.Mdcat   # .NET global tool (needs the .NET 10 runtime)
dnx SharpAstro.Mdcat README.md       # or run it once, without installing (.NET 10 SDK)
mdcat README.md                      # render a file
cat notes.md | mdcat -               # render from stdin
```

Prebuilt, self-contained native-AOT binaries (no runtime required) for Linux / Windows /
macOS on x64 and arm64 are on the [Releases](https://github.com/SharpAstro/Console.Lib/releases)
page. See [`src/MdCat/README.md`](src/MdCat/README.md) for all options, install methods,
exit codes, and math-font details.

## Building

```bash
dotnet build src/Console.Lib
dotnet test src/Console.Lib.Tests
dotnet run --project src/MdCat -- README.md   # build & run the mdcat CLI in place
```

## Debug builds (`SharpAstro.Console.Debug`)

`ConsoleDebugInspector` (the live inspector the `SharpAstro.Console.Inspector` MCP sidecar drives, which has [its own README](src/Console.Lib.Inspector/README.md)) ships in the Release
`Console.Lib` too, from 5.27. It is inert: set `DIR_INSPECTOR=1` and `DIR_INSPECTOR_TOKEN=<a secret>` in the app's
environment to start it, and run the sidecar with the same `DIR_INSPECTOR_TOKEN`, which it sends with every request.
With them unset nothing listens, and `DIR_INSPECTOR=1` without a token refuses to start.
A trimmed or NativeAOT published app has no inspector at all unless it was published with
`-p:DirInspectorSupport=true` (DIR.Lib's feature switch, `DebugInspectorCore.IsSupported`): the default publish drops
the verbs and the command server, and `DIR_INSPECTOR=1` then only prints one `trimmed out of this build` line on stderr.
`tools/inspector-aot-probe` is the proof.

`SharpAstro.Console.Debug` is the same library at the same version, built Debug, and it depends on `SharpAstro.DIR.Debug`; other
`#if DEBUG` types are only in it. Reference one or the other by configuration (Visual Studio needs a
restore after switching):

```xml
<ItemGroup Condition="'$(Configuration)' == 'Debug'">
  <PackageReference Include="SharpAstro.Console.Debug" Version="6.0.*" />
</ItemGroup>
<ItemGroup Condition="'$(Configuration)' != 'Debug'">
  <PackageReference Include="SharpAstro.Console" Version="6.0.*" />
</ItemGroup>
```

## Documentation

See [`src/Console.Lib/README.md`](src/Console.Lib/README.md) for the full API reference, architecture diagram, and detailed usage guide.

## License

[MIT](LICENSE)
