# SharpAstro.Console.Inspector

An MCP server that lets an AI agent see and drive a running terminal app built on
[SharpAstro.Console](https://www.nuget.org/packages/SharpAstro.Console). It finds the apps that have their inspector
on, reads their screen as text, reports what the app thinks is happening, and injects keys and mouse input. It is a
.NET tool; the command is `console-inspector`, and it speaks MCP over stdio.

```bash
dotnet tool install -g SharpAstro.Console.Inspector
```

## Use it from an MCP client

An MCP client starts it as a child process. Without installing anything, `dnx` fetches and runs it:

```json
{
  "mcpServers": {
    "console-inspector": {
      "command": "dnx",
      "args": ["SharpAstro.Console.Inspector", "--yes"],
      "env": { "DIR_INSPECTOR_TOKEN": "the same secret the app was started with" }
    }
  }
}
```

## Turn the inspector on in the app

The inspector's in-process half ships in SharpAstro.Console itself. A Debug build of the app starts it; a Release
build starts it only when launched with `DIR_INSPECTOR=1` and `DIR_INSPECTOR_TOKEN` set to a secret, and the
inspector sends the same token with every request. With them unset the app listens on nothing. A trimmed or
NativeAOT app has no inspector unless it was published with `-p:DirInspectorSupport=true`.

## Tools

| Tool | What it does |
| --- | --- |
| `list_instances` | The running apps with their inspector on: pid, app, address. Start here. |
| `ping`, `size` | Whether an app answers; its grid and cell size. |
| `screen`, `row`, `cell` | The terminal as text, one row, or one cell with its colours and kind. |
| `app_state`, `input_log` | What the app thinks is happening; what input arrived and what it changed. |
| `key`, `keys`, `click`, `drag` | Drive it with keystrokes and mouse gestures. |
| `press`, `move`, `hover`, `release` | A gesture one event at a time, to look at the app between them. |

Every tool takes `instance`, the target's pid, which may be left at 0 when one app is running.

## Discovery

It reads DIR's per-user registry folder first and then asks on multicast `239.255.77.91:47892`; override with
`--group` and `--port`, or `CONSOLE_INSPECTOR_GROUP` and `CONSOLE_INSPECTOR_PORT`. `console-inspector selftest`
checks the bridge without MCP: it discovers an app, pings it, prints its screen and exits.

Up to 5.54 this package was `Console.Lib.Inspector`, now deprecated in favour of this id. More in the
[Console.Lib repository](https://github.com/SharpAstro/Console.Lib).
