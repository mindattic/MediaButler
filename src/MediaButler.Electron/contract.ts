import { defineContract, t } from "@mindattic/electron-bridge/contract";

// Every call, state path and event of the Run page, served by MediaButler.UiHost. docs/electron/contract.md explains
// how to use them: when to ask before a live run, and how to keep the log.

const PipelineAction = t
  .enum([
    "runFull",
    "rename",
    "fileBotTv",
    "fileBotMovies",
    "fileBotSubtitles",
    "move",
    "relocate",
    "fixLibraryMovies",
    "fixLibraryTv",
    "status",
    "scan",
  ])
  .named("PipelineAction");

const LiveConfirmation = t
  .object({ title: t.string(), message: t.string(), acceptText: t.string(), cancelText: t.string() })
  .named("LiveConfirmation");

const FolderPrompt = t
  .object({
    title: t.string(),
    message: t.string(),
    maxLength: t.integer(),
    startsWithSourcePath: t.boolean().describe("Pre-fill the field with run.header's sourcePath."),
  })
  .named("FolderPrompt");

const ActionChoice = t
  .object({
    title: t.string(),
    cancelText: t.string(),
    options: t.array(t.object({ label: t.string(), action: PipelineAction }).named("ActionOption")),
  })
  .named("ActionChoice");

const ActionInfo = t
  .object({
    action: PipelineAction,
    buttonLabel: t.string().describe("The two fixLibrary actions have the same one and share one button."),
    tooltip: t.string(),
    logLabel: t.string().describe("The action's name in the log and busy text."),
    showsMode: t.boolean().describe("The label ends in [DRY RUN] or [LIVE]."),
    printsReport: t.boolean().describe("The run ends with a summary."),
    liveConfirmation: t.nullable(LiveConfirmation).describe("Ask this before a live run, then send confirmedLive."),
    folderPrompt: t.nullable(FolderPrompt).describe("Ask for the folder; a blank answer cancels."),
    choice: t.nullable(ActionChoice).describe("Ask this after the folder, then run the chosen option's action."),
  })
  .named("ActionInfo");

const RunFolder = t.object({ label: t.string().describe("TV, Movies or Music."), path: t.string() }).named("RunFolder");

const RunHeader = t
  .object({
    dryRun: t.boolean(),
    modeBadge: t.string().describe("DRY RUN or LIVE."),
    pathsLine: t.string(),
    fileBotLine: t.string(),
    sourcePath: t.string().describe("Pre-fills a folder prompt that starts with the source path."),
    sources: t.array(t.string()).describe("Every inbox a run without a folder works on, extra sources included."),
    destinations: t.array(RunFolder).describe("Where a run moves files to."),
  })
  .named("RunHeader");

const LogLines = t
  .object({
    logId: t.string().describe("Which log the numbers belong to; every host process starts a new one at line 1."),
    firstSequence: t.integer().describe("The number of lines[0]; each line after it is one higher."),
    lines: t.array(t.string()),
  })
  .named("LogLines");

export default defineContract({
  name: "MediaButler",
  namespace: "MediaButler.Contract",
  methods: {
    "catalog.get": {
      params: t.object({}),
      result: t.object({ actions: t.array(ActionInfo) }).named("Catalog"),
      description: "The wording of every action, in button order. It never changes while the host runs.",
    },
    "settings.setDryRun": {
      params: t.object({ dryRun: t.boolean() }),
      result: RunHeader,
      description: "Saves the dry-run switch and updates run.header. Refused (1005) while an action runs.",
    },
    "settings.open": {
      params: t.object({}),
      result: t.object({ opened: t.boolean(), message: t.string().describe("Show it either way.") }),
      description: "Opens MindAttic Vault at the MediaButler tab.",
    },
    "header.refresh": {
      params: t.object({}),
      result: RunHeader,
      description: "Re-reads the settings, which MindAttic Vault can change, and updates run.header.",
    },
    "log.get": {
      params: t.object({}),
      result: LogLines,
      description:
        "The lines the host holds, at most the newest 2000. With none, firstSequence is the number the next line gets.",
    },
    "log.clear": {
      params: t.object({}),
      result: t.object({}),
      description: "Empties the log on every page.",
    },
    "actions.run": {
      params: t.object({
        action: PipelineAction,
        folder: t
          .optional(t.nullable(t.string()))
          .describe("Required by the actions with a folderPrompt, ignored by the rest. It must exist."),
        confirmedLive: t
          .optional(t.boolean())
          .describe("The person accepted the action's liveConfirmation for this one run."),
      }),
      result: t.object({ label: t.string() }).named("RunStarted"),
      description:
        "Starts an action and returns at once; event.run.finished says when it ends. Refused (1005) while another runs. Refused (1004) when it has a liveConfirmation, dry-run is off and confirmedLive is not set.",
    },
  },
  state: {
    "run.header": RunHeader,
    "run.busy": t
      .object({ busy: t.boolean(), busyText: t.string().describe("The status line; Ready. at the start.") })
      .named("RunBusy"),
    "run.log": t
      .object({
        logId: t.string().describe("The log clearedThrough belongs to."),
        clearedThrough: t
          .nullable(t.integer())
          .describe("Number of the last line cleared; null before the first clear."),
      })
      .named("RunLog"),
  },
  events: {
    "log.lines": LogLines,
    "run.finished": t
      .object({
        action: PipelineAction,
        label: t.string().describe("The label the log header shows, with the mode when the action has one."),
        elapsedSeconds: t.number(),
        report: t
          .nullable(t.string())
          .describe("The summary, already in the log; null when the action prints none or failed."),
        error: t.nullable(t.string()).describe("Why it failed; null when it ran to the end."),
      })
      .named("RunFinished"),
  },
});
