# Run page parity: MediaButler.Wpf and MediaButler.Electron (MB-T158)

Checked 2026-12-25 against the acceptance lines of MB-T147 and MB-T150.

## Read this before switching the default

**Two gaps are open:** MB-T183 (Electron loses keyboard focus; this fails an acceptance line) and MB-T184 (Electron
dialogs do not give screen readers their message). Both wait for approval.

**Not seen running:**

- **The settings cog.** It was not clicked, because it sends the request to a running MindAttic Vault, which is not
  part of the sandbox. Both apps call the same `SettingsCog.Open()`.
- **The copies in the Release folder.** `MediaButler.Electron.exe` is not deployed there yet. Both apps were published
  from the current code into a scratch folder and run from it. Run both once after the next `/release`.
- **A real window focus change.** The apps ran on a private, hidden desktop, so the refresh was triggered with a
  `focus` event sent to the page.
- **Real FileBot and real media.** See below.

## How it was checked

Both apps ran side by side, each with its own profile, settings and dummy media in a scratch sandbox. Every inbox and
library path was inside it, checked before the first run. FileBot was replaced by a stand-in (an invalid program for
the error text, a slow one for the busy state). The owner's inbox, libraries and settings were not used.

"Seen" means observed in the running app. "Code" means only read in the source.

## Header, switch and badge

| Line | WPF | Electron | How | Result |
|---|---|---|---|---|
| Title, settings cog present | yes | yes | Seen | Same |
| Cog opens the Vault tab and shows its status message | yes | yes | Code | Same call |
| Opens in dry-run | yes | yes | Seen | Same |
| Opened while a LIVE run is going | n/a | says so, locks, returns to dry-run when the run ends | Seen (page reload on a running host) | OK |
| Dry-run switch, by mouse and Space, saved to settings | yes | yes | Seen | Electron: the second Space does nothing (MB-T183) |
| Switch is announced as a switch | yes | yes | Seen (`role="switch"`) | Same |
| `DRY RUN` / `LIVE` badge | amber / green | green / red | Seen | Same words; colors differ |
| Paths line and FileBot line | yes | yes | Seen | Same text |

## Buttons, busy state and log

| Line | WPF | Electron | How | Result |
|---|---|---|---|---|
| Six Pipeline and four Library Tools buttons, in order | yes | yes | Seen | Same |
| Tooltips | yes | yes | Seen | Same, word for word |
| Status, Scan Inbox, Rename and Hoist, FileBot TV, Movies and Subtitles, Move to Plex, Run Full Pipeline: log output | yes | yes | Seen | Same lines, apart from each app's own folder in error text |
| Errors: missing source folder, source overlapping a destination | yes | yes | Seen | Same lines |
| While running: every other button and the switch disabled, busy label, spinner | yes | yes | Seen | Same; the cog stays enabled in both |
| Every button and the switch disabled while a dialog is open | yes | yes | Seen | Same |
| Clear log empties the log | yes | yes | Seen | Same |
| Log lines arrive during a run | yes | yes | Seen | Same |
| Log follows the newest line | yes | yes | Seen | Same |
| Scrolled up while new lines arrive | jumps to the bottom | stays put | Seen | Electron is better (MB-T149) |
| Window focus re-reads the settings | yes | yes | Seen (sent `focus` event) | Same |

## Confirmations, prompts and dialogs

| Line | WPF | Electron | How | Result |
|---|---|---|---|---|
| LIVE: Run Full Pipeline and Move to Plex ask first | yes | yes | Seen; never accepted | Same title, text and buttons; Electron also lists the folders and has a close button |
| Settings switched to LIVE behind a page showing dry-run | runs LIVE | starts nothing and says so; a second press runs | WPF: Seen (Relocate) and code. Electron: Seen | Electron is safer |
| Cancel has the focus in a confirmation | yes | yes | Seen | Same |
| Tab and Shift+Tab stay in the dialog | yes | yes | Seen (confirmations; WPF folder prompt). The Electron choice is the same component: Code | Same |
| Esc and Cancel start nothing | yes | yes | Seen | Same |
| Click outside a dialog | stays open | cancels | Seen | Intended ([contract.md](contract.md)) |
| Focus returns to the button afterwards | yes | no, goes to the page | Seen | **Gap: MB-T183** |
| Dialog is modal and labelled | title and message | title only | Seen | **Gap: MB-T184** |
| Fix Library asks for a folder, then Movies or TV Shows | typed, 260 characters max | Windows folder picker | Seen | Same results; the picker replaces the text field (MB-T151) |
| Fix Library with Movies, TV Shows, Esc, Cancel | yes | yes | Seen | Same log lines |
| Relocate prompt starts at the source path | field filled in | picker opens there | Seen | Same |
| Relocate on the default folder and on a chosen one | yes | yes | Seen | Same log lines |
| Cancelling the folder question | starts nothing | starts nothing | WPF: Code. Electron: Seen | Same |

Six other actions start in LIVE mode without asking, in both apps. That is already filed as MB-T180.
