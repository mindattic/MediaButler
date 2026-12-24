# UiHost contract

What `MediaButler.UiHost.exe` serves to the Electron Run page: methods, state and events. How it ships, and what the
page does for the person using it, is in [desktop.md](desktop.md). The source is
`src/MediaButler.Electron/contract.ts`; change this page with it, then run `npm run contract` there to regenerate the C#
in `MediaButler.UiHost/Contract`. The transport
(connecting, subscribing to state, error frames) is the kit's, in MindAttic.Components `docs/electron/PROTOCOL.md`.

Names are camelCase on the wire. Every field is always present; `| null` marks the ones that can be null.

## Methods

| Method | Params | Result | What it does |
|---|---|---|---|
| `catalog.get` | none | `{ actions: ActionInfo[] }` | The wording of every action, in button order. It never changes while the host runs. |
| `settings.setDryRun` | `{ dryRun }` | `RunHeader` | Saves the dry-run switch and updates `run.header`. Refused while busy. |
| `actions.run` | `{ action, folder?, confirmedLive? }` | `{ label }` | Starts an action and returns at once; `run.finished` says when it ends. Refused while busy, and when a live run was not confirmed. |
| `log.get` | none | `{ logId, firstSequence, lines[] }` | The lines the host holds, at most the newest 2000. With none, `firstSequence` is the number the next line gets. |
| `log.clear` | none | `{}` | Empties the log on every page. |
| `header.refresh` | none | `RunHeader` | Re-reads the settings and updates `run.header`. Call it when the window gets focus, because MindAttic Vault can change them. |
| `settings.open` | none | `{ opened, message }` | Opens MindAttic Vault at the MediaButler tab. Show `message` either way. |

`action` is one of `runFull`, `rename`, `fileBotTv`, `fileBotMovies`, `fileBotSubtitles`, `move`, `relocate`,
`fixLibraryMovies`, `fixLibraryTv`, `status`, `scan`. `folder` is required by the actions with a `folderPrompt`
(`relocate` and the two `fixLibrary` ones) and ignored by the rest.
It is a full path to a folder that exists. `confirmedLive` is explained [below](#asking-before-a-live-run).

| Error code | When |
|---|---|
| 1004 refused | `actions.run` would move real files and `confirmedLive` is not set. Show the message. |
| 1005 busy | `actions.run` or `settings.setDryRun` while an action runs. |
| -32602 invalid params | A param is missing or malformed, `action` is unknown, or `folder` is blank or does not exist for an action that needs one. |

### Opening a window turns dry-run back on

The host starts in dry-run, but a window can open on a host that is already running and was left LIVE. So the page
calls `settings.setDryRun` with `true` when it opens (`useDryRunOnOpen`), and starts no action until that has worked.
While an action still runs the host refuses it, so the page shows that it is LIVE and tries again when the action ends.

### Asking before a live run

`actions.run` refuses (1004) an action with a `liveConfirmation` when dry-run is off and `confirmedLive` is not `true`.
The host reads the mode itself as it starts the run and runs with those same settings, so MindAttic Vault can't switch
a run to LIVE after the check. `confirmedLive` counts for the request that carries it and is not remembered.

The page asks like this (`RunPage.tsx`, `RunDialogs.tsx`):

1. For a `folderPrompt`, open the native folder picker, then ask the `choice` if there is one.
2. Call `header.refresh`. Don't decide from `run.header`: Vault may have switched dry-run off since it was published. If
   the call fails, start nothing.
3. When the result has `dryRun: false`, show the `liveConfirmation` with the result's `sources` (or the picked folder)
   and `destinations`. On a yes, call `header.refresh` again and stop if those folders changed.
4. Call `actions.run`, with `confirmedLive: true` only after a yes.

Cancel has the focus. Esc, a click outside, a lost connection and a reload all mean no.

The other actions have no `liveConfirmation`, as in the WPF shell, so the host starts them in LIVE mode without one. The
page stops if it was showing dry-run and step 2 says LIVE.

### ActionInfo

| Field | Type | Notes |
|---|---|---|
| `action` | string | What to pass to `actions.run`. |
| `buttonLabel`, `tooltip` | string | The two `fixLibrary` actions have the same ones and share one button. |
| `logLabel` | string | The action's name in the log and busy text. |
| `showsMode` | bool | The label ends in `[DRY RUN]` or `[LIVE]`. |
| `printsReport` | bool | The run ends with a summary. |
| `liveConfirmation` | `{ title, message, acceptText, cancelText }` \| null | Ask this before a live run, then send `confirmedLive`. |
| `folderPrompt` | `{ title, message, maxLength, startsWithSourcePath }` \| null | Ask for the folder with the native picker, opened at `run.header`'s `sourcePath` when `startsWithSourcePath`. No answer cancels. |
| `choice` | `{ title, cancelText, options: { label, action }[] }` \| null | Ask this after the folder, then run the chosen option's `action`. |

## State

| Path | Shape | Notes |
|---|---|---|
| `run.header` | `RunHeader`: `{ dryRun, modeBadge, pathsLine, fileBotLine, sourcePath, sources[], destinations: { label, path }[] }` | `modeBadge` is `DRY RUN` or `LIVE`. The host starts in dry-run, and refreshes this after every run. `sources` are the inboxes a run works on, extra ones included; `destinations` are the TV, Movies and, when set, Music folders. |
| `run.busy` | `{ busy, busyText }` | `busyText` is the status line, `Ready.` at the start. |
| `run.log` | `{ logId, clearedThrough \| null }` | `clearedThrough` is the number of the last line `log.clear` removed, null before the first clear. |

## Events

| Event | Payload | When |
|---|---|---|
| `event.log.lines` | `{ logId, firstSequence, lines[] }` | New log lines, batched about every 100 ms, or at 500 lines when they come faster. `lines[0]` is number `firstSequence` and the rest follow on. |
| `event.run.finished` | `{ action, label, elapsedSeconds, report \| null, error \| null }` | An action ended, after its last `event.log.lines`. `error` is null when it ran to the end; problems with single files are in `report`. |

`report` is already in the log, so don't append it again. It is null for `status` and `scan`, and after a failure.

### Keeping the log

Lines are numbered from 1 for as long as the host process lives; a clear doesn't restart them. A new host starts a new
log, with a new `logId`. So a line is identified by its `logId` and its number.

Events are not replayed, so a page calls `log.get` every time its connection opens. It holds the batches that arrive
until the answer does, then adds the answer and those batches, skipping every number it already has. A batch that starts
later than the next expected number means lines were missed: call `log.get` again. When the answer starts too late as
well, the host no longer has the lines between; the page says so in the log.

When `clearedThrough` changes, drop that log's lines up to it and every line from an earlier host. Lines from an earlier
host otherwise stay, because after a crash they say what it had done. `logBuffer.ts` does all of this.

The page shows the newest 2000 lines. While the person has scrolled up it drops none (up to 20,000), so the lines they
are reading don't move.
