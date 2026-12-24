# Electron port: caller inventory

What another program, test or person uses of `MediaButler.Wpf.exe` (BlazorWebView over `MediaButler.Wpf.UI`), listed
before the port starts (`mindattic-agent-standard/docs/ELECTRON-STANDARD.md` section 6, MB-T172). Line numbers are as
of 2026-12-23. Paths that don't start with a repo name or a drive are in this repo.

Marks: **kept** (the UiHost or the kit keeps it), **repointed** (a task in the caller's repo changes it), **shimmed**
(`MindAttic.Components.Electron.Shim` forwards it).

**Nothing is shimmed.** No compiled binary outside this repo names `MediaButler.Wpf.exe`.

Searched: the repos under `D:\Projects\MindAttic`, the shortcuts under `R:\Apps`, the Start menu, desktop and taskbar
pins, registry protocol classes, Windows scheduled tasks, `MindAttic.Scheduler/jobs.json` and Auto.GamePlay's
TourGroup file.

## 1. Who starts the exe

| Caller | Where | Mark |
|---|---|---|
| TourGroup entry `MediaButler` (`kind: "app"`) | `Auto.GamePlay/tours/mindattic.tourgroup.json:668` | repointed: AUTO-T147 |
| MindAttic Apps shortcut | `R:\Apps\MindAttic Apps\MediaButler.lnk` -> `R:\Apps\MediaButler\MediaButler.Wpf.exe`, no arguments; written by deploy-lib from `ReleaseExe` (`run.ps1:54`) | repointed: MB-T159 |
| Run (`-RunRelease`) | `run.ps1:54` (`ReleaseExe`) | repointed: MB-T159 |
| Redeploy and `/release` | `.agent/publish.json:5` (`beside` publishes the WPF project next to the Electron app, see [electron/desktop.md](electron/desktop.md)) | repointed: MB-T154; the WPF project leaves `beside` in MB-T174 |
| UI smoke tests (FlaUI) start the Debug exe | `MediaButler.Wpf.UiTests/WpfAppSmokeTests.cs:75`, `:210-211` | deleted with the WPF app: MB-T174 |

`MindAttic.Scheduler` has no MediaButler job. The console app `mediabutler.exe` is a separate program, stays as it
is and does not start the window.

## 2. Command line, environment and IPC

| Item | Where | Mark |
|---|---|---|
| `--write-settings-manifest` (seed settings, write the manifest, exit) | `MediaButler.Wpf/App.xaml.cs:19` | kept: `MediaButler.UiHost/Program.cs:11`, and `mediabutler.exe` (`MediaButler/Program.cs:11`) |
| `MINDATTIC_VAULT_ROAMING_ROOT`, `MINDATTIC_VAULT_LOCAL_ROOT` (the UI tests' sandbox) | `MediaButler.Wpf.UiTests/WpfAppSmokeTests.cs:76-77` | kept: the UiHost reads Vault the same way; the Electron app must pass its environment to the UiHost |
| `MEDIABUTLER_VARIATIONS_PATH` | `MediaButler/Media/VariationCatalog.cs:69`, `WpfAppSmokeTests.cs:78` | kept: read in the MediaButler project |

The WPF app takes no other switch and no file argument, and has no `--tour`. It has **no named pipe, mutex, `x://`
protocol or app-bus source**, and no single-instance rule. The UiHost is single-instance
(`MediaButler.UiHost/Program.cs:27`), and the kit adds the Electron window's lock.

Going the other way, the settings cog opens MindAttic Vault at the `MediaButler` tab
(`MediaButler/Settings/SettingsCog.cs:21`); the UiHost keeps that as `settings.open`.

## 3. Names a tour, test or doc uses

`x:Name`: the only one is `Web` (`MediaButler.Wpf/MainWindow.xaml:8`, the BlazorWebView host). Nothing outside the
window's own code-behind names it, so it goes away. No `AutomationProperties.AutomationId` is set.

### TourGroup stops (by text)

| Stop | Button | Mark |
|---|---|---|
| `Scan Inbox` | `MediaButler/Desktop/ActionCatalog.cs:139` | kept: same accessible name |
| `Clear log` | `MediaButler.Wpf.UI/Pages/Run.razor:41` | kept: same accessible name |

### Test names (by text)

All **kept** as accessible names or visible text. Every line is in `MediaButler.Wpf.UiTests/WpfAppSmokeTests.cs`.

| Name | Line |
|---|---|
| window title containing `MediaButler` | 103, 176 |
| `Run Full Pipeline` | 112, 168 |
| `Rename & Hoist` | 113 |
| `FileBot TV`, `FileBot Movies`, `FileBot Subtitles` | 114-116 |
| `Move to Plex` | 117 |
| `Fix Library…` | 118 |
| `Relocate…` | 119 |
| `Scan Inbox`, `Status` | 120-121 |
| `Clear log` | 122, 183 |
| `Dry-run mode` | 154 |
| `DRY RUN` | 157 |

### DOM ids and selectors

The Electron page keeps each id below on the element that takes the click or text.

| Name | Defined | Used by | Mark |
|---|---|---|---|
| `#settings-cog` | `Layout/TabShell.razor:14` | `AxeScanTests.cs:88`, `ComponentMarkupTests.cs:115`, `:136` | kept |
| `#pipeline-heading` | `Pages/Run.razor:15` | `AxeScanTests.cs:89`, `ComponentMarkupTests.cs:48` | kept |
| `#library-heading` | `Pages/Run.razor:27` | `ComponentMarkupTests.cs:49` | kept |
| `#dryrun` (and its label) | `Pages/Run.razor:5` | `ComponentMarkupTests.cs:73` | kept |
| `.busy-label` | `Pages/Run.razor:36` | `ComponentMarkupTests.cs:51` | kept as behaviour (a live status line); the class may change |
| `section[aria-label='Pipeline output log']` | `Pages/Run.razor:45` | `ComponentMarkupTests.cs:58` | kept: same region label |
| `.settings-cog-group [role=status]` | `Layout/TabShell.razor` | `ComponentMarkupTests.cs:138` | kept as behaviour (the cog's status message) |
| `#log-output` | `Pages/Run.razor:46` | `Pages/Run.razor.cs:228` (scroll to bottom) | kept |
| `#main-content` | `Layout/TabShell.razor:22` | the skip link in `App.razor` | kept |
| `#mb-dialog` | `Shared/ConfirmDialog.razor:8` | the focus trap | kept, unless the kit dialog replaces it (MB-T150) |
| `#dlg-title`, `#dlg-message`, `#dlg-input` | `Shared/ConfirmDialog.razor:10`, `:13`, `:19` | the dialog's own ARIA labels | kit dialog labels replace them (MB-T150) |

Razor paths are in `MediaButler.Wpf.UI/`; test paths are in `MediaButler.Wpf.AccessibilityTests/`. Those tests render
the Razor pages and are deleted with them (MB-T174). `MediaButler.Tests/Lamp/MediaButlerLampTests.cs:317` also builds a
path to `MediaButler.Wpf.UI/Pages`; MB-T174 removes that check.

## 4. Windows and views

| WPF window or view | XAML lines | Note |
|---|---|---|
| `MediaButler.Wpf/MainWindow.xaml` | 14 | the only window; hosts the Razor app |
| `MediaButler.Wpf/App.xaml` | 4 | application, no view |

The screens themselves are Razor, in `MediaButler.Wpf.UI`:

| View | Lines | Code-behind |
|---|---|---|
| `App.razor` | 4 | |
| `Layout/TabShell.razor` | 57 | |
| `Pages/Run.razor` | 48 | `Pages/Run.razor.cs`, 234 |
| `Shared/ConfirmDialog.razor` | 90 | `Services/DialogService.cs`, 82 |

`MainWindow` (`MediaButler.Wpf/MainWindow.xaml:6`), native frame, for `createApp`:

```ts
createApp({ name: "mediabutler", title: "MediaButler", window: { width: 1100, height: 900, minWidth: 800, minHeight: 600 } /* ... */ });
```
