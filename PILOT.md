# PILOT.md

What a plane can and cannot do in this repo. The node quotes this page whole into the planner, worker and reviewer
briefs, so it stays short. `CLAUDE.md` holds the architecture and conventions; this page holds only what a flight
needs to plan, build, check and land.

## Flight code

This repo's flights are coded `CON` and the issue number: the flight on issue 154 is `CON154`, on branch `flight/con154`.
A further flight on the same issue takes a letter, a to e (`CON154a`).

## What a plane can and cannot do

- A plane is a git worktree at `<repo>/.claude/worktrees/<code>` on `flight/<code>`. Work and commit only there. Do not
  push, open a PR or merge; the controller lands the flight. Leave nothing uncommitted, and put scratch output
  outside the plane.
- Sibling clones are not yours, and a plane cannot see them. `UseLocalDirLib`, `UseLocalSharpAstroCodecs` and
  `UseLocalAppShell` look for their clones at `..\..\..` from each project, which from a plane is `.claude/worktrees/`,
  where none lives. So a plane restores the pinned packages of `src/Directory.Packages.props`, as CI does.
- **Know which layer owns the change.** Layout, input routing, the wireframe core and the Markdown and LaTeX parsers are
  `DIR.Lib`'s; this repo paints them in cells. A rule both surfaces need goes into DIR.Lib, never as a copy here. That
  is its own flight there: `pilot follow-up SharpAstro/DIR.Lib --title ...`, never `gh issue create`.
- Its consumers (`tianwen`, `pilot`, `chess`, `LALR.CC`) cannot be built from a plane: a change's effect on one is named
  in the leg's report, not checked.
- No interactive terminal is reachable from a plane. Check output through what the tests read back (`CellBuffer`,
  `SixelReader`, `CellWireframe`), and say in the report what only a person at a real terminal can confirm (Sixel, the
  mouse, the caret, Windows VT input).
- Never wait with a job that sleeps or polls: use `pilot leg wait --for-file <path>` and end the turn. Long builds
  and test runs go through `pilot run -- <command>`. The machine is shared, so a job may wait its turn first.

## Build and check

Always `-c Release`, as CI does. Run from the repo root.

```bash
dotnet build Console.Lib.sln -c Release
dotnet test src/Console.Lib.Tests -c Release --no-build --filter "FullyQualifiedName~CellMeter"
```

- Tests are xunit.v3 with Shouldly on the VSTest runner, so narrow with `--filter "FullyQualifiedName~..."`. The whole
  suite is CI's; a leg runs the tests of its change.
- CI also packs the `SharpAstro.Console.Debug` twin and builds `tools/debug-twin-check` against it. The `SharpAstro.DIR`
  and `SharpAstro.DIR.Debug` pins move together, or that step fails.
- `tools/` is outside the solution and `tools/MathPerf` carries its own version pins: a pin moved in
  `src/Directory.Packages.props` is moved there too.
- Every SharpAstro codec package stays on one major: a mix fails with CS0433.
- A new sibling dependency gets its own `UseLocal*` switch, as the others have.
- Ask `ConsoleSize` for the terminal's width, never `Console.WindowWidth`, which throws on Windows when stdout is
  redirected.

## Compatibility and release

- **Merging to `main` publishes** the library, its debug twin, the inspector, `SharpAstro.Mdcat` and `SharpAstro.Imgcat`
  to nuget.org at one shared version. There is no preview package here, so a consumer waits for the release. The
  `mdcat` binaries are the maintainer's, released from an `mdcat-vX.Y.Z` tag; a flight never tags.
- Consumers compile against the published package, so a binary break is a real break even when every caller still
  compiles. A new member of a public interface gets a default body.
- A flight that adds API bumps `VersionMajorMinor` in `src/Directory.Build.props` (additive is a minor, a break is a
  major) and adds its `## Major.Minor` section to `CHANGELOG.md` in the same commit; a break also gets its steps in
  `MIGRATION.md`. Nothing derived from that number is hand-edited.

## How a flight merges

- main has no merge queue, but its ruleset requires **linear history** and refuses force pushes, so a PR lands by
  squash or rebase, never as a merge commit. Take main by a merge (`git fetch origin`, `git merge origin/main`), never
  a rebase, and never push with `--force`. A merge that resolved a conflict cannot be rebased onto main; say so in the
  leg's report, so the PR lands squashed.
- Keep a flight's commits few and each one whole.

## Writing

No em-dashes, and no `--` in their place: a full stop, a comma, a semicolon or parentheses. This holds for prose,
comments and commit messages. Keep existing comments unless they are outdated or wrong.
