using MediaButler.FileBot;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost;

/// <summary>State path <see cref="RunState.HeaderPath"/>: the Run page's header strip.</summary>
/// <param name="ModeBadge">"DRY RUN" or "LIVE".</param>
/// <param name="SourcePath">Pre-fills a folder prompt that starts with the source path.</param>
public sealed record RunHeader(
    bool DryRun, string ModeBadge, string PathsLine, string FileBotLine, string SourcePath);

/// <summary>State path <see cref="RunState.BusyPath"/>: whether an action is running, and the status text.</summary>
public sealed record RunBusy(bool Busy, string BusyText);

/// <summary>State path <see cref="RunState.LogPath"/>: where the log stands. The lines themselves are not state.</summary>
/// <param name="Length">Lines currently in the log; 0 after a clear.</param>
/// <param name="Sequence">Number of the last line written since the host started; a clear doesn't reset it.</param>
public sealed record RunLog(int Length, long Sequence);

/// <summary>
/// Publishes what the Run page shows as Electron Host state. The wording matches the WPF shell's
/// <c>Pages/Run.razor.cs</c>.
/// </summary>
public sealed class RunState(SettingsService settings, IElectronState state)
{
    public const string HeaderPath = "run.header";
    public const string BusyPath = "run.busy";
    public const string LogPath = "run.log";

    // Two refreshes at once could otherwise publish the older settings last and show the wrong mode.
    private readonly Lock headerLock = new();

    /// <summary>Publishes the first value of every path. Like every GUI launch, it begins in dry-run mode.</summary>
    public void Start()
    {
        settings.Load(); // seeds defaults + manifest on a first run
        settings.SetDryRun(true);
        RefreshHeader();
        SetBusy(false, "Ready.");
        SetLog(0, 0);
    }

    /// <summary>Re-reads the header from the saved settings, which MindAttic Vault can change at any time.</summary>
    public RunHeader RefreshHeader()
    {
        lock (headerLock)
        {
            var s = settings.Load();
            var fileBot = FileBotClient.TryLocate(s.FileBotPath);
            var header = new RunHeader(
                s.DryRun,
                s.DryRun ? "DRY RUN" : "LIVE",
                $"Source: {s.SourcePath}    TV: {s.TvDestination}    Movies: {s.MoviesDestination}",
                fileBot is null
                    ? "FileBot: NOT FOUND — set FileBot executable in Settings (MindAttic Vault)"
                    : "FileBot: " + fileBot,
                s.SourcePath);
            state.Set(HeaderPath, header);
            return header;
        }
    }

    public void SetBusy(bool busy, string text) => state.Set(BusyPath, new RunBusy(busy, text));

    /// <summary>Every call is a patch to each connected page, so callers batch rather than call per line.</summary>
    public void SetLog(int length, long sequence) => state.Set(LogPath, new RunLog(length, sequence));
}
