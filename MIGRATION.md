# Migration notes

## 7.0 the raster types are SharpAstro.Raster's

Take `SharpAstro.Console` 7.0 (and `.Debug`, `.Inspector`, `SharpAstro.Mdcat`, `SharpAstro.Imgcat`) together with `SharpAstro.DIR` 14.0,
never a 6.x beside DIR.Lib 13 or 14: the types it takes moved assembly and namespace, so the 6.x binary does not load.

1. Move every SharpAstro codec package to 4.x together (`SharpAstro.Raster`, `.Svg`, `.Png`, `.Vector`, `SharpAstro.Codecs` and the rest),
   Fonts to 3.0. A 3.x Raster beside Codecs.Abstractions 4.x is CS0433 (`RGBAColor32` twice).
2. Add `<Using Include="SharpAstro.Raster" />` to the project (or `using SharpAstro.Raster;` per file) wherever `RGBAColor32`, `RgbaImage`
   or `ContentTransform` is named, for example a `MarkdownTheme` or `VtStyle` built with `new RGBAColor32(...)`. A recompile finds each place.
   `DIR.Lib.RGBAColor32` written out in full becomes `RGBAColor32`.
3. The glyph types and the rest of the move are DIR.Lib's: see the 13.0 and 14.0 sections of
   [its MIGRATION.md](https://github.com/SharpAstro/DIR.Lib/blob/main/MIGRATION.md).

## 6.0 the packages are SharpAstro.Console and SharpAstro.Console.*

Only package ids change (SharpAstro/.github#20); the code, the assemblies and the namespaces are 5.54's, so no
source changes. Move every reference at once, together with DIR.Lib's (DIR.Lib 12.0's MIGRATION.md):

| 5.x | 6.0 |
| --- | --- |
| `Console.Lib` | `SharpAstro.Console` |
| `Console.Lib.Debug` | `SharpAstro.Console.Debug` |
| `Console.Lib.Inspector` (`dnx Console.Lib.Inspector`) | `SharpAstro.Console.Inspector` (`dnx SharpAstro.Console.Inspector`; the command is still `console-inspector`) |
| `mdcat` (`dotnet tool install --global mdcat`) | `SharpAstro.Mdcat` (`dotnet tool install --global SharpAstro.Mdcat`; the command is still `mdcat`) |
| `DIR.Lib`, `DIR.Lib.Debug` | `SharpAstro.DIR`, `SharpAstro.DIR.Debug` |

Never keep an old id beside a new one: `Console.Lib` and `SharpAstro.Console` both carry `Console.Lib.dll`, and
`DIR.Lib` and `SharpAstro.DIR` both carry `DIR.Lib.dll`, so a graph with both fails on ambiguous types (CS0433). An
installed `mdcat` tool is uninstalled first (`dotnet tool uninstall --global mdcat`), since both ids install the same
command.

## 5.0 — nothing to migrate here; the migration is DIR.Lib 10.0's

**There is no Console.Lib break.** Nothing was removed or renamed, `ScrollableList<T>` keeps every
member it had, and every one of its existing tests passed through the release untouched. The major is a
signal rather than a barrier: `ScrollableList<T>`'s navigation and scrolling are a different
implementation underneath (DIR.Lib's `ListCursor` + `ListScrollController` rather than this library's
own index and clamp), and that is worth a number even though it is not worth a code change. Note that
a DIR.Lib major does NOT by itself major this library — 9.0 was one, and Console.Lib went 4.32 to 4.33
across it.

**What you do have to migrate is DIR.Lib's**, in [its MIGRATION.md](../DIR.Lib/MIGRATION.md) under
"10.0 the cuts". The two entries that reach a Console.Lib consumer:

- `TextInputState.Activate` / `Deactivate` and the `IsActive` setter are internal. A host focuses a
  field through `TextInputFocus`, which is at `WindowUiSettings.Focus`.
- `HitResult.TextInputHit` takes both arguments. A cell surface registering one itself passes
  `default` for the geometry, which is what `CellLayout` does and what it means: presses here resolve
  to a cell, not to a character.

One addition worth knowing about rather than migrating to: `ScrollableList<T>` now navigates and
scrolls through `ListCursor` + `ListScrollController` rather than its own index and clamp, so the
arrows behave identically on a terminal and on a GPU surface. Behaviour is unchanged — every existing
cursor test passed through the rebase untouched — and `ScrollableList<T>.CursorListId` is the list id
the cursor is opened in, for a consumer that wants to read it.

## 4.13 — `ICellSink` gains `SetLink`

Only implementors of `ICellSink` are affected. Everything else — rows, nodes, widgets, hosts — is
source-compatible, and gains hyperlinks by stating one.

```csharp
public void SetLink(string? url) { }   // a sink that does not model links
```

No default implementation, deliberately: a sink that silently ignored it would emit a frame that looks
complete and has lost every link in it, and the omission surfaces as "the paths stopped being clickable"
long after the sink was written.

### Stating a link

A node states one by carrying a `HitResult.LinkHit` — the hit it already needed for the click to work:

```csharp
Layout.Builder.Text(path, 1f, colour).WStar()
    .Clickable(new HitResult.LinkHit(uri), _ => Open(path));
```

`CellLayout` paints that leaf's text inside an OSC 8 pair. The link resolves through the same
nearest-enclosing walk as the background, so stating it on a row wrapper reaches the text underneath, and
an inner link overrides an outer one. Only text is wrapped — the padding and fills around it are not part
of the link, or a terminal underlines a hyperlink stretching across gaps with no text in them.

There is no `Layout.Node.Link` property on purpose. Reusing the hit makes the drawn region and the
clickable region the same arranged rect by construction; a second way to say it would allow a row that
underlines text it cannot click, or clicks text it does not underline.

### What changed underneath

`Cell` gains `Link`, and `CellBuffer` now models OSC 8 rather than giving up on it. Before, a hyperlink
made the pen unmodellable, so every linked cell was `CellKind.Opaque` — re-emitted on every frame, forever.
That is invisible for one link in a paragraph and ruinous for a list whose every row carries one: the diff
is bypassed for the whole column while the emitted-cell count still looks small. `LastFlushOpaqueCells` is
the number that shows it. A linked row now diffs like any other.

Other OSC sequences (a window title, a clipboard write) are unchanged and still go opaque.

## 4.10 — list and tree rows are layout trees

`IRowFormatter` is gone. `ITreeNode<TSelf>.FormatNodeContent` is gone. Both are replaced by a method
returning a `DIR.Lib.Layout.Node` tree, and both take the same new `RowContext`.

This is a hard break with no compatibility shim, deliberately: a default-implementation bridge would
let a codebase sit half-ported, and a row that quietly kept the old shape would keep the exact defects
below while appearing to work.

### Why

The old contract was `string FormatRow(int width, ColorMode colorMode, ...)`, documented as "must
include VT escape codes and pad to the full width". Every row therefore hand-rolled its own layout,
padding, truncation and escape sequences. Three consequences:

1. **An inline button on a row had no hit region.** There was no arranged rect to bind to, so a caller
   re-derived the button's columns next to the code that drew them and kept the two in step by hand.
   Worse, the row's usable width is *not* the viewport width — the scrollbar takes a column once the
   list overflows — so a right-aligned button drifted by one column exactly when the list scrolled.
2. **A row could not state a colour it did not own.** Foreground-only writes relied on whatever SGR
   state a previous write left in effect. A real terminal forgives that; the diffing cell buffer added
   in 4.8 cannot, because it must name a colour for every cell it stores.
3. **The same row is often also a GPU row.** A `Layout.Node` tree renders on a pixel surface too, so a
   row authored once serves both instead of being written twice and drifting apart.

`width` and `ColorMode` are no longer parameters: the widget owns the rect (it already computed it) and
`CellLayout` owns the pen. The three-overload cascade (`(width, mode)` → `(.., isSelected)` →
`(.., selectedColumn, columnCount)`) collapses into fields on `RowContext`, so the next capability adds
a field rather than a fourth rung an implementation can silently ignore.

### Porting a row

```csharp
// before
internal sealed class FileRow(string name) : IRowFormatter
{
    public string FormatRow(int width, ColorMode mode) =>
        $"{new VtStyle(SgrColor.White, SgrColor.Black).Apply(mode)}{name.PadRight(width)}{VtStyle.Reset}";
}

// after
internal sealed class FileRow(string name) : IRowLayout
{
    public Layout.Node BuildRow(in RowContext context) =>
        Layout.Builder.Text(name, 1f, Palette.Text).WStar().HStar();
}
```

Notes:

- **Font size is `1f`** for a cell-authored tree: one design unit is one cell
  (`CellMeasureContext.CellAuthored`, the default). Use `CellMeasureContext.PixelAuthored` — via
  `ScrollableList`'s overridable `MeasureContext`, or `TreeView.Measure(...)` — only for a tree shared
  with a GPU surface, where `RowH(16)` means one line of text.
- **Do not pad or truncate.** The row is arranged into its rect; overflow is clipped by the engine.
- **State the background you want** with `.Bg(colour)` rather than relying on an enclosing style.
  An unstated colour resolves to the terminal default (SGR 39/49), never black.
- **Selection styling** comes from `context.Selected`; read `context.Columns` (not `ColumnCount`) for the
  column count, because `default(RowContext)` cannot carry the primary-constructor default.

### Porting an inline button — the case that motivated this

```csharp
public Layout.Node BuildRow(in RowContext context) => Layout.Builder.HStack(
    Layout.Builder.Text(name, 1f).WStar().HStar(),                       // takes the slack
    Layout.Builder.Text("[X]", 1f).WFixed(3).HStar()                     // pinned to the right edge
        .Clickable(new HitResult.ButtonHit($"del{index}"), _ => Delete(index)));
```

Right-anchoring now just works: the row was arranged into the *content* width, so the button lands at
the real right edge with or without a scrollbar, and nothing computes a column.

### Porting the host

`RegisterRowHits`, `RegisterRowSpanHits` and `RowSpan` are **deleted**. Hits ride on the tree.

```csharp
// before — register regions up front, dispatch through a tracker
list.RegisterRowHits(Tracker,
    hitFor: (i, _) => new HitResult.ListItemHit("Profile", i),
    onClick: (i, _) => { list.MoveTo(i); SwitchToSelected(); });

// after — HandleMouse already moves the cursor, so act on it; row buttons dispatch themselves
if (list.HandleMouse(mouse)) { SwitchToSelected(); return true; }
if (list.DispatchRowHit(mouseX, mouseY) is not null) { NeedsRedraw = true; return true; }
```

`DispatchRowHit` resolves against the trees as last *arranged*, so it requires a `Render()` to have
happened — and that is what makes it correct: the four ways the old helpers could silently disagree with
the paint (pixel origin from the viewport offset, the header row, the *scrolled* item index, the
scrollbar column) are no longer expressible, because each row was arranged at the row it was painted on
and at the width it was painted at.

`HitTestRow` is unchanged and still returns the item behind a point — for context menus, drag sources and
hover, not for reaching a row's buttons.

### Kept on purpose

`ITreeNode`'s `Children`, `HasChildren` and `EnsureChildrenLoaded` keep their default implementations.
Those describe genuinely optional *behaviour* (a leaf has no children; lazy loading is opt-in), not a
second way to satisfy one obligation. `BuildNodeContent` has no default: a node that does not describe
itself has nothing to draw.
