namespace MediaButler.Desktop;

/// <summary>Every action a desktop shell can start through <see cref="DesktopRunner"/>.</summary>
public enum PipelineAction
{
    RunFull,
    Rename,
    FileBotTv,
    FileBotMovies,
    FileBotSubtitles,
    Move,
    Relocate,
    FixLibraryMovies,
    FixLibraryTv,
    Status,
    Scan,
}

/// <summary>Asked before an action runs when dry-run is off.</summary>
public sealed record LiveConfirmation(string Title, string Message, string AcceptText, string CancelText);

/// <summary>Asks for the folder an action runs on. A blank answer cancels the action.</summary>
/// <param name="StartsWithSourcePath">The field is pre-filled with the configured source path; otherwise it starts empty.</param>
public sealed record FolderPrompt(string Title, string Message, int MaxLength, bool StartsWithSourcePath);

/// <summary>One answer to an <see cref="ActionChoice"/> and the action it runs.</summary>
public sealed record ActionOption(string Label, PipelineAction Action);

/// <summary>Asked after the folder prompt when one button covers several actions.</summary>
public sealed record ActionChoice(string Title, string CancelText, IReadOnlyList<ActionOption> Options);

/// <summary>What a shell shows and asks for one <see cref="PipelineAction"/>.</summary>
/// <param name="ButtonLabel">The button's text. The two Fix Library actions share one button.</param>
/// <param name="Tooltip">The button's tooltip.</param>
/// <param name="LogLabel">The action's name in the log header and busy text.</param>
/// <param name="ShowsMode">The log label is followed by [DRY RUN] or [LIVE].</param>
/// <param name="PrintsReport">The run ends with <see cref="DesktopRunner.FormatReport"/>.</param>
public sealed record ActionInfo(
    PipelineAction Action,
    string ButtonLabel,
    string Tooltip,
    string LogLabel,
    bool ShowsMode = true,
    bool PrintsReport = true,
    LiveConfirmation? LiveConfirmation = null,
    FolderPrompt? FolderPrompt = null,
    ActionChoice? Choice = null)
{
    /// <summary>The log label, tagged with the current mode when the action shows it.</summary>
    public string LabelFor(bool dryRun) =>
        !ShowsMode ? LogLabel : LogLabel + (dryRun ? " [DRY RUN]" : " [LIVE]");
}

/// <summary>
/// The wording of every desktop action: button labels, tooltips, LIVE confirmations and prompts.
/// Every desktop shell reads it from here, so they say the same thing.
/// </summary>
public static class ActionCatalog
{
    private const string FixLibraryLabel = "Fix Library…";
    private const string FixLibraryTooltip =
        "Re-run FileBot rename + folder sync + artwork against an existing Movies or TV folder";

    private static readonly FolderPrompt fixLibraryPrompt = new(
        "Fix Library Folder",
        "Library folder to fix (e.g. M:\\Movies  or  M:\\TV\\Criminal Minds):",
        MaxLength: 260,
        StartsWithSourcePath: false);

    private static readonly ActionChoice fixLibraryChoice = new(
        "Content type in this folder:",
        "Cancel",
        [
            new ActionOption("Movies", PipelineAction.FixLibraryMovies),
            new ActionOption("TV Shows", PipelineAction.FixLibraryTv),
        ]);

    /// <summary>Every action, in the order the shell shows its buttons.</summary>
    public static IReadOnlyList<ActionInfo> All { get; } =
    [
        new(PipelineAction.RunFull,
            "Run Full Pipeline",
            "Rename + FileBot rename/artwork/subtitles + Move to Plex",
            "Run Full Pipeline",
            LiveConfirmation: new(
                "Run Full Pipeline — LIVE",
                "This will rename files, run FileBot, and permanently move everything to your Plex library. This cannot be easily undone.\n\nContinue in LIVE mode?",
                AcceptText: "Run Pipeline",
                CancelText: "Cancel")),
        new(PipelineAction.Rename,
            "Rename & Hoist",
            "Stage 1: clean folder names, hoist nested seasons, wrap loose movie files",
            "Rename & Hoist"),
        new(PipelineAction.FileBotTv,
            "FileBot TV",
            "Stage 2a: rename TV episodes via TheTVDB + fetch artwork",
            "FileBot: TV"),
        new(PipelineAction.FileBotMovies,
            "FileBot Movies",
            "Stage 2b: rename movies via TheMovieDB + fetch artwork",
            "FileBot: Movies"),
        new(PipelineAction.FileBotSubtitles,
            "FileBot Subtitles",
            "Stage 3: download subtitles via OpenSubtitles",
            "FileBot: Subtitles"),
        new(PipelineAction.Move,
            "Move to Plex",
            "Stage 4: move renamed folders to TV/Movies/Music destinations",
            "Move to Plex",
            LiveConfirmation: new(
                "Move to Plex — LIVE",
                "This will permanently move all renamed folders from the inbox to your TV and Movies destinations.\n\nContinue in LIVE mode?",
                AcceptText: "Move Files",
                CancelText: "Cancel")),
        new(PipelineAction.FixLibraryMovies,
            FixLibraryLabel,
            FixLibraryTooltip,
            "Fix Library (Movies)",
            ShowsMode: false,
            FolderPrompt: fixLibraryPrompt,
            Choice: fixLibraryChoice),
        new(PipelineAction.FixLibraryTv,
            FixLibraryLabel,
            FixLibraryTooltip,
            "Fix Library (TV Shows)",
            ShowsMode: false,
            FolderPrompt: fixLibraryPrompt,
            Choice: fixLibraryChoice),
        new(PipelineAction.Relocate,
            "Relocate…",
            "Scan a destination folder and evict items whose kind doesn't belong",
            "Relocate",
            FolderPrompt: new(
                "Relocate",
                "Folder to scan (e.g. M:\\Movies or M:\\TV):",
                MaxLength: 260,
                StartsWithSourcePath: true)),
        new(PipelineAction.Scan,
            "Scan Inbox",
            "List everything MediaButler sees in the source — no changes made",
            "Scan",
            ShowsMode: false,
            PrintsReport: false),
        new(PipelineAction.Status,
            "Status",
            "Show settings, FileBot status, OpenSubtitles credentials, and inbox summary",
            "Status",
            ShowsMode: false,
            PrintsReport: false),
    ];

    private static readonly Dictionary<PipelineAction, ActionInfo> byAction = All.ToDictionary(i => i.Action);

    /// <summary>The wording for <paramref name="action"/>.</summary>
    public static ActionInfo For(PipelineAction action) => byAction[action];
}
