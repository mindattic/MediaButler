# UiHost contract

What `MediaButler.UiHost.exe` serves to the Electron Run page: methods, state and events. The source is
`src/MediaButler.Electron/contract.ts`; change this page with it, then run `npm run contract` there to regenerate the C#
in `MediaButler.UiHost/Contract`. The transport
(connecting, subscribing to state, error frames) is the kit's, in MindAttic.Components `docs/electron/PROTOCOL.md`.

Names are camelCase on the wire. Every field is always present; `| null` marks the ones that can be null.

## Methods

| Method | Params | Result | What it does |
|---|---|---|---|
| `catalog.get` | none | `{ actions: ActionInfo[] }` | The wording of every action, in button order. It never changes while the host runs. |
| `settings.setDryRun` | `{ dryRun }` | `RunHeader` | Saves the dry-run switch and updates `run.header`. Refused while busy. |
| `actions.run` | `{ action, folder? }` | `{ label }` | Starts an action and returns at once; `run.finished` says when it ends. Refused while busy. |
| `log.clear` | none | `{}` | Empties the log on every page. |
| `header.refresh` | none | `RunHeader` | Re-reads the settings and updates `run.header`. Call it when the window gets focus, because MindAttic Vault can change them. |
| `settings.open` | none | `{ opened, message }` | Opens MindAttic Vault at the MediaButler tab. Show `message` either way. |

`action` is one of `runFull`, `rename`, `fileBotTv`, `fileBotMovies`, `fileBotSubtitles`, `move`, `relocate`,
`fixLibraryMovies`, `fixLibraryTv`, `status`, `scan`. `folder` is required by the actions with a `folderPrompt`
(`relocate` and the two `fixLibrary` ones) and ignored by the rest.

| Error code | When |
|---|---|
| 1005 busy | `actions.run` or `settings.setDryRun` while an action runs. |
| -32602 invalid params | A param is missing or malformed, `action` is unknown, or `folder` is blank for an action that needs one. |

### Opening a window turns dry-run back on

The host starts in dry-run, but a window can open on a host that is already running and was left LIVE. So the page
calls `settings.setDryRun` with `true` when it opens (`useDryRunOnOpen`), and starts no action until that has worked.
While an action still runs the host refuses it, so the page shows that it is LIVE and tries again when the action ends.

### The page asks before a live run

The host does not ask for confirmation, and `actions.run` does not check that the page did. For an action with a
`liveConfirmation`, call `header.refresh` first and show the confirmation when its result has `dryRun: false`. Don't
decide from `run.header`: Vault may have switched dry-run off since it was published.

### ActionInfo

| Field | Type | Notes |
|---|---|---|
| `action` | string | What to pass to `actions.run`. |
| `buttonLabel`, `tooltip` | string | The two `fixLibrary` actions have the same ones and share one button. |
| `logLabel` | string | The action's name in the log and busy text. |
| `showsMode` | bool | The label ends in `[DRY RUN]` or `[LIVE]`. |
| `printsReport` | bool | The run ends with a summary. |
| `liveConfirmation` | `{ title, message, acceptText, cancelText }` \| null | Ask this before a live run. |
| `folderPrompt` | `{ title, message, maxLength, startsWithSourcePath }` \| null | Ask for the folder. Pre-fill it with `run.header`'s `sourcePath` when `startsWithSourcePath`. A blank answer cancels. |
| `choice` | `{ title, cancelText, options: { label, action }[] }` \| null | Ask this after the folder, then run the chosen option's `action`. |

## State

| Path | Shape | Notes |
|---|---|---|
| `run.header` | `RunHeader`: `{ dryRun, modeBadge, pathsLine, fileBotLine, sourcePath }` | `modeBadge` is `DRY RUN` or `LIVE`. The host starts in dry-run, and refreshes this after every run. |
| `run.busy` | `{ busy, busyText }` | `busyText` is the status line, `Ready.` at the start. |
| `run.log` | `{ length, sequence }` | `sequence` is the number of the last line written since the host started. `length` is how many lines the log holds, at most 2000. |

## Events

| Event | Payload | When |
|---|---|---|
| `event.log.lines` | `{ firstSequence, lines[] }` | New log lines, batched about every 100 ms. `lines[0]` is number `firstSequence` and the rest follow on. |
| `event.run.finished` | `{ action, label, elapsedSeconds, report \| null, error \| null }` | An action ended, after its last `event.log.lines`. `error` is null when it ran to the end; problems with single files are in `report`. |

`report` is already in the log, so don't append it again. It is null for `status` and `scan`, and after a failure.

### Keeping the log

Append each batch, then drop every line whose number is `run.log.sequence - run.log.length` or lower. That one rule
applies the 2000-line cap and `log.clear`, whichever order the event and the state arrive in.

Events are not replayed. A page that opens or reconnects sees only the lines written from then on, and the host does
not keep the earlier ones.
