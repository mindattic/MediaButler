# Desktop front doors and how they ship

| Program | What it is | State |
|---|---|---|
| `mediabutler.exe` | The console app: commands, interactive menu and MCP server | Unchanged |
| `MediaButler.Wpf.exe` | The Blazor window (WPF) | **The default desktop window** until the parity check passes (MB-T156) |
| `MediaButler.Electron.exe` | The Electron window, over `MediaButler.UiHost.exe` | Built by `run.ps1` and `/release`; not the default |

**The Electron app is not deployed yet.** It reaches `<Release folder>\MediaButler` with the next release (`/release`,
or Redeploy in `run.ps1`).

## Build and deploy

[`.agent/publish.json`](../../.agent/publish.json) describes one deploy, which `/release` and `run.ps1`'s Redeploy both
run:

1. `MediaButler.UiHost` is published self-contained for win-x64.
2. The WPF project and then the console project are published into the deploy folder. The order matters: the WPF
   publish brings a plain `mediabutler.exe` host, which the console's single-file `mediabutler.exe` then replaces.
3. `mindattic-electron release` builds and packages `src/MediaButler.Electron` (it needs Node.js and npm), with the
   version number read from `MediaButler.csproj`.
4. The Electron files are merged into the same folder. `MediaButler.Electron.exe` sits beside `MediaButler.Wpf.exe` and
   `mediabutler.exe`; the UiHost is **not** beside them, it is `resources\backend\MediaButler.UiHost.exe`. If an Electron
   file had the same name as one of the .NET files, the release would fail instead of overwriting it.

`run.ps1`'s menu is **1) Run**, **2) Redeploy**, **3) Exit**; `21` redeploys and then runs. Run, and the MindAttic Apps
shortcut, start `MediaButler.Wpf.exe`. Start `MediaButler.Electron.exe` from the deploy folder.

From source, `.\run.ps1 -RunDebug` builds and runs only the console app. For the Electron app, build the UiHost
(`dotnet build MediaButler.UiHost`), then run `npm ci` and `npm run dev` in `src/MediaButler.Electron`.

## The Electron Run page

The window starts the UiHost, or reuses one that is already running. Opening it turns dry-run back on; if an action is
still running in LIVE mode, the page says so and switches back when the action ends. What the UiHost serves is in
[contract.md](contract.md).

### Which LIVE actions ask first

**In LIVE mode only Run Full Pipeline and Move to Plex ask before they start.** The question names the source and
destination folders, Cancel has the focus, and the UiHost refuses either action if the request does not carry a yes.

**Rename & Hoist, FileBot TV, FileBot Movies, FileBot Subtitles, Fix Library and Relocate start without asking**, as in
the WPF window. Asking for these six too is open (MB-T180).

The page re-reads the mode before every start. If the settings were switched to LIVE while it still showed dry-run, an
action that has no question is not started; start it again to run it LIVE.

Relocate and Fix Library take their folder from the Windows folder picker.

### The output log

- It follows the newest line until you scroll up, and follows again when you return to the bottom.
- The UiHost holds the newest 2000 lines and sends them to a page that reloads or reconnects. The page shows each line
  once, in order. Older lines can be gone; when lines are missed after ones already on screen, the page says how many.
- The page shows the newest 2000 lines, and keeps up to 20,000 while you are scrolled up.
- After the UiHost restarts, a page that stayed open keeps the earlier host's lines. The new host does not have them, so
  a reload after the restart does not bring them back.
